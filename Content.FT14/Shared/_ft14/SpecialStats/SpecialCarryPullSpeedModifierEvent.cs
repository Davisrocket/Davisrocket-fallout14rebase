namespace Content.Shared._ft14.SpecialStats;

[ByRefEvent]
public record struct SpecialCarryPullSpeedModifierEvent(EntityUid User, float Multiplier = 1f)
{
    public void ModifySpeed(float multiplier)
    {
        Multiplier *= multiplier;
    }
}
