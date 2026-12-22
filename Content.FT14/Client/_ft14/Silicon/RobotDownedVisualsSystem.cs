// #Misfits Change - Applies robot dead-frame visuals while the robot is downed but not dead.
using Content.Client.DamageState;
using Content.Shared._ft14.Silicon;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Standing;
using Robust.Client.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Client._ft14.Silicon;

public sealed partial class RobotDownedVisualsSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RobotDownedVisualsComponent, ComponentStartup>(OnStartup);
        // #Cythisiax Edited - Wizden's StandingState/MobState do not raise AfterAutoHandleState and Wizden systems already
        // subscribe to their events on those components: listen on our own component for the directed change events.
        SubscribeLocalEvent<RobotDownedVisualsComponent, DownedEvent>((uid, comp, _) => UpdateVisual(uid, comp));
        SubscribeLocalEvent<RobotDownedVisualsComponent, StoodEvent>((uid, comp, _) => UpdateVisual(uid, comp));
        SubscribeLocalEvent<RobotDownedVisualsComponent, MobStateChangedEvent>((uid, comp, _) => UpdateVisual(uid, comp));
        // #Cythisiax Added - a knockdown or death the client did not predict only reaches it as new appearance data
        SubscribeLocalEvent<RobotDownedVisualsComponent, AppearanceChangeEvent>(OnAppearanceChange,
            after: new[] { typeof(DamageStateVisualizerSystem) });
    }

    private void OnAppearanceChange(Entity<RobotDownedVisualsComponent> ent, ref AppearanceChangeEvent args)
    {
        UpdateVisual(ent.Owner, ent.Comp, sprite: args.Sprite);
    }

    private void OnStartup(Entity<RobotDownedVisualsComponent> ent, ref ComponentStartup args)
    {
        UpdateVisual(ent.Owner, ent.Comp);
    }

    private void UpdateVisual(
        EntityUid uid,
        RobotDownedVisualsComponent visuals,
        StandingStateComponent? standing = null,
        MobStateComponent? mobState = null,
        SpriteComponent? sprite = null)
    {
        if (!Resolve(uid, ref sprite, false))
            return;

        if (!_sprite.LayerMapTryGet((uid, sprite), DamageStateVisualLayers.Base, out _, false))
            return;

        var isDead = Resolve(uid, ref mobState, false) && mobState.CurrentState == MobState.Dead;
        var isDowned = Resolve(uid, ref standing, false) && !standing.Standing;

        _sprite.LayerSetRsiState((uid, sprite), DamageStateVisualLayers.Base, isDead || isDowned ? visuals.DownedState : visuals.StandingState);
    }
}