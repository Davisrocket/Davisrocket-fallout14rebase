// #Cythisiax Added - Reads map files on a side thread so big maps hold up the server for less time.
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Numerics;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Sequence;
using Robust.Shared.Serialization.Markdown.Value;

namespace Content.Server._ft14.Maps;

/// <summary>
/// Something that only has a prototype, a spot and a facing, ready to be placed later.
/// </summary>
public readonly record struct PlainThing(string Proto, Vector2 Pos, Angle Rot);

/// <summary>
/// One map file after a side thread read it. Skeleton is what still loads the normal way.
/// Plain is what can just be placed, RoofTiles are spots that get a roof bit instead of a roof marker.
/// PlainOnMap says the plain things and roofs sit on the map itself, otherwise on the file's only grid.
/// </summary>
public sealed class PreparedMapFile
{
    public MappingDataNode Skeleton = default!;
    public List<PlainThing> Plain = new();
    public List<Vector2> RoofTiles = new();
    public bool PlainOnMap;
    public int Linked; // plain things held back because something links to them
}

/// <summary>
/// The side thread part of map loading. Only works on the file's own data, never on the game.
/// </summary>
public static class MapFilePrep
{
    /// <summary>
    /// A roof marker is a roof plus a weather blocker. A roof bit on the grid already stops weather, so it does the same job.
    /// </summary>
    public const string RoofMarker = "MarkerWeatherblocker";

    /// <summary>
    /// Runs on a side thread. Reads one map file, and splits off the plain things if splitPlain is set,
    /// and pulls out roof markers as roof tiles if pullRoofs is set. Touches nothing in the game, only the file's own data.
    /// </summary>
    public static PreparedMapFile? Prepare(TextReader reader, bool splitPlain, bool pullRoofs)
    {
        var docs = DataNodeParser.ParseYamlStream(reader).ToArray();
        if (docs.Length != 1 || docs[0].Root is not MappingDataNode root)
            return null;

        var prepared = new PreparedMapFile { Skeleton = root };

        var maps = ReadIds(root, "maps");
        var grids = ReadIds(root, "grids");

        // Work out which parent the plain things are allowed to have. The file's only grid if it has one,
        // otherwise the map itself. Anything parented somewhere else, like inside a locker, stays in the skeleton.
        int? onMap = maps.Count == 1 ? maps[0] : null;
        int? allowed = grids.Count == 1 ? grids[0] : grids.Count == 0 ? onMap : null;
        prepared.PlainOnMap = allowed != null && allowed == onMap;

        if (!root.TryGet<SequenceDataNode>("entities", out var groups))
            return prepared;

        // First pass, sort every entity into plain or kept, remembering the plain ones with their file uid.
        var candidates = new List<(MappingDataNode Group, MappingDataNode Ent, int Uid, PlainThing Thing)>();
        var keptByGroup = new List<(DataNode Node, SequenceDataNode? Kept)>();
        foreach (var groupNode in groups.Sequence)
        {
            if (groupNode is not MappingDataNode group
                || !group.TryGet<ValueDataNode>("proto", out var protoNode)
                || string.IsNullOrEmpty(protoNode.Value)
                || !group.TryGet<SequenceDataNode>("entities", out var ents))
            {
                keptByGroup.Add((groupNode, null));
                continue;
            }

            var kept = new SequenceDataNode();
            foreach (var entNode in ents.Sequence)
            {
                if (entNode is MappingDataNode ent
                    && allowed != null
                    && ent.TryGet<ValueDataNode>("uid", out var uidNode)
                    && int.TryParse(uidNode.Value, out var uid)
                    && TryReadPlain(ent, protoNode.Value, allowed.Value, out var thing))
                {
                    candidates.Add((group, ent, uid, thing.Value));
                    continue;
                }

                kept.Add(entNode);
            }

            keptByGroup.Add((group, kept));
        }

        // Second pass, if anything that loads the normal way points at a plain thing by its uid, that plain thing
        // has to load the normal way too, or the link would break. Any whole number counts, a false match only
        // means one more thing loads the normal way, which is harmless.
        var pointedAt = new HashSet<int>();
        foreach (var (node, kept) in keptByGroup)
            CollectNumbers(kept ?? node, pointedAt);

        // Looked up by the node itself, not its contents, comparing whole groups of thousands of things is far too slow.
        var keptAgain = new Dictionary<MappingDataNode, SequenceDataNode>(ReferenceEqualityComparer.Instance);
        foreach (var (group, ent, uid, thing) in candidates)
        {
            if (!pointedAt.Contains(uid))
            {
                // Roof markers become a bit in the grid's roof data instead of a whole entity.
                if (pullRoofs && thing.Proto == RoofMarker)
                {
                    prepared.RoofTiles.Add(thing.Pos);
                    continue;
                }

                if (splitPlain)
                {
                    prepared.Plain.Add(thing);
                    continue;
                }
            }
            else
            {
                prepared.Linked++;
            }

            if (!keptAgain.TryGetValue(group, out var list))
                keptAgain[group] = list = new SequenceDataNode();
            list.Add(ent);
        }

        var keptGroups = new SequenceDataNode();
        foreach (var (node, kept) in keptByGroup)
        {
            if (kept == null)
            {
                keptGroups.Add(node);
                continue;
            }

            var group = (MappingDataNode) node;
            if (keptAgain.TryGetValue(group, out var extra))
            {
                foreach (var e in extra.Sequence)
                    kept.Add(e);
            }

            if (kept.Sequence.Count == 0)
                continue;

            group.Remove("entities");
            group.Add("entities", kept);
            keptGroups.Add(group);
        }

        root.Remove("entities");
        root.Add("entities", keptGroups);
        return prepared;
    }

