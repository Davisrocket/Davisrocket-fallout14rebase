// #Cythisiax Added - client side terrain tile seam blend overlay using existing tile textures
// draws in WorldSpaceGrids right after base floor tiles and built in edge sprites
// caches border quads per 16x16 chunk so steady frames only scan visible cached lists
// toggle live with cvar ft14.tile_blend_enabled false

using System.Numerics;
using Content.Shared.CCVar;
using Content.Shared.Maps;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._ft14.Tiles;

public sealed partial class TileBlendOverlaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ITileDefinitionManager _tileDefManager = default!;
    [Dependency] private IResourceCache _resources = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private TileBlendOverlay? _overlay;

    public override void Initialize()
    {
        base.Initialize();

        _overlay = new TileBlendOverlay(
            EntityManager,
            _proto,
            _tileDefManager,
            _resources,
            _map,
            _transform)
        {
            Enabled = _config.GetCVar(CCVars.TileBlendEnabled),
            BlendWidth = _config.GetCVar(CCVars.TileBlendWidth),
            BlendSoftness = _config.GetCVar(CCVars.TileBlendSoftness),
        };

        _config.OnValueChanged(CCVars.TileBlendEnabled, OnEnabledChanged);
        _config.OnValueChanged(CCVars.TileBlendWidth, OnWidthChanged);
        _config.OnValueChanged(CCVars.TileBlendSoftness, OnSoftnessChanged);

        SubscribeLocalEvent<TileChangedEvent>(OnTileChanged);
        SubscribeLocalEvent<GridRemovalEvent>(OnGridRemoved);

        _overlayManager.AddOverlay(_overlay);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _config.UnsubValueChanged(CCVars.TileBlendEnabled, OnEnabledChanged);
        _config.UnsubValueChanged(CCVars.TileBlendWidth, OnWidthChanged);
        _config.UnsubValueChanged(CCVars.TileBlendSoftness, OnSoftnessChanged);

        _overlayManager.RemoveOverlay<TileBlendOverlay>();
        _overlay?.ClearAll();
        _overlay = null;
    }

    private void OnEnabledChanged(bool value)
    {
        if (_overlay != null)
            _overlay.Enabled = value;
    }

    private void OnWidthChanged(float value)
    {
        if (_overlay != null)
            _overlay.BlendWidth = value;
    }

    private void OnSoftnessChanged(float value)
    {
        if (_overlay != null)
            _overlay.BlendSoftness = value;
    }

    private void OnTileChanged(ref TileChangedEvent args)
    {
        _overlay?.InvalidateChanges(args.Entity.Owner, args.Entity.Comp.LastTileModifiedTick, args.Changes);
    }

    private void OnGridRemoved(GridRemovalEvent args)
    {
        _overlay?.RemoveGrid(args.EntityUid);
    }
}

internal sealed class TileBlendOverlay : GridOverlay
{
    private static readonly ProtoId<ShaderPrototype> BlendShader = "FT14TileBlend";

    private const int ChunkSize = 16;
    private const int ArtTileSize = 32;

    // 8 neighbor offsets matching the shader mask bits N=1 E=2 S=4 W=8 NE=16 SE=32 SW=64 NW=128
    private static readonly (int Dx, int Dy, int Bit, bool Cardinal)[] Neighbors =
    [
        (0, 1, 1, true),
        (1, 0, 2, true),
        (0, -1, 4, true),
        (-1, 0, 8, true),
        (1, 1, 16, false),
        (1, -1, 32, false),
        (-1, -1, 64, false),
        (-1, 1, 128, false),
    ];

