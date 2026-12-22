// #Cythisiax Edited - ported onto Wizden's client physics prediction hooks. Based on the predicted projectile code
// the fork took from RMC.

using Content.Shared._ft14.Weapons.Ranged.Prediction;
using Robust.Client.GameObjects;
using Robust.Client.Physics;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Client._ft14.Weapons.Ranged.Prediction;

/// <summary>
/// Keeps the physics of client-only visual entities (spent casings) running without waiting for the server and
/// without the prediction reset putting them back. Put <see cref="VisualPhysComponent"/> on anything that needs it.
/// The engine asks <see cref="UpdateIsPredictedEvent"/> which bodies are predicted, so the component just answers yes.
/// Before each physics step the position is saved, and after a replayed step it is put back, so replayed ticks do
/// not move the entity twice.
/// </summary>
public sealed partial class ClientPredictPhysSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private Robust.Client.Physics.PhysicsSystem _physics = default!; // #Cythisiax Fixed - PhysicsSystem is also a namespace here
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PhysicsUpdateBeforeSolveEvent>(OnBeforeSolve);
        SubscribeLocalEvent<PhysicsUpdateAfterSolveEvent>(OnAfterSolve);
        SubscribeLocalEvent<VisualPhysComponent, UpdateIsPredictedEvent>(OnUpdatePredicted);
        SubscribeLocalEvent<VisualPhysComponent, ComponentInit>(OnCompInit);
        UpdatesBefore.Add(typeof(TransformSystem));
    }

    /// <summary>
    /// Marks the entity so the physics system asks <see cref="UpdateIsPredictedEvent"/> about it.
    /// </summary>
    private void OnCompInit(Entity<VisualPhysComponent> ent, ref ComponentInit args)
    {
        _physics.UpdateIsPredicted(ent.Owner);
    }

    private void OnUpdatePredicted(Entity<VisualPhysComponent> ent, ref UpdateIsPredictedEvent args)
    {
        args.IsPredicted = true;
    }

    /// <summary>
    /// Raised right before each physics step. Saves where everything is.
    /// </summary>
    private void OnBeforeSolve(ref PhysicsUpdateBeforeSolveEvent args)
    {
        var query = EntityQueryEnumerator<VisualPhysComponent>();
        while (query.MoveNext(out var uid, out var predicted))
        {
            predicted.Coords = Transform(uid).Coordinates;
        }
    }

    /// <summary>
    /// Raised after each physics step. A replayed step puts the entity back where it was.
    /// </summary>
    private void OnAfterSolve(ref PhysicsUpdateAfterSolveEvent args)
    {
        if (_timing.IsFirstTimePredicted)
            return;

        var query = EntityQueryEnumerator<VisualPhysComponent>();
        while (query.MoveNext(out var uid, out var predicted))
        {
            // A saved position relative to the entity itself (map or grid root) cannot be restored.
            if (!predicted.Coords.IsValid(EntityManager) || predicted.Coords.EntityId == uid)
                continue;

            _transform.SetCoordinates(uid, predicted.Coords);
        }
    }
}
