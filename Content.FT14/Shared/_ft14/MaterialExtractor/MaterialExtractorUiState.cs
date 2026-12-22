using System;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.MaterialExtractor;

[Serializable, NetSerializable]
public enum MaterialExtractorUiKey
{
    Key
}

[Serializable, NetSerializable]
public sealed class MaterialExtractorStartMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class MaterialExtractorStopMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class MaterialExtractorEjectFuelMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class MaterialExtractorUiState : BoundUserInterfaceState
{
    public bool Running;
    public float Fuel;
    public float FuelCapacity;
    public bool Unattended;
    public bool FuelDepleted;

    // #Cythisiax Fixed - value equality so SetUiState skips identical states instead of resending every tick
    public override bool Equals(object? obj)
    {
        return obj is MaterialExtractorUiState o
               && o.Running == Running
               && o.Fuel.Equals(Fuel)
               && o.FuelCapacity.Equals(FuelCapacity)
               && o.Unattended == Unattended
               && o.FuelDepleted == FuelDepleted;
    }

    public override int GetHashCode() => HashCode.Combine(Running, Fuel, FuelCapacity, Unattended, FuelDepleted);
}