    // natural and outdoor terrain overlap order where higher numbers spill onto lower numbers
    // indoor floors water and space stay excluded at priority 0 so they keep crisp edges
    private static readonly Dictionary<string, int> PriorityById = new(StringComparer.Ordinal)
    {
        // asphalt and road tiles stay lowest so dirt gravel and concrete creep onto road edges
        ["FloorAsphalt"] = 10,
        ["N14FloorConcreteRoad"] = 10,
        ["N14FloorRoadInnerMiddle"] = 10,
        ["N14FloorRoadInnerMiddleWithTop"] = 10,
        ["N14FloorRoadOuterMiddlePath"] = 10,
        ["N14FloorRoadTop"] = 10,
        ["N14FloorRoadBottom"] = 10,
        ["N14FloorRoadLeft"] = 10,
        ["N14FloorRoadRight"] = 10,
        ["N14FloorRoadCorner1"] = 10,
        ["N14FloorRoadCorner2"] = 10,
        ["N14FloorRoadCorner3"] = 10,
        ["N14FloorRoadCorner4"] = 10,
        ["N14FloorRoadOuterCorner1"] = 10,
        ["N14FloorRoadOuterCorner2"] = 10,
        ["N14FloorRoadOuterCorner3"] = 10,
        ["N14FloorRoadOuterCorner4"] = 10,
        ["N14FloorRoadInnerTurn1"] = 10,
        ["N14FloorRoadInnerTurn2"] = 10,
        ["N14FloorRoadInnerTurn3"] = 10,
        ["N14FloorRoadInnerTurn4"] = 10,
        ["N14FloorRoadOuterTurnEast"] = 10,
        ["N14FloorRoadOuterTurnNorth"] = 10,
        ["N14FloorRoadOuterTurnSouth"] = 10,
        ["N14FloorRoadOuterTurnSouthTop"] = 10,
        ["N14FloorRoadOuterTurnWest"] = 10,
        ["N14FloorRoadOuterTurnWestTop"] = 10,
        ["N14FloorRoadTinyCornerHorizontal1"] = 10,
        ["N14FloorRoadTinyCornerHorizontal2"] = 10,
        ["N14FloorRoadTinyCornerHorizontal3"] = 10,
        ["N14FloorRoadTinyCornerVertical1"] = 10,
        ["N14FloorRoadTinyCornerVertical2"] = 10,
        ["N14FloorRoadTinyCornerVertical3"] = 10,
        ["N14FloorRoadTinyCornerVertical4"] = 10,

        // dark concrete
        ["N14FloorConcreteDark"] = 18,
        ["N14FloorConcreteHexacreteDark"] = 18,

        // concrete pads
        ["N14FloorConcrete"] = 20,
        ["N14FloorConcreteGreyBay"] = 20,
        ["N14FloorConcreteTileGoon"] = 20,
        ["FloorConcreteSmooth"] = 20,
        ["FloorGrayConcrete"] = 20,
        ["FloorGrayConcreteMono"] = 20,
        ["FloorGrayConcreteSmooth"] = 20,
        ["FloorOldConcrete"] = 20,
        ["FloorOldConcreteMono"] = 20,
        ["FloorOldConcreteSmooth"] = 20,
        ["FloorMS13Concrete"] = 20,
        ["FloorMS13ConcreteIndustrial"] = 20,
        ["FloorMS13ConcreteIndustrialAlt"] = 20,
        ["FloorMS13ConcreteIndustrialSplit"] = 20,

        // gravel rubble rock and ironsand
        ["FloorAsteroidIronsand"] = 30,
        ["FloorAsteroidIronsandUnvariantized"] = 30,
        ["FloorAsteroidSandUnvariantized"] = 30,
        ["FloorRubble"] = 30,
        ["FloorRubbleIndoors"] = 30,
        ["FloorBasalt"] = 30,
        ["FloorBedrock"] = 30,
        ["FloorMiningDark"] = 30,
        ["FloorCave"] = 30,
        ["ForgeFloorCaveDesert"] = 30,

        // wasteland tan dirt and desert sand
        ["FloorWasteland"] = 40,
        ["ForgeFloorWasteland"] = 41,
        ["FloorDesert"] = 42,
        ["ForgeFloorWastelandDesert"] = 42,
        ["ForgeFloorWastelandDesertVariative"] = 42,
        ["ForgeFloorGroundDesert"] = 42,

        // dark dirt mud and drought earth
        ["FloorDirt"] = 50,
        ["FloorPlanetDirt"] = 50,
        ["FloorDirtNew"] = 51,
        ["FloorDirtIndoors"] = 51,
        ["FloorCaveDrought"] = 52,

        // swamp grass and snow
        ["FloorSwampland"] = 60,
        ["FloorGrassDark"] = 62,
        ["FloorGrass"] = 62,
        ["FloorGrassJungle"] = 62,
        ["FloorSnowDug"] = 64,
        ["FloorSnow"] = 64,
    };

