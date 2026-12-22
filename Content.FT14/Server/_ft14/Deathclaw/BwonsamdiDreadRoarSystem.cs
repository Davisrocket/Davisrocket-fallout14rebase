using Content.Server.Actions;
using Content.Server.Chat.Systems;
using Content.Shared._ft14.Deathclaw;
using Content.Shared.Jittering;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.Player;

namespace Content.Server._ft14.Deathclaw;

public sealed partial class BwonsamdiDreadRoarSystem : EntitySystem
{
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedJitteringSystem _jittering = default!;

    private readonly HashSet<EntityUid> _targets = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BwonsamdiComponent, DreadRoarActionEvent>(OnDreadRoar);
    }

    private void OnDreadRoar(Entity<BwonsamdiComponent> ent, ref DreadRoarActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        _actions.StartUseDelay(args.Action.AsNullable()); // #Cythisiax Fixed - Wizden takes Entity<ActionComponent?>?
        _chat.TryEmoteWithChat(ent.Owner, "MisfitsDeathclawRoar"); // #Cythisiax Edited - Wizden emotes have no font size override

        _targets.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, 6f, _targets);
        foreach (var target in _targets)
        {
            if (!TryComp<ActorComponent>(target, out _)
                || !TryComp<MobStateComponent>(target, out var mob)
                || mob.CurrentState != MobState.Alive)
            {
                continue;
            }

            if (target == ent.Owner)
                continue;

            // Use the same pixel-level jitter as drug overdoses. Bwonsamdi is
            // intentionally excluded so the source remains steady while roaring.
            _jittering.DoJitter(target, TimeSpan.FromSeconds(1.5), true, amplitude: 40f, frequency: 8f);

            // refresh:false prevents repeated roars from extending an existing stun loop.
            if (_stun.TryUpdateStunDuration(target, TimeSpan.FromSeconds(1.5))) // #Cythisiax Edited - Wizden stun API; update does not stack repeat roars
            {
                _popup.PopupEntity(
                    Loc.GetString("bwonsamdi-dread-roar-target"),
                    target,
                    target,
                    PopupType.MediumCaution);
            }
        }
    }
}
