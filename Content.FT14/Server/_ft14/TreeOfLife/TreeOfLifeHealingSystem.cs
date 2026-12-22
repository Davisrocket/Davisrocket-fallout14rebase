using Content.Shared.Damage.Components;
using Content.Server.Damage.Systems;
using Content.Server.Chat.Managers;
using Content.Server._ft14.SmokeSignal;
using Content.Shared._ft14.SmokeSignal;
using Content.Shared._ft14.TreeOfLife;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Robust.Server.GameObjects;
using Robust.Shared.Player;

namespace Content.Server._ft14.TreeOfLife;

/// <summary>
///     Restores player-controlled living mobs near the Tree of Life.
/// </summary>
public sealed partial class TreeOfLifeHealingSystem : EntitySystem
{
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SmokeSignalSystem _signals = default!;
    [Dependency] private StaminaSystem _stamina = default!;

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<TreeOfLifeHealingComponent>();
        while (query.MoveNext(out var uid, out var component))
        {
            component.HealingAccumulator += frameTime;
            var healThisTick = component.HealingAccumulator >= component.HealingCooldown;
            if (healThisTick)
                component.HealingAccumulator %= component.HealingCooldown;

            component.HearthHealingAccumulator += frameTime;
            var hearthThisTick = component.HearthHealingAccumulator >= component.HearthHealingCooldown;
            if (hearthThisTick)
                component.HearthHealingAccumulator %= component.HearthHealingCooldown;

            var hearthActive = TryComp<TreeOfLifeRitesComponent>(uid, out var rites)
                && rites.ActiveRite == TreeOfLifeRite.Hearth;
            // #Cythisiax Fixed - a tree that lost its smoke signal used to blow up every tick, now it still heals and just skips the Tribe only bonus
            TryComp<SmokeSignalComponent>(uid, out var treeSignal);

            // #Cythisiax Added - hunt favour makes the healing stronger, favour is already capped
            var healing = rites != null && rites.HuntFavour > 0f
                ? component.Healing * (1f + rites.HuntFavour * component.HealingPerFavour)
                : component.Healing;

            var nearby = _lookup.GetEntitiesInRange<MobStateComponent>(Transform(uid).Coordinates, component.Range);
            var currentPlayers = new HashSet<EntityUid>();

            foreach (var target in nearby)
            {
                if (!TryComp<ActorComponent>(target, out var actor)
                    || actor.PlayerSession.AttachedEntity != target
                    || _mobState.IsDead(target))
                    continue;

                currentPlayers.Add(target);
                if (component.PlayersInRange.Add(target))
                {
                    var aura = Loc.GetString("tree-of-life-healing-aura");
                    _chat.ChatMessageToOne(ChatChannel.Emotes, aura, aura, EntityUid.Invalid, false, actor.PlayerSession.Channel);
                }

                if (healThisTick && HasComp<DamageableComponent>(target))
                    _damageable.TryChangeDamage(target.Owner, healing, true, origin: uid);

                if (hearthThisTick && hearthActive && treeSignal != null && _signals.IsInDepartment(target, treeSignal))
                {
                    if (HasComp<DamageableComponent>(target))
                        _damageable.TryChangeDamage(target.Owner, healing, true, origin: uid);

                    _stamina.TakeStaminaDamage(target, -component.HearthStaminaRecovery, source: uid);
                }
            }

            component.PlayersInRange.IntersectWith(currentPlayers);
        }
    }
}
