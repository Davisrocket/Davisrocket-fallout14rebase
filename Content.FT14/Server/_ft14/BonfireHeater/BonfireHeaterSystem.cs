// #Cythisiax Added - ported from fork Content.Server/Temperature/Systems/BonfireHeaterSystem.cs
// Dropped the fork's ConductToInternalTemperature call: that method does not exist in Wizden, and Wizden's
// TemperatureSystem.Update already conducts heat into InternalTemperatureComponent, so calling it again would double-count.
using Content.Server.Chemistry.Components;
using Content.Server.Chemistry.EntitySystems;
using Content.Server.Temperature.Components;
using Content.Shared.Audio;
using Content.Shared.Mobs.Components;
using Content.Shared.Placeable;
using Content.Shared.StepTrigger.Systems;
using Content.Shared.Temperature;
using Content.Shared.Temperature.Systems;

namespace Content.Server.Temperature.Systems;

/// <summary>
/// Handles <see cref="BonfireHeaterComponent"/> updating and events.
/// </summary>
public sealed partial class BonfireHeaterSystem : EntitySystem
{
    [Dependency] private SharedAmbientSoundSystem _ambientSound = default!;
    [Dependency] private SolutionHeaterSystem _solutionHeater = default!;
    [Dependency] private SharedTemperatureSystem _temperature = default!;

    public override void Initialize()
    {
        base.Initialize();

        // Gate the step-trigger so it only fires when the bonfire is actually lit,
        // and only on mobs, not dropped items or placed food sitting on the surface.
        SubscribeLocalEvent<BonfireHeaterComponent, StepTriggerAttemptEvent>(OnStepTriggerAttempt);
    }

    /// <summary>
    /// Cancels step-trigger attempts if the bonfire is not on fire or the tripper is not a mob.
    /// </summary>
    private void OnStepTriggerAttempt(EntityUid uid, BonfireHeaterComponent comp, ref StepTriggerAttemptEvent args)
    {
        var isHotEvent = new IsHotEvent();
        RaiseLocalEvent(uid, isHotEvent);
        if (!isHotEvent.IsHot || !HasComp<MobStateComponent>(args.Tripper))
            args.Cancelled = true;
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<BonfireHeaterComponent, ItemPlacerComponent>();
        while (query.MoveNext(out var uid, out var comp, out var placer))
        {
            var isHotEvent = new IsHotEvent();
            RaiseLocalEvent(uid, isHotEvent);

            _ambientSound.SetAmbience(uid, isHotEvent.IsHot);

            if (TryComp<SolutionHeaterComponent>(uid, out _))
            {
                if (isHotEvent.IsHot)
                    _solutionHeater.TryTurnOn(uid, placer);
                else
                    _solutionHeater.TurnOff(uid);
            }

            if (!isHotEvent.IsHot)
                continue;

            var heatToAdd = comp.BaseHeatMultiplier;
            foreach (var ent in placer.PlacedEntities)
            {
                _temperature.ChangeHeat(ent, heatToAdd, true);
            }
        }
    }
}
