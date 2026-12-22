// #Cythisiax Added - Colours a robot's body picture with its profile colour (issue 102). The colour sits on the
// layer, so the walking and dead pictures that swap in on the same layer keep it.
using Content.Client.DamageState;
using Content.Shared._ft14.Silicon;
using Robust.Client.GameObjects;

namespace Content.Client._ft14.Silicon;

public sealed partial class F14RobotTintVisualsSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<F14RobotTintComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<F14RobotTintComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<F14RobotTintComponent, F14RobotTintChangedEvent>(OnChanged); // lobby preview dummies
    }

    private void OnStartup(Entity<F14RobotTintComponent> ent, ref ComponentStartup args)
    {
        Apply(ent);
    }

    private void OnState(Entity<F14RobotTintComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Apply(ent);
    }

    private void OnChanged(Entity<F14RobotTintComponent> ent, ref F14RobotTintChangedEvent args)
    {
        Apply(ent);
    }

    private void Apply(Entity<F14RobotTintComponent> ent)
    {
        if (ent.Comp.SkinColor is not { } color
            || !TryComp<SpriteComponent>(ent, out var sprite)
            || !_sprite.LayerMapTryGet((ent.Owner, sprite), DamageStateVisualLayers.Base, out var layer, false))
            return;

        _sprite.LayerSetColor((ent.Owner, sprite), layer, color);
    }
}
