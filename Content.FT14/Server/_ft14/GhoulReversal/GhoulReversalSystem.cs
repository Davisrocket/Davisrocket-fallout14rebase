// #Misfits Change
// #Cythisiax Edited - ported from fork: Wizden humanoid API (HumanoidProfileComponent.Species), SharedMindSystem, session lookup via IPlayerManager, popups replace private chat messages; the species swap is a polymorph
using Content.Shared.Chemistry.Events; // #Cythisiax Added - Wizden namespace
using System.Threading.Tasks;
using Content.Server._ft14.Ghoul;
using Content.Server._ft14.GhoulReversal;
using Content.Server.Chat.Systems;
using Content.Server.Polymorph.Components; // #Cythisiax Added
using Content.Server.Polymorph.Systems; // #Cythisiax Added
using Content.Server.Preferences.Managers;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.Chemistry.Components;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Mind;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems; // #Cythisiax Added
using Content.Shared.Polymorph; // #Cythisiax Added
using Content.Shared.Popups;
using Content.Shared.Preferences;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.GhoulReversal;

/// <summary>
/// Handles reversing ghoul species back to human when injected with a de-ghoulification syringe.
/// Updates both the in-game entity and database character profile so the change persists.
/// </summary>
public sealed partial class GhoulReversalSystem : EntitySystem
{
    [Dependency] private IServerPreferencesManager _prefs = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IServerNetManager _netManager = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private PolymorphSystem _polymorph = default!; // #Cythisiax Added
    [Dependency] private MobThresholdSystem _mobThreshold = default!; // #Cythisiax Added

    private static readonly ProtoId<PolymorphPrototype> ReversalPolymorph = "GhoulReversalPolymorph"; // #Cythisiax Added

    private int MaxCharacterSlots => _cfg.GetCVar(CCVars.GameMaxCharacterSlots);

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GhoulReversalComponent, InjectorDoAfterEvent>(OnInjectorDoAfter);
    }

    private void OnInjectorDoAfter(EntityUid uid, GhoulReversalComponent component, InjectorDoAfterEvent args)
    {
        if (args.Cancelled || args.Args.Target == null)
            return;

        var target = args.Args.Target.Value;
        var user = args.Args.User;

        if (!HasComp<HumanoidProfileComponent>(target) || !HasComp<MobStateComponent>(target))
            return;

        ReverseGhoul(target, user, component);
    }

    // #Cythisiax Added - Wizden has no runtime species swap, so the ghoul is changed back by polymorph
    /// <summary>
    /// Turns a ghoul into another species, keeping their mind, name, gear and wounds. Someone who ghoulified this round
    /// gets their old body back. Returns the new body, or null if it didn't work.
    /// </summary>
    public EntityUid? ReturnToSpecies(EntityUid ghoul, ProtoId<SpeciesPrototype> species)
    {
        if (TryComp<PolymorphedEntityComponent>(ghoul, out var morphed)
            && morphed.Parent is { } original
            && !TerminatingOrDeleted(original)
            && TryComp<HumanoidProfileComponent>(original, out var profile)
            && profile.Species == species)
        {
            // The old body died of radiation, so it has to be let out of death before it takes on the ghoul's wounds.
            _mobThreshold.SetAllowRevives(original, true);
            var reverted = _polymorph.Revert((ghoul, morphed));
            _mobThreshold.SetAllowRevives(original, false);

            if (reverted != null)
                return reverted;
        }

        if (!_prototype.TryIndex(species, out var speciesProto))
            return null;

        var config = _prototype.Index(ReversalPolymorph).Configuration with { Entity = speciesProto.Prototype };
        return _polymorph.PolymorphEntity(ghoul, config);
    }

    private async void ReverseGhoul(EntityUid target, EntityUid user, GhoulReversalComponent component)
    {
        if (!Exists(target) || Deleted(target))
            return;

        if (!TryComp<HumanoidProfileComponent>(target, out var humanoid))
            return;

        // Only work on ghoul species
        if (!component.GhoulSpecies.Contains(humanoid.Species.Id))
        {
            // Private message to the injector only - target is not a ghoul.
            _popup.PopupEntity(Loc.GetString(component.NotGhoulMessage), user, user);
            return;
        }

        // Validate target species prototype exists
        if (!_prototype.HasIndex<SpeciesPrototype>(component.TargetSpecies))
        {
            Log.Error($"GhoulReversalSystem: TargetSpecies '{component.TargetSpecies}' is not a valid species prototype.");
            return;
        }

        // #Cythisiax Fixed - actually change them back, everything below runs on the new body
        if (ReturnToSpecies(target, component.TargetSpecies) is not { } human)
        {
            Log.Error($"GhoulReversalSystem: could not turn {ToPrettyString(target)} into {component.TargetSpecies}.");
            return;
        }

        target = human;

        // Private transformation message to the target only.
        _popup.PopupEntity(Loc.GetString(component.TransformationMessage), target, target);

        // Emote visible to nearby bystanders - emote system prefixes the entity name.
        _chat.TrySendInGameICMessage(target,
            Loc.GetString(component.TransformationOthersMessage),
            InGameICChatType.Emote, ChatTransmitRange.Normal, ignoreActionBlocker: true);

        // Update the database profile so the reversion persists across rounds
        if (component.UpdateDatabaseProfile
            && _mind.TryGetMind(target, out _, out _)
            && _playerManager.TryGetSessionByEntity(target, out var session))
        {
            var prefs = _prefs.GetPreferences(session.UserId);
            await UpdateCharacterProfile(session, prefs.SelectedCharacterIndex, component);
        }
    }

    private async Task UpdateCharacterProfile(ICommonSession session, int slot, GhoulReversalComponent component)
    {
        try
        {
            var userId = session.UserId;
            var prefs = _prefs.GetPreferences(userId);
            if (prefs == null || !prefs.Characters.TryGetValue(slot, out var profile))
                return;

            // Revert the species to human in the saved profile
            var newProfile = profile.WithSpecies(component.TargetSpecies);
            await _prefs.SetProfile(userId, slot, newProfile);

            SendPreferencesToClient(session);
        }
        catch (Exception ex)
        {
            Log.Error($"GhoulReversalSystem: Failed to update character profile during ghoul reversal: {ex}");
        }
    }

    private void SendPreferencesToClient(ICommonSession session)
    {
        try
        {
            var prefs = _prefs.GetPreferences(session.UserId);
            var msg = new MsgPreferencesAndSettings
            {
                Preferences = prefs,
                Settings = new GameSettings
                {
                    MaxCharacterSlots = MaxCharacterSlots
                }
            };
            _netManager.ServerSendMessage(msg, session.Channel);
        }
        catch (Exception ex)
        {
            Log.Error($"GhoulReversalSystem: Failed to send updated preferences to client: {ex}");
        }
    }
}