    private static readonly HashSet<string> GridDataComponents = new()
    {
        "MapGrid", "DecalGrid", "GridAtmosphere", "GridPathfinding", "Roof", "MapSaveTileMap",
    };

    /// <summary>
    /// Gathers every whole number found anywhere under a node, these are the uids it might point at.
    /// </summary>
    private static void CollectNumbers(DataNode node, HashSet<int> into)
    {
        switch (node)
        {
            case ValueDataNode value:
                if (int.TryParse(value.Value, out var n))
                    into.Add(n);
                break;
            case SequenceDataNode seq:
                foreach (var child in seq.Sequence)
                    CollectNumbers(child, into);
                break;
            case MappingDataNode map:
                // The grid's own tile, decal and air data is full of counting numbers that aren't links, skip it.
                if (map.TryGet<ValueDataNode>("type", out var type) && GridDataComponents.Contains(type.Value))
                    break;

                // Keys count too, storage lists what's inside it by uid as the key.
                foreach (var (key, child) in map)
                {
                    if (int.TryParse(key, out var k))
                        into.Add(k);
                    CollectNumbers(child, into);
                }
                break;
        }
    }

    private static List<int> ReadIds(MappingDataNode root, string key)
    {
        var list = new List<int>();
        if (!root.TryGet<SequenceDataNode>(key, out var seq))
            return list;

        foreach (var node in seq.Sequence)
        {
            if (node is ValueDataNode value && int.TryParse(value.Value, out var id))
                list.Add(id);
        }

        return list;
    }

    /// <summary>
    /// A thing counts as plain when all it has is a Transform with a spot, a facing and a parent we can find later.
    /// Anything with more on it, like a locker's contents or a custom name, loads the normal way instead.
    /// </summary>
    private static bool TryReadPlain(
        MappingDataNode ent,
        string proto,
        int allowedParent,
        [NotNullWhen(true)] out PlainThing? thing)
    {
        thing = null;

        foreach (var (key, _) in ent)
        {
            if (key is not ("uid" or "components" or "mapInit" or "paused"))
                return false;
        }

        if (!ent.TryGet<SequenceDataNode>("components", out var comps)
            || comps.Sequence.Count != 1
            || comps.Sequence[0] is not MappingDataNode xform
            || !xform.TryGet<ValueDataNode>("type", out var type)
            || type.Value != "Transform")
        {
            return false;
        }

        Vector2 pos = default;
        Angle rot = default;
        int? parent = null;
        foreach (var (key, node) in xform)
        {
            if (node is not ValueDataNode value)
                return false;

            switch (key)
            {
                case "type":
                    break;
                case "pos":
                    if (!TryParseVector(value.Value, out pos))
                        return false;
                    break;
                case "rot":
                    if (!TryParseAngle(value.Value, out rot))
                        return false;
                    break;
                case "parent":
                    if (!int.TryParse(value.Value, out var p))
                        return false;
                    parent = p;
                    break;
                default:
                    return false;
            }
        }

        if (parent != allowedParent)
            return false;

        thing = new PlainThing(proto, pos, rot);
        return true;
    }

    private static bool TryParseVector(string text, out Vector2 vec)
    {
        vec = default;
        var comma = text.IndexOf(',');
        if (comma < 0)
            return false;

        if (!float.TryParse(text.AsSpan(0, comma), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x)
            || !float.TryParse(text.AsSpan(comma + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var y))
        {
            return false;
        }

        vec = new Vector2(x, y);
        return true;
    }

    private static bool TryParseAngle(string text, out Angle angle)
    {
        angle = default;
        var span = text.AsSpan().Trim();
        if (span.EndsWith("rad"))
            span = span[..^3].Trim();

        if (!double.TryParse(span, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var rad))
            return false;

        angle = new Angle(rad);
        return true;
    }
}
