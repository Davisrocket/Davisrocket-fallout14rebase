// #Misfits Add - Generic system for training items that grant character traits.
using Content.Shared._ft14.Traits;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.Traits;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Traits;

public sealed partial class GrantTraitSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GrantTraitComponent, UseInHandEvent>(OnUseInHand);
    }

    private void OnUseInHand(EntityUid uid, GrantTraitComponent comp, UseInHandEvent args)
    {
        if (args.Handled)
            return;

        var user = args.User;

        foreach (var entry in comp.AlreadyKnownComponents.Values)
        {
            if (!HasComp(user, entry.Component.GetType()))
                continue;

            if (comp.AlreadyKnownMessage != null)
                _popup.PopupEntity(Loc.GetString(comp.AlreadyKnownMessage.Value), uid, user, PopupType.Small);

            return;
        }

        if (!_prototype.TryIndex<TraitPrototype>(comp.Trait, out var trait))
            return;

        // #Cythisiax Changed - Wizden's TraitSystem only applies traits at spawn: apply this one the same way
        // (whitelist/blacklist gate, then its components, then its JobSpecials), as AddTraitSpecial does
        if (_whitelist.IsWhitelistFail(trait.Whitelist, user) || _whitelist.IsWhitelistPass(trait.Blacklist, user))
            return;
#pragma warning disable CS0618 // TraitPrototype.Components is still the compatibility path TraitSystem uses
        if (trait.Components.Count > 0)
            EntityManager.AddComponents(user, trait.Components, false);
#pragma warning restore CS0618
        foreach (var special in trait.Specials)
            special.AfterEquip(user);

        if (comp.LearnMessage != null)
            _popup.PopupEntity(Loc.GetString(comp.LearnMessage.Value), uid, user, PopupType.Large);

        if (comp.SoundOnUse != null)
            _audio.PlayEntity(comp.SoundOnUse, user, user);

        args.Handled = true;

        if (comp.MultiUse)
            return;

        if (!string.IsNullOrEmpty(comp.SpawnedProto))
            Spawn(comp.SpawnedProto, Transform(uid).Coordinates);

        QueueDel(uid);
    }
}
