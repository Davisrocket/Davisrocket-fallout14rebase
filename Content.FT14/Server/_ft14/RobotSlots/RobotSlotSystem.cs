// #Cythisiax Added - faction robot slots, the player picks their robot body and name before they spawn in
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Content.Server.EUI;
using Content.Server.GameTicking;
using Content.Server.Players.JobWhitelist;
using Content.Server._ft14.Robot;
using Content.Shared.Station.Systems; // #Cythisiax Edited - Wizden moved station spawning to Shared
using Content.Shared._ft14.Chat;
using Content.Shared._ft14.RobotSlots;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._ft14.RobotSlots;

/// <summary>
/// Handles the faction robot jobs. When a player joins one, the game holds off on spawning them and
/// shows a popup instead. They pick which robot body they want and type a name, and only then do
/// they spawn, straight in as that robot.
/// </summary>
public sealed partial class RobotSlotSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private EuiManager _eui = default!;
    [Dependency] private JobWhitelistManager _jobWhitelist = default!;
    [Dependency] private StationSpawningSystem _spawning = default!;
    [Dependency] private Content.Server.Station.Systems.ServerStationJobsSystem _stationJobs = default!;
    [Dependency] private ServerGameTicker _ticker = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private RobotCallsignSystem _callsign = default!;

    // Same letters the character editor allows in a name
    private static readonly Regex RestrictedNameRegex = new(@"[^a-zA-Z-'0-9 '\-]");

    private readonly Dictionary<ProtoId<JobPrototype>, RobotSlotPrototype> _byJob = new();

    // Everyone with the popup open right now, so joining again closes the old popup
    private readonly Dictionary<NetUserId, RobotSlotPickerEui> _open = new();

    // The pick being spawned right now. Only set for the length of one spawn call
    private (NetUserId User, string JobId, RobotSlotPrototype Slot, int Index, string Name)? _pending;

    // The body the spawn code should make for the pick being spawned right now
    private RobotBodyOverride? _bodyOverride;

    // The choice whose extras still need putting on the body once it exists
    private (RobotSlotPrototype Slot, RobotSlotChoice Choice, string Name)? _finishing;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        SubscribeLocalEvent<RobotBodyOverrideEvent>(OnBodyOverride); // #Cythisiax Added - Wizden spawn code lives in Shared, so it asks by event
        RebuildLookup();
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<RobotSlotPrototype>())
            RebuildLookup();
    }

    private void RebuildLookup()
    {
        _byJob.Clear();
        foreach (var slot in _proto.EnumeratePrototypes<RobotSlotPrototype>())
        {
            if (slot.Abstract || slot.Job is not { } job || slot.AllChoices.Count == 0)
                continue;

            _byJob[job] = slot;
        }
    }

    public bool TryGetSlot(string? jobId, [NotNullWhen(true)] out RobotSlotPrototype? slot)
    {
        slot = null;
        return jobId != null && _byJob.TryGetValue(jobId, out slot);
    }

    /// <summary>
    /// Called by the game ticker once it knows the player's job but before it makes them anything.
    /// For a robot job with no pick yet this opens the popup and says to stop, so nothing spawns.
    /// Once they pick, the popup runs the spawn again and this lets it through.
    /// </summary>
    public bool HoldForPick(ICommonSession player, HumanoidCharacterProfile character, EntityUid station, string jobId, bool lateJoin, bool silent)
    {
        if (!TryGetSlot(jobId, out var slot))
            return false;

        if (_pending is { } pending && pending.User == player.UserId && pending.JobId == jobId)
            return false;

        if (_open.Remove(player.UserId, out var old))
            old.Close();

        var eui = new RobotSlotPickerEui(this, slot.ID, character, station, jobId, lateJoin, silent);
        _open[player.UserId] = eui;
        _eui.OpenEui(eui, player);
        return true;
    }

    public void PickerClosed(NetUserId user, RobotSlotPickerEui eui)
    {
        if (_open.TryGetValue(user, out var current) && current == eui)
            _open.Remove(user);
    }

    /// <summary>
    /// The player picked a body and a name on the popup. Checks it is still allowed, then spawns them.
    /// Hands back a message to show them if it didn't work, or nothing if they spawned.
    /// </summary>
    public string? ConfirmPick(ICommonSession player, RobotSlotPrototype slot, int index, string typedName,
        HumanoidCharacterProfile character, EntityUid station, string jobId, bool lateJoin, bool silent)
    {
        if (index < 0 || index >= slot.AllChoices.Count)
            return Loc.GetString("robot-slot-picker-error-gone");

        var choice = slot.AllChoices[index];
        if (!CanUseChoice(player, choice))
            return Loc.GetString("robot-slot-picker-error-whitelist");

        if (_ticker.RunLevel != GameRunLevel.InRound)
            return Loc.GetString("robot-slot-picker-error-round");

        if (_ticker.PlayerGameStatuses.TryGetValue(player.UserId, out var status) && status == PlayerGameStatus.JoinedGame)
            return Loc.GetString("robot-slot-picker-error-joined");

        // Somebody else may have taken the last slot while they were picking
        if (!Exists(station)
            || !_stationJobs.TryGetJobSlot(station, jobId, out var slots)
            || slots is 0)
        {
            return Loc.GetString("robot-slot-picker-error-full");
        }

        var name = CleanName(typedName, choice, character);
        _pending = (player.UserId, jobId, slot, index, name);
        try
        {
            _ticker.SpawnRobotSlotPlayer(player, character, station, jobId, lateJoin, silent);
        }
        finally
        {
            _pending = null;
            _bodyOverride = null;
            _finishing = null;
        }

        return null;
    }

    /// <summary>
    /// Called by the game ticker right before it spawns someone. For a robot pick this turns the
    /// character into the robot they picked, with the name they typed, and tells the spawn code
    /// which body to make.
    /// </summary>
    public HumanoidCharacterProfile BeginSpawn(NetUserId user, string jobId, HumanoidCharacterProfile character)
    {
        _bodyOverride = null;
        _finishing = null;

        if (_pending is not { } pending || pending.User != user || pending.JobId != jobId)
            return character;

        var choice = pending.Slot.AllChoices[pending.Index];
        _finishing = (pending.Slot, choice, pending.Name);

        if (choice.Species is { } species && _proto.HasIndex(species))
        {
            // A species body always takes the normal spawn, even on a job that usually makes one fixed mob
            _bodyOverride = new RobotBodyOverride(null);
            return MakeRobotProfile(character, species, pending.Name);
        }

        if (choice.Entity is { } entity && _proto.HasIndex(entity))
        {
            _bodyOverride = new RobotBodyOverride(entity);
            return character.WithName(pending.Name);
        }

        Log.Warning($"Robot slot {pending.Slot.ID} has a choice at {pending.Index} with no valid species or mob");
        return character;
    }

    /// <summary>
    /// The spawn code asks this once per spawn. Nothing means spawn the way the job normally would.
    /// </summary>
    public RobotBodyOverride? TakeBodyOverride()
    {
        var body = _bodyOverride;
        _bodyOverride = null;
        return body;
    }

    private void OnBodyOverride(ref RobotBodyOverrideEvent args)
    {
        if (args.Handled || TakeBodyOverride() is not { } body)
            return;

        args.Handled = true;
        args.Entity = body.Entity;
    }

    /// <summary>
    /// Called by the game ticker once the body exists, puts on the picked body's own gear, extras and faction badge.
    /// </summary>
    public void FinishSpawn(EntityUid mob, JobPrototype job, EntityUid station)
    {
        if (_finishing is not { } finishing)
            return;

        _finishing = null;

        if (finishing.Choice.StartingGear is { } gear)
        {
            _spawning.EquipStartingGear(mob, gear);
            // #Cythisiax Fixed - this gear's ID tag comes after the job's tags were named, so it stayed blank (bug 201)
            _spawning.SetPdaAndIdCardData(mob, finishing.Name, job, station);
        }

        ApplyChoiceExtras(mob, finishing.Slot, finishing.Choice);

        // The call sign component names the body itself, put back the name picked on the popup so the manifest matches
        if (Name(mob) != finishing.Name)
            _meta.SetEntityName(mob, finishing.Name);
    }

    /// <summary>
    /// True if the player may pick this body. Robots that need a whitelist in character setup
    /// need the same whitelist here, so a faction slot isn't a way around it.
    /// Plain mob bodies have no species whitelist, their job's own whitelist already covers them.
    /// </summary>
    public bool CanUseChoice(ICommonSession player, RobotSlotChoice choice)
    {
        if (!_cfg.GetCVar(CCVars.GameRoleWhitelist))
            return true;

        if (choice.Species is not { } speciesId || !_proto.TryIndex(speciesId, out var species))
            return true;

        if (!species.WhitelistRequired)
            return true;

        return species.JobWhitelistUnlock is { } unlock && _jobWhitelist.IsWhitelisted(player.UserId, unlock);
    }

    /// <summary>
    /// Builds the popup buttons for a slot, leaving off the bodies this player isn't whitelisted for.
    /// </summary>
    public List<RobotSlotPickerEntry> BuildEntries(RobotSlotPrototype slot, ICommonSession player,
        HumanoidCharacterProfile character, Dictionary<int, string> names)
    {
        var entries = new List<RobotSlotPickerEntry>();
        for (var i = 0; i < slot.AllChoices.Count; i++)
        {
            var choice = slot.AllChoices[i];
            if (!CanUseChoice(player, choice))
                continue;

            string? preview;
            string label;

            if (choice.Species is { } speciesId && _proto.TryIndex(speciesId, out var species))
            {
                preview = species.Prototype.Id;
                label = Loc.GetString(species.Name);
            }
            else if (choice.Entity is { } entId && _proto.TryIndex(entId, out var entProto))
            {
                preview = entId.Id;
                label = entProto.Name;
            }
            else
            {
                // Broken entry in the yaml, leave it off the popup
                continue;
            }

            if (choice.Name is { } nameId)
                label = Loc.GetString(nameId);

            if (!names.TryGetValue(i, out var suggested))
            {
                suggested = RandomName(choice, character);
                names[i] = suggested;
            }

            entries.Add(new RobotSlotPickerEntry(i, label, preview, suggested));
        }

        return entries;
    }

    /// <summary>
    /// A fresh name for this body: a call sign, or one from the body's own name list if it has one, otherwise the robot
    /// species' naming rules.
    /// </summary>
    public string RandomName(RobotSlotChoice choice, HumanoidCharacterProfile character)
    {
        if (choice.Components.TryGetComponent("RobotCallsign", out var comp)
            && comp is RobotCallsignComponent callsign
            && _proto.TryIndex(callsign.Words, out var words)
            && words.Values.Count > 0)
        {
            return _callsign.MakeCallsign(callsign.Format, words.Values);
        }

        if (choice.NameDataset is { } datasetId
            && _proto.TryIndex(datasetId, out var dataset)
            && dataset.Values.Count > 0)
        {
            return _random.Pick(dataset.Values);
        }

        if (choice.Species is { } species && _proto.HasIndex(species))
        {
            var defaults = HumanoidCharacterProfile.DefaultWithSpecies(species);
            return HumanoidCharacterProfile.GetName(species, defaults.Gender);
        }

        return character.Name;
    }

    /// <summary>
    /// Tidies up a typed name the same way the character editor does, and falls back to a random robot name
    /// if nothing usable is left.
    /// </summary>
    private string CleanName(string typed, RobotSlotChoice choice, HumanoidCharacterProfile character)
    {
        var name = typed.Trim();
        var maxLength = _cfg.GetCVar(CCVars.MaxNameLength); // #Cythisiax Edited - Wizden keeps the limit in a cvar
        if (name.Length > maxLength)
            name = name[..maxLength].Trim();

        if (_cfg.GetCVar(CCVars.RestrictedNames))
        {
            name = RestrictedNameRegex.Replace(name, string.Empty).Trim();
            if (NameSanitizer.ContainsBlockedTerm(name))
                name = string.Empty;
        }

        return string.IsNullOrEmpty(name) ? RandomName(choice, character) : name;
    }

    private HumanoidCharacterProfile MakeRobotProfile(HumanoidCharacterProfile character, ProtoId<SpeciesPrototype> species, string name)
    {
        // Faction robots are stock bodies, the only personal things they keep are the name they typed and their pronouns.
        // Their look, size, flavor text and custom species name all reset to the robot's defaults.
        // Personal robot looks are only for the wastelander robot jobs picked in character setup.
        var robotDefaults = HumanoidCharacterProfile.DefaultWithSpecies(species);
        return character
            .WithSpecies(species)
            .WithCharacterAppearance(robotDefaults.Appearance)
            .WithSex(robotDefaults.Sex)
            .WithVoice(_proto.Index(species).DefaultSoundsBySex[(int) robotDefaults.Sex]) // #Cythisiax Fixed - the robot kept the character's human voice
            .WithFlavorText(string.Empty)
            .WithName(name); // #Cythisiax Edited - Wizden profiles have no height, width or custom species name
    }

    private void ApplyChoiceExtras(EntityUid mob, RobotSlotPrototype slot, RobotSlotChoice choice)
    {
        // Per body extras go on first, they replace any matching component the job already gave
        if (choice.Components.Count > 0)
            EntityManager.AddComponents(mob, choice.Components);

        if (string.IsNullOrEmpty(slot.MarkRsi) || string.IsNullOrEmpty(slot.MarkState))
            return;

        var mark = EnsureComp<RobotFactionMarkComponent>(mob);
        mark.Rsi = slot.MarkRsi;
        mark.State = slot.MarkState;
        mark.Offset = choice.MarkOffset;
        Dirty(mob, mark);
    }
}

/// <summary>
/// Which body the spawn code should make for a robot slot pick. With an entity it spawns that mob,
/// without one it makes the species body from the profile even if the job normally makes a fixed mob.
/// </summary>
public readonly record struct RobotBodyOverride(EntProtoId? Entity);
