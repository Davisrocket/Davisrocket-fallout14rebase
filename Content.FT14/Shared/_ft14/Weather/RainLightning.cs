// Lightning timing worked out from the synced game clock so every player sees the same strikes.
// Ported from the fork SnowCover.cs (the RainLightning half).

namespace Content.Shared._ft14.Weather;

public static class RainLightning
{
    public const double SlotSeconds = 0.25;
    public const double FlashSeconds = 0.9;

    public static long Slot(TimeSpan time)
    {
        return (long) Math.Floor(time.TotalSeconds / SlotSeconds);
    }

    public static bool Strikes(long slot, float perMinute)
    {
        if (perMinute <= 0f)
            return false;

        var chance = perMinute * SlotSeconds / 60.0;
        return SnowCoverMath.Hash((int) slot, 9157) < chance;
    }

    public static float Strength(long slot)
    {
        return 0.6f + 0.4f * SnowCoverMath.Hash((int) slot, 31);
    }

    public static float ThunderDelay(long slot)
    {
        return 0.3f + 2.4f * SnowCoverMath.Hash((int) slot, 77);
    }

    // how bright the sky is from every strike in the last second, a quick double flicker then a fade
    public static float Flash(TimeSpan time, float perMinute)
    {
        if (perMinute <= 0f)
            return 0f;

        var now = Slot(time);
        var back = (long) Math.Ceiling(FlashSeconds / SlotSeconds);
        var total = 0f;

        for (var slot = now - back; slot <= now; slot++)
        {
            if (!Strikes(slot, perMinute))
                continue;

            var age = (float) (time.TotalSeconds - slot * SlotSeconds);
            if (age < 0f || age > FlashSeconds)
                continue;

            float shape;
            if (age < 0.07f)
                shape = 1f;
            else if (age < 0.13f)
                shape = 0.25f;
            else if (age < 0.22f)
                shape = 0.85f;
            else
                shape = 0.85f * MathF.Exp(-(age - 0.22f) * 6f);

            total = MathF.Max(total, shape * Strength(slot));
        }

        return total;
    }
}
