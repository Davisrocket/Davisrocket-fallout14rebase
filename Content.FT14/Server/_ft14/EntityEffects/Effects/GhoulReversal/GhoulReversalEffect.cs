// #Cythisiax Edited - ported from fork: EntityEffectBase + EntityEffectSystem (Wizden); the ghoul species swap is a polymorph, see GhoulReversalSystem; private chat messages replaced by self popups; profile update path kept but gated by UpdateDatabaseProfile

using Content.Server._ft14.GhoulReversal;
using Content.Server.Chat.Systems;
using Content.Server.Preferences.Managers;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.EntityEffects;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Popups;
using Content.Shared.Preferences;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Server.Player; // #Cythisiax Added - Wizden namespace
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

using Content.Shared._ft14.EntityEffects.Effects; // #Cythisiax Added - effect data class moved to Shared so the client can load reagents
namespace Content.Server._ft14.EntityEffects.Effects.GhoulReversal;


/// <inheritdoc cref="EntityEffectSystem{T,TEffect}"/>
public sealed partial class GhoulReversalEffectEntityEffectSystem : EntityEffectSystem<HumanoidProfileComponent, GhoulReversalEffect>
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IServerPreferencesManager _prefs = default!;
    [Dependency] private IServerNetManager _net = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private GhoulReversalSystem _reversal = default!; // #Cythisiax Added
    [Dependency] private SharedPopupSystem _popup = default!;

    protected override void Effect(Entity<HumanoidProfileComponent> entity, ref EntityEffectEvent<GhoulReversalEffect> args)
    {
        var uid = entity.Owner;
        var effect = args.Effect;

        if (!effect.GhoulSpecies.Contains(entity.Comp.Species.Id))
            return;

        // Round-start ghouls have no timer - permanently blocked
        if (!TryComp<GhoulificationTimeComponent>(uid, out var timeComp))
        {
            _popup.PopupEntity(Loc.GetString("ghoul-reversal-reagent-too-old"), uid, uid);
            return;
        }

        var elapsed = DateTime.UtcNow - timeComp.GhoulifiedAtUtc;
        if (elapsed.TotalHours > timeComp.ReversibleWindowHours)
        {
            _popup.PopupEntity(Loc.GetString("ghoul-reversal-reagent-too-old"), uid, uid);
            return;
        }

        // Validate target species
        if (!_proto.HasIndex<SpeciesPrototype>(effect.TargetSpecies))
            return;

        // #Cythisiax Fixed - actually change them back. The ghoul's resistances, feral timers and radiation healing go
        // away with the ghoul body, and everything below runs on the new one.
        if (_reversal.ReturnToSpecies(uid, effect.TargetSpecies) is not { } human)
            return;

        uid = human;

        // Private transformation message to the target only.
        _popup.PopupEntity(Loc.GetString("ghoul-reversal-reagent-self"), uid, uid);

        // Emote visible to nearby bystanders - emote system prefixes the entity name.
        _chat.TrySendInGameICMessage(uid,
            Loc.GetString("ghoul-reversal-reagent-others"),
            InGameICChatType.Emote, ChatTransmitRange.Normal, ignoreActionBlocker: true);

        // Update the database profile so the reversion persists across rounds.
        if (effect.UpdateDatabaseProfile)
            UpdateProfileAsync(uid, effect.TargetSpecies);
    }

    // Note for future contributors: We do not use this currently
    private async void UpdateProfileAsync(EntityUid uid, string targetSpecies)
    {
        try
        {
            if (!_playerManager.TryGetSessionByEntity(uid, out var session))
                return;

            var preferences = _prefs.GetPreferences(session.UserId);
            if (!preferences.Characters.TryGetValue(preferences.SelectedCharacterIndex, out var profile))
                return;

            var newProfile = profile.WithSpecies(targetSpecies);
            await _prefs.SetProfile(session.UserId, preferences.SelectedCharacterIndex, newProfile);

            var updatedPrefs = _prefs.GetPreferences(session.UserId);
            var msg = new MsgPreferencesAndSettings
            {
                Preferences = updatedPrefs,
                Settings = new GameSettings
                {
                    MaxCharacterSlots = _cfg.GetCVar(CCVars.GameMaxCharacterSlots)
                }
            };
            _net.ServerSendMessage(msg, session.Channel);
        }
        catch (Exception ex)
        {
            Log.Error($"GhoulReversalEffect: Failed to update character profile: {ex}");
        }
    }
}
