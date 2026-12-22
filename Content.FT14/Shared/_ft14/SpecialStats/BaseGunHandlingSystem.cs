// #Cythisiax Added - ported from fork. Needs the holder relay in SharedGunSystem.RefreshModifiers.
using Content.Shared._ft14.SpecialStats.Components;
using Content.Shared.Weapons.Ranged.Events;

namespace Content.Shared._ft14.SpecialStats;

public sealed partial class BaseGunHandlingSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BaseGunHandlingComponent, GunRefreshModifiersEvent>(OnGunRefresh);
    }

    private void OnGunRefresh(Entity<BaseGunHandlingComponent> ent, ref GunRefreshModifiersEvent args)
    {
        var minAngle = Math.Max(ent.Comp.ClampMin, args.MinAngle * ent.Comp.MinAngleMod + ent.Comp.MinAngleAdd);
        var maxAngle = Math.Min(ent.Comp.ClampMax, args.MaxAngle * ent.Comp.MaxAngleMod + ent.Comp.MaxAngleAdd);
        var increaseAngle = args.AngleIncrease * ent.Comp.AngleIncreaseMod + ent.Comp.AngleIncreaseAdd;

        args.MinAngle = new Angle(minAngle);
        args.MaxAngle = new Angle(maxAngle);
        args.AngleIncrease = new Angle(increaseAngle);
    }
}
