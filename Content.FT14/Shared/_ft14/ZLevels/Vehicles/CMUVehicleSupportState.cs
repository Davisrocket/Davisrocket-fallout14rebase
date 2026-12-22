// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Vehicles/CMUVehicleSupportState.cs @ 6b9050983c; see ATTRIBUTION.md
namespace Content.Shared._ft14.ZLevels.Vehicles;

public readonly record struct CMUVehicleSupportState(
    int SupportedSamples,
    int TotalSamples,
    float UnsupportedFraction,
    float AverageSupportedDistance,
    bool StickyGround)
{
    public bool ShouldTip(float edgeTipUnsupportedFraction)
    {
        return CMUVehicleSupportFootprint.ShouldTip(
            SupportedSamples,
            TotalSamples,
            edgeTipUnsupportedFraction);
    }
}