    private static readonly Comparison<BlendQuad> QuadSortOrder = (a, b) =>
    {
        var cmp = a.NeighborPriority.CompareTo(b.NeighborPriority);
        return cmp != 0 ? cmp : a.NeighborTypeId.CompareTo(b.NeighborTypeId);
    };

    private readonly IEntityManager _entManager;
    private readonly IPrototypeManager _proto;
    private readonly ITileDefinitionManager _tileDefManager;
    private readonly IResourceCache _resources;
    private readonly SharedMapSystem _map;
    private readonly SharedTransformSystem _transform;

    private readonly Dictionary<EntityUid, GridCache> _grids = new();
    private readonly Dictionary<ushort, Texture?> _textures = new();

    private int[] _priorities = Array.Empty<int>();
    private ContentTileDefinition?[] _tileDefs = Array.Empty<ContentTileDefinition?>();
    private int _knownTileDefCount = -1;

    private ShaderInstance? _shader;

    // reused scratch buffer while building one tile so chunk rebuilds allocate little
    private readonly List<NeighborAccum> _accum = new(8);

    public bool Enabled { get; set; } = true;
    public float BlendWidth { get; set; } = 6.0f;
    public float BlendSoftness { get; set; } = 0.35f;

    public TileBlendOverlay(
        IEntityManager entManager,
        IPrototypeManager proto,
        ITileDefinitionManager tileDefManager,
        IResourceCache resources,
        SharedMapSystem map,
        SharedTransformSystem transform)
    {
        _entManager = entManager;
        _proto = proto;
        _tileDefManager = tileDefManager;
        _resources = resources;
        _map = map;
        _transform = transform;
        ZIndex = -100;
    }

    public void ClearAll()
    {
        _grids.Clear();
        _textures.Clear();
    }

    public void RemoveGrid(EntityUid uid)
    {
        _grids.Remove(uid);
    }

