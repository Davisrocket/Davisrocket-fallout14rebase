// #Cythisiax Added - ported from fork Content.Shared/_Misfits/WaterPlant/FreezesInSnowSystem.cs
// Wells freeze while it snows. Any snowfall weather on the map counts, even light snow that is
// only just starting. Trying to fill a bottle or bucket from a frozen well gives nothing and says
// the water is frozen. Once the snow stops the well works again.
// Wizden weather is a status effect on the map entity, so "snowing" means one of the snowfall
// weather status effects is active on the well's map with a non-zero strength.

using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Weather;

namespace Content.Shared._ft14.WaterPlant;

public sealed partial class FreezesInSnowSystem : EntitySystem
{
    [Dependency] private SharedWeatherSystem _weather = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    /// <summary>
    /// Weather status effect prototypes that count as snow.
    /// </summary>
    private static readonly HashSet<string> SnowWeathers = new()
    {
        "WeatherSnowfallLight",
        "WeatherSnowfallMedium",
        "WeatherSnowfallHeavy",
    };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FreezesInSnowComponent, SolutionTransferAttemptEvent>(OnTransferAttempt);
    }

    private void OnTransferAttempt(Entity<FreezesInSnowComponent> ent, ref SolutionTransferAttemptEvent args)
    {
        // only stop water coming out of the well, pouring into it is left alone
        if (args.From != ent.Owner || args.CancelReason != null)
            return;

        if (IsSnowing(ent.Owner))
            args.Cancel(Loc.GetString(ent.Comp.FrozenMessage.Id));
    }

    /// <summary>
    /// Returns true if any snowfall weather is currently active on the map this entity is on.
    /// </summary>
    public bool IsSnowing(EntityUid uid)
    {
        if (Transform(uid).MapUid is not { } mapUid)
            return false;

        if (!_statusEffects.TryEffectsWithComp<WeatherStatusEffectComponent>(mapUid, out var effects))
            return false;

        foreach (var effect in effects)
        {
            if (MetaData(effect.Owner).EntityPrototype?.ID is not { } protoId || !SnowWeathers.Contains(protoId))
                continue;

            if (_weather.GetWeatherPercent(new Entity<StatusEffectComponent>(effect.Owner, effect.Comp2)) > 0f)
                return true;
        }

        return false;
    }
}
