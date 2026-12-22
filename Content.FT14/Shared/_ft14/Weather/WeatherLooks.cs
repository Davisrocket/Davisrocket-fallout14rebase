// #Cythisiax Added - tells whether a weather status effect is drawn by a fork shader look instead of Wizden's scrolling sprite.

namespace Content.Shared._ft14.Weather;

public static class WeatherLooks
{
    /// <summary>
    /// True when the weather entity carries one of the shader look components.
    /// Wizden's StencilOverlay skips these, the client WeatherLookOverlay draws them.
    /// </summary>
    public static bool HasShaderLook(IEntityManager entManager, EntityUid weather)
    {
        return entManager.HasComponent<ParticulateLookComponent>(weather) ||
               entManager.HasComponent<HailLookComponent>(weather) ||
               entManager.HasComponent<SandstormLookComponent>(weather) ||
               entManager.HasComponent<RainfallLookComponent>(weather) ||
               entManager.HasComponent<SnowfallLookComponent>(weather) ||
               entManager.HasComponent<FogLookComponent>(weather) ||
               entManager.HasComponent<SkyGlowLookComponent>(weather);
    }
}