    public void InvalidateChanges(EntityUid gridUid, GameTick gridTick, TileChangedEntry[] changes)
    {
        if (!_grids.TryGetValue(gridUid, out var cache))
            return;

        cache.LastGridTick = gridTick;

        for (var i = 0; i < changes.Length; i++)
        {
            var idx = changes[i].GridIndices;
            var cx = FloorDiv(idx.X, ChunkSize);
            var cy = FloorDiv(idx.Y, ChunkSize);
            var lx = FloorMod(idx.X, ChunkSize);
            var ly = FloorMod(idx.Y, ChunkSize);

            cache.Chunks.Remove(new Vector2i(cx, cy));

            var dxMin = lx == 0 ? -1 : 0;
            var dxMax = lx == ChunkSize - 1 ? 1 : 0;
            var dyMin = ly == 0 ? -1 : 0;
            var dyMax = ly == ChunkSize - 1 ? 1 : 0;

            for (var dx = dxMin; dx <= dxMax; dx++)
            {
                for (var dy = dyMin; dy <= dyMax; dy++)
                {
                    if (dx == 0 && dy == 0)
                        continue;

                    cache.Chunks.Remove(new Vector2i(cx + dx, cy + dy));
                }
            }
        }
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (!Enabled || args.MapId == MapId.Nullspace)
            return;

        var owner = Grid.Owner;
        var gridComp = Grid.Comp;

        if (!_entManager.TryGetComponent(owner, out TransformComponent? xform) || xform.MapID != args.MapId)
            return;

        EnsureTileLookup();

        if (!_grids.TryGetValue(owner, out var gridCache))
        {
            gridCache = new GridCache { LastGridTick = gridComp.LastTileModifiedTick };
            _grids[owner] = gridCache;
        }
        else if (gridCache.LastGridTick != gridComp.LastTileModifiedTick)
        {
            // catch bulk updates or streamed chunks that bypassed TileChangedEvent
            gridCache.Chunks.Clear();
            gridCache.LastGridTick = gridComp.LastTileModifiedTick;
        }

        var invMatrix = _transform.GetInvWorldMatrix(xform);
        var gridAABB = invMatrix.TransformBox(args.WorldBounds.Enlarged(1f));
        var tileSize = (float) gridComp.TileSize;
        if (tileSize <= 0f)
            return;

        var minCx = FloorDiv((int) MathF.Floor(gridAABB.Left / tileSize), ChunkSize);
        var maxCx = FloorDiv((int) MathF.Floor(gridAABB.Right / tileSize), ChunkSize);
        var minCy = FloorDiv((int) MathF.Floor(gridAABB.Bottom / tileSize), ChunkSize);
        var maxCy = FloorDiv((int) MathF.Floor(gridAABB.Top / tileSize), ChunkSize);

        _shader ??= _proto.Index(BlendShader).InstanceUnique();
        _shader.SetParameter("blendWidth", Math.Clamp(BlendWidth, 2f, 12f));
        _shader.SetParameter("blendSoftness", Math.Clamp(BlendSoftness, 0f, 1f));

        var handle = args.WorldHandle;
        var worldMatrix = _transform.GetWorldMatrix(xform);
        var drewAny = false;

        try
        {
            handle.SetTransform(worldMatrix);
            handle.UseShader(_shader);

            for (var cx = minCx; cx <= maxCx; cx++)
            {
                for (var cy = minCy; cy <= maxCy; cy++)
                {
                    var key = new Vector2i(cx, cy);
                    if (!gridCache.Chunks.TryGetValue(key, out var quads))
                    {
                        quads = BuildChunk(gridComp, cx, cy, tileSize);
                        gridCache.Chunks[key] = quads;
                    }

                    if (quads.Count == 0)
                        continue;

                    for (var i = 0; i < quads.Count; i++)
                    {
                        var q = quads[i];
                        if (!q.Quad.Intersects(gridAABB))
                            continue;

                        var tex = GetTexture(q.NeighborTypeId);
                        if (tex == null)
                            continue;

                        handle.DrawTextureRectRegion(tex, q.Quad, q.PackedData, q.SubRegion);
                        drewAny = true;
                    }
                }
            }
        }
        finally
        {
            handle.UseShader(null);
            handle.SetTransform(Matrix3x2.Identity);
        }

        if (drewAny)
            RequiresFlush = true;
    }

