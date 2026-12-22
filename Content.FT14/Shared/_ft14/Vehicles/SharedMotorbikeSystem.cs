using Content.Shared.Vehicle;

namespace Content.Shared._ft14.Vehicles;

/// <summary>
/// The part of motorbikes the client predicts: they don't run with an empty tank or on fire.
/// </summary>
public abstract partial class SharedMotorbikeSystem : EntitySystem
{
    [Dependency] protected LandVehicleSystem LandVehicle = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MotorbikeComponent, VehicleCanRunEvent>(OnCanRun);
    }

    private void OnCanRun(Entity<MotorbikeComponent> ent, ref VehicleCanRunEvent args)
    {
        if (!ent.Comp.HasFuel || ent.Comp.Burning)
            args.CanRun = false;
    }
}
