// #Cythisiax Added - fork NPC AI (keep distance, flee, reload, heal): HTN classes in _ft14; Wizden's HTN finds them by reflection
using Content.Server.NPC;
using Content.Server.NPC.HTN;
using Content.Server.NPC.HTN.Preconditions;
using Content.Server.NPC.HTN.PrimitiveTasks;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.NPC.Pathfinding;
using Robust.Shared.Map;
using Robust.Shared.Random;

namespace Content.Server._ft14.NPC.HTN;

/// <summary>
/// #Cythisiax Added - picks a spot away from the target that the mob can actually walk to and puts it in the key.
/// Used for running away at low health and for ranged mobs backing off when someone gets too close.
/// It fails when no spot is reachable, so the mob is cornered and the next branch (usually fighting) takes over.
/// </summary>
public sealed partial class PickRetreatPointOperator : HTNOperator
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IRobustRandom _random = default!;
    private PathfindingSystem _pathfinding = default!;
    private SharedTransformSystem _transform = default!;

    /// <summary>
    /// Key that holds the thing we are moving away from.
    /// </summary>
    [DataField]
    public string TargetKey = "Target";

    /// <summary>
    /// Where the chosen spot goes. Point a MoveToOperator at this key.
    /// </summary>
    [DataField]
    public string RetreatKey = "RetreatCoordinates";

    /// <summary>
    /// Where the path to the spot goes, same as the other pick operators.
    /// </summary>
    [DataField]
    public string PathfindKey = NPCBlackboard.PathfindKey;

    /// <summary>
    /// Blackboard key for the most we will run in one go.
    /// </summary>
    [DataField]
    public string DistanceKey = "FleeDistance";

    /// <summary>
    /// If set we only run far enough to end up this far from the target (never less than 2 tiles, never more than the distance key).
    /// Leave empty to always run the full distance.
    /// </summary>
    [DataField]
    public string? DesiredRangeKey;

    /// <summary>
    /// How many directions we try before giving up.
    /// </summary>
    [DataField]
    public int MaxTries = 3;

    private static readonly float[] AngleOffsets = { 0f, 40f, -40f, 80f, -80f };

    // #Cythisiax Edited - Wizden's HTNOperator.Initialize takes the dependency collection
    public override void Initialize(IDependencyCollection deps)
    {
        base.Initialize(deps);
        _pathfinding = _entManager.System<PathfindingSystem>();
        _transform = _entManager.System<SharedTransformSystem>();
    }

    public override async Task<(bool Valid, Dictionary<string, object>? Effects)> Plan(NPCBlackboard blackboard,
        CancellationToken cancelToken)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);

        if (!blackboard.TryGetValue<EntityUid>(TargetKey, out var target, _entManager) ||
            !_entManager.TryGetComponent<TransformComponent>(owner, out var xform) ||
            !_entManager.TryGetComponent<TransformComponent>(target, out var targetXform) ||
            xform.MapID == MapId.Nullspace ||
            xform.MapID != targetXform.MapID)
        {
            return (false, null);
        }

        var ownerPos = _transform.GetWorldPosition(xform);
        var targetPos = _transform.GetWorldPosition(targetXform);
        var away = ownerPos - targetPos;
        var currentDistance = away.Length();

        // Standing right on top of them, so just pick any direction.
        if (currentDistance < 0.01f)
            away = _random.NextVector2();

        var awayAngle = away.ToAngle();
        var maxDistance = blackboard.GetValueOrDefault<float>(DistanceKey, _entManager);

        if (maxDistance <= 0f)
            maxDistance = 8f;

        var distance = maxDistance;

        if (DesiredRangeKey != null)
        {
            var desired = blackboard.GetValueOrDefault<float>(DesiredRangeKey, _entManager);
            distance = System.Math.Clamp(desired - currentDistance, 2f, maxDistance);
        }

        // Straight away first, then swing out to each side. Which side goes first depends on the mob so a pack doesn't all go one way.
        var firstSide = (owner.Id & 1) == 0 ? 1f : -1f;
        var tries = 0;

        foreach (var offsetDegrees in AngleOffsets)
        {
            if (tries >= MaxTries)
                break;

            var angle = awayAngle + Angle.FromDegrees(offsetDegrees * firstSide);
            var spot = ownerPos + angle.ToVec() * distance;
            var coordinates = _transform.ToCoordinates(new MapCoordinates(spot, xform.MapID));

            // Off the grid means nothing to walk on out there.
            if (coordinates.GetGridUid(_entManager) == null)
                continue;

            tries++;

            var path = await _pathfinding.GetPath(
                owner,
                xform.Coordinates,
                coordinates,
                1f,
                cancelToken,
                _pathfinding.GetFlags(blackboard));

            if (path.Result != PathResult.Path)
                continue;

            return (true, new Dictionary<string, object>()
            {
                { RetreatKey, coordinates },
                { PathfindKey, path }
            });
        }

        return (false, null);
    }
}
