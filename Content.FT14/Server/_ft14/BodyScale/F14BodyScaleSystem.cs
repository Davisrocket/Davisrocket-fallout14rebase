// #Cythisiax Added - Fallout14 height and weight sliders. Loads and saves what the lobby editor sets, and on spawn
// sizes the character's sprite with Wizden's ScaleVisuals. Looks only: the hitbox and mass don't change.
using System.Numerics;
using System.Threading.Tasks;
using Content.Server.Database;
using Content.Server.Preferences.Managers;
using Content.Shared._ft14.BodyScale;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid;
using Content.Shared.Preferences;
using Content.Shared.Sprite;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._ft14.BodyScale;

public sealed partial class F14BodyScaleSystem : EntitySystem
{
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IServerPreferencesManager _prefs = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedScaleVisualsSystem _scale = default!;
    [Dependency] private Content.Server._ft14.PowerArmor.PowerArmorScaleSystem _powerArmorScale = default!;

    private const int MaxNameLength = 64;
    private static readonly TimeSpan SaveCooldown = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan RequestWindow = TimeSpan.FromSeconds(10);
    private const int MaxRequestsPerWindow = 30;

    // a new character's row may not be in the database yet when its scale arrives, so a save tries a few times
    private const int SaveTries = 5;
    private static readonly TimeSpan SaveRetryDelay = TimeSpan.FromSeconds(1);

    private readonly Dictionary<NetUserId, TimeSpan> _saveNext = new();
    private readonly Dictionary<NetUserId, (TimeSpan Start, int Count)> _requests = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<RequestBodyScaleEvent>(OnRequest);
        SubscribeNetworkEvent<SaveBodyScaleEvent>(OnSave);
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);
        SubscribeLocalEvent<HumanoidProfileComponent, MapInitEvent>(OnProfileMapInit);
    }

    /// <summary>
    /// Every species mob starts at its species' default size, so NPCs and admin spawns (which never get a
    /// PlayerSpawnCompleteEvent) are drawn like players, e.g. Super Mutants at 1.5x. A player's saved size
    /// replaces this on spawn. A mob that already has a scale (loaded from a save) keeps it.
    /// </summary>
    private void OnProfileMapInit(Entity<HumanoidProfileComponent> ent, ref MapInitEvent args)
    {
        if (HasComp<ScaleVisualsComponent>(ent))
            return;

        var scale = F14BodyScalePrototype.For(_proto, ent.Comp.Species).Default;
        if (scale == Vector2.One)
            return;

        _scale.SetSpriteScale(ent.Owner, scale);
    }

    private async void OnRequest(RequestBodyScaleEvent ev, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (!RequestAllowed(session) || SlotProfile(session, ev.Slot) is not { } profile)
            return;

        try
        {
            var row = await _db.GetProfileScaleAsync(session.UserId, ev.Slot);
            Reply(session, ev.Slot, profile.Species, row);
        }
        catch (Exception e)
        {
            Log.Error($"Failed to load body scale for {session.Name} slot {ev.Slot}: {e}");
        }
    }

    private async void OnSave(SaveBodyScaleEvent ev, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (string.IsNullOrWhiteSpace(ev.CharacterName) || ev.CharacterName.Length > MaxNameLength
            || !float.IsFinite(ev.Height) || !float.IsFinite(ev.Width) || !SaveAllowed(session))
            return;

        try
        {
            for (var attempt = 0; attempt < SaveTries; attempt++)
            {
                if (attempt > 0)
                    await Task.Delay(SaveRetryDelay);
                if (session.Status == SessionStatus.Disconnected)
                    return;

                // only the sender's own character in that slot, and only inside its species' range
                if (SlotProfile(session, ev.Slot) is not { } profile || profile.Name != ev.CharacterName)
                    continue;

                var scale = F14BodyScalePrototype.For(_proto, profile.Species).Clamp(ev.Height, ev.Width);
                if (!await _db.SetProfileScaleAsync(session.UserId, ev.Slot, ev.CharacterName, scale.Y, scale.X))
                    continue;

                if (session.Status != SessionStatus.Disconnected)
                    RaiseNetworkEvent(new BodyScaleStateEvent(ev.Slot, true, scale.Y, scale.X), session);
                return;
            }

            Log.Warning($"Body scale for {session.Name} slot {ev.Slot} was not saved, the character wasn't found");
        }
        catch (Exception e)
        {
            Log.Error($"Failed to save body scale for {session.Name} slot {ev.Slot}: {e}");
        }
    }

    private async void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        var mob = args.Mob;
        var session = args.Player;
        var range = F14BodyScalePrototype.For(_proto, args.Profile.Species);
        if (range.Fixed)
            return;

        try
        {
            Vector2 scale = range.Default;
            if (SpawnSlot(session, args.Profile) is { } slot
                && await _db.GetProfileScaleAsync(session.UserId, slot) is { } row)
                scale = range.Clamp(row.Height, row.Width);

            if (TerminatingOrDeleted(mob))
                return;
            // Already in power armour (loadout suit): keep the body scale for when it comes off
            if (_powerArmorScale.TryHoldBodyScale(mob, scale))
                return;

            if (scale == Vector2.One && !HasComp<ScaleVisualsComponent>(mob))
                return;

            _scale.SetSpriteScale(mob, scale);
        }
        catch (Exception e)
        {
            Log.Error($"Failed to apply body scale for {session.Name}: {e}");
        }
    }

    private void Reply(ICommonSession session, int slot, string species, F14ProfileScale? row)
    {
        if (session.Status == SessionStatus.Disconnected)
            return;

        if (row == null)
        {
            RaiseNetworkEvent(new BodyScaleStateEvent(slot, false, 0f, 0f), session);
            return;
        }

        var scale = F14BodyScalePrototype.For(_proto, species).Clamp(row.Height, row.Width);
        RaiseNetworkEvent(new BodyScaleStateEvent(slot, true, scale.Y, scale.X), session);
    }

    private HumanoidCharacterProfile? SlotProfile(ICommonSession session, int slot)
    {
        if (!_prefs.TryGetCachedPreferences(session.UserId, out var prefs)
            || !prefs.Characters.TryGetValue(slot, out var profile))
            return null;
        return profile;
    }

    // the slot the spawning character is saved in. Round start can pick any enabled character, not only the selected one
    private int? SpawnSlot(ICommonSession session, HumanoidCharacterProfile spawned)
    {
        if (!_prefs.TryGetCachedPreferences(session.UserId, out var prefs))
            return null;

        foreach (var (slot, profile) in prefs.Characters)
        {
            if (ReferenceEquals(profile, spawned) || profile.MemberwiseEquals(spawned))
                return slot;
        }

        return null;
    }

    private bool SaveAllowed(ICommonSession session)
    {
        var now = _timing.RealTime;
        if (_saveNext.TryGetValue(session.UserId, out var next) && now < next)
            return false;

        _saveNext[session.UserId] = now + SaveCooldown;
        return true;
    }

    private bool RequestAllowed(ICommonSession session)
    {
        var now = _timing.RealTime;
        if (!_requests.TryGetValue(session.UserId, out var window) || now - window.Start > RequestWindow)
            window = (now, 0);

        window.Count++;
        _requests[session.UserId] = window;
        return window.Count <= MaxRequestsPerWindow;
    }
}