    private List<BlendQuad> BuildChunk(MapGridComponent gridComp, int cx, int cy, float tileSize)
    {
        var baseX = cx * ChunkSize;
        var baseY = cy * ChunkSize;
        List<BlendQuad>? result = null;

        for (var lx = 0; lx < ChunkSize; lx++)
        {
            var tx = baseX + lx;
            for (var ly = 0; ly < ChunkSize; ly++)
            {
                var ty = baseY + ly;
                if (!_map.TryGetTile(gridComp, new Vector2i(tx, ty), out var selfTile) || selfTile.IsEmpty)
                    continue;

                var selfId = selfTile.TypeId;
                if (selfId < 0 || selfId >= _priorities.Length)
                    continue;

                var selfPriority = _priorities[selfId];
                if (selfPriority == 0)
                    continue;

                var selfDef = _tileDefs[selfId];
                if (selfDef == null)
                    continue;

                _accum.Clear();

                for (var n = 0; n < Neighbors.Length; n++)
                {
                    var (dx, dy, bit, cardinal) = Neighbors[n];
                    if (!_map.TryGetTile(gridComp, new Vector2i(tx + dx, ty + dy), out var nTile) || nTile.IsEmpty)
                        continue;

                    var nId = nTile.TypeId;
                    if (nId == selfId || nId < 0 || nId >= _priorities.Length)
                        continue;

                    var nPriority = _priorities[nId];
                    if (nPriority <= selfPriority)
                        continue;

                    var nDef = _tileDefs[nId];
                    if (nDef?.Sprite == null)
                        continue;

                    // leave pairs that already have hand drawn engine edge sprites alone
                    if (nDef.EdgeSprites.Count > 0 && nDef.EdgeSpritePriority > selfDef.EdgeSpritePriority)
                        continue;

                    var found = false;
                    for (var a = 0; a < _accum.Count; a++)
                    {
                        var entry = _accum[a];
                        if (entry.TypeId != nId)
                            continue;

                        entry.Mask |= bit;
                        if (cardinal && !entry.HasCardinal)
                        {
                            entry.Variant = nTile.Variant;
                            entry.HasCardinal = true;
                        }

                        _accum[a] = entry;
                        found = true;
                        break;
                    }

                    if (!found)
                    {
                        _accum.Add(new NeighborAccum
                        {
                            TypeId = (ushort) nId,
                            Priority = nPriority,
                            Mask = bit,
                            Variant = nTile.Variant,
                            HasCardinal = cardinal,
                        });
                    }
                }

                if (_accum.Count == 0)
                    continue;

                result ??= new List<BlendQuad>(32);

                var quad = new Box2(tx * tileSize, ty * tileSize, (tx + 1) * tileSize, (ty + 1) * tileSize);
                var wrappedX = FloorMod(tx, 256) / 255f;
                var wrappedY = FloorMod(ty, 256) / 255f;

                for (var a = 0; a < _accum.Count; a++)
                {
                    var entry = _accum[a];
                    var nDef = _tileDefs[entry.TypeId]!;
                    var variant = entry.Variant < nDef.Variants ? entry.Variant : (byte) 0;
                    var sub = new UIBox2(variant * ArtTileSize, 0f, (variant + 1) * ArtTileSize, ArtTileSize);
                    var packed = Color.ToSrgb(new Color(entry.Mask / 255f, wrappedX, wrappedY, 1f));

                    result.Add(new BlendQuad
                    {
                        NeighborTypeId = entry.TypeId,
                        NeighborPriority = entry.Priority,
                        Quad = quad,
                        SubRegion = sub,
                        PackedData = packed,
                    });
                }
            }
        }

        if (result == null)
            return EmptyChunk;

        result.Sort(QuadSortOrder);
        return result;
    }

    private void EnsureTileLookup()
    {
        var count = _tileDefManager.Count;
        if (count == _knownTileDefCount && _priorities.Length > 0)
            return;

        _knownTileDefCount = count;
        _textures.Clear();

        var maxId = 0;
        foreach (var def in _tileDefManager)
        {
            if (def.TileId > maxId)
                maxId = def.TileId;
        }

        _priorities = new int[maxId + 1];
        _tileDefs = new ContentTileDefinition?[maxId + 1];

        foreach (var def in _tileDefManager)
        {
            if (def is not ContentTileDefinition contentDef)
                continue;

            _tileDefs[contentDef.TileId] = contentDef;
            if (PriorityById.TryGetValue(contentDef.ID, out var priority))
                _priorities[contentDef.TileId] = priority;
        }
    }

    private Texture? GetTexture(ushort tileTypeId)
    {
        if (_textures.TryGetValue(tileTypeId, out var cached))
            return cached;

        Texture? loaded = null;
        if (tileTypeId < _tileDefs.Length)
        {
            var sprite = _tileDefs[tileTypeId]?.Sprite;
            if (sprite != null && _resources.TryGetResource<TextureResource>(sprite.Value, out var res))
                loaded = res.Texture;
        }

        _textures[tileTypeId] = loaded;
        return loaded;
    }

    private static int FloorDiv(int a, int b)
    {
        var q = a / b;
        var r = a % b;
        if (r != 0 && ((r < 0) != (b < 0)))
            q--;
        return q;
    }

    private static int FloorMod(int a, int b)
    {
        var r = a % b;
        return r < 0 ? r + b : r;
    }

    private static readonly List<BlendQuad> EmptyChunk = new(0);

    private sealed class GridCache
    {
        public GameTick LastGridTick;
        public readonly Dictionary<Vector2i, List<BlendQuad>> Chunks = new();
    }

    private struct BlendQuad
    {
        public ushort NeighborTypeId;
        public int NeighborPriority;
        public Box2 Quad;
        public UIBox2 SubRegion;
        public Color PackedData;
    }

    private struct NeighborAccum
    {
        public ushort TypeId;
        public int Priority;
        public int Mask;
        public byte Variant;
        public bool HasCardinal;
    }
}
