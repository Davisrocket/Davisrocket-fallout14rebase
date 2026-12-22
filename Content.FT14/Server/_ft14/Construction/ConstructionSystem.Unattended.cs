// #Cythisiax Added - ported from fork Content.Server/Construction/ConstructionSystem.Unattended.cs
// Lets Fallout14 factory constructors build a structure recipe with no player attached.
using System.IO;
using System.Threading.Tasks;
using Content.Shared.Construction.Prototypes;
using Content.Shared.Database;
using Robust.Shared.Map;

namespace Content.Server.Construction;

public sealed partial class ConstructionSystem
{
    /// <summary>
    /// Builds a structure recipe from the materials <paramref name="user"/> holds, placing it at
    /// <paramref name="coordinates"/>. Used by machines, so no ghost, popup or network ack is involved.
    /// </summary>
    public async Task<bool> TryStartStructureConstruction(EntityUid user, string prototype, EntityCoordinates coordinates, Angle angle)
    {
        if (!ProtoMan.TryIndex(prototype, out ConstructionPrototype? constructionPrototype))
        {
            Log.Error($"Tried to start unattended construction of invalid recipe '{prototype}'!");
            return false;
        }

        if (!ProtoMan.TryIndex(constructionPrototype.Graph, out ConstructionGraphPrototype? constructionGraph))
        {
            Log.Error($"Invalid construction graph '{constructionPrototype.Graph}' in recipe '{prototype}'!");
            return false;
        }

        if (_whitelistSystem.IsWhitelistFail(constructionPrototype.EntityWhitelist, user))
            return false;

        var startNode = constructionGraph.Nodes[constructionPrototype.StartNode];
        var targetNode = constructionGraph.Nodes[constructionPrototype.TargetNode];
        var pathFind = constructionGraph.Path(startNode.Name, targetNode.Name);

        foreach (var condition in constructionPrototype.Conditions)
        {
            if (!condition.Condition(user, coordinates, angle.GetCardinalDir()))
                return false;
        }

        if (pathFind == null)
            throw new InvalidDataException($"Can't find path from starting node to target node in construction! Recipe: {prototype}");

        var edge = startNode.GetEdge(pathFind[0].Name)
            ?? throw new InvalidDataException($"Can't find edge from starting node to the next node in pathfinding! Recipe: {prototype}");

        foreach (var step in edge.Steps)
        {
            if (step is Content.Shared.Construction.Steps.ToolConstructionGraphStep)
                throw new InvalidDataException("Invalid first step for construction recipe!");
        }

        var rotation = constructionPrototype.CanRotate ? angle : Angle.Zero;
        if (await Construct(user, $"structure_construction_{user}", constructionGraph, edge, targetNode, coordinates, rotation)
            is not { Valid: true } structure)
            return false;

        RaiseLocalEvent(structure, new Content.Shared._ft14.Construction.ConstructionCompletedEvent(structure, user));
        _adminLogger.Add(LogType.Construction, LogImpact.Low,
            $"{ToPrettyString(user):actor} unattended-built {prototype} into {ToPrettyString(structure)} at {Transform(structure).Coordinates}");
        return true;
    }
}
