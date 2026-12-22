// #Cythisiax Added - looking up under a roof shows that room's ceiling and never the sky
// a tile counts as roofed the same way the weather and sun shadows see it, so roof and weather blocker markers both work
// starts at the tile you stand on and spreads out until it meets a wall, a window or open air

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Client._ft14.ZLevels.Core;
using Content.Client.Resources;
using Content.Client.Viewport;
using Content.Client.Weather;
using Content.Shared._ft14.ZLevels.Core.Components;
using Content.Shared.Light.Components;
using Content.Shared.Tag;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Enums;
using Robust.Shared.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._ft14.DayNightCycle;

/// <summary>
/// The ceiling over the room someone is standing in.
/// </summary>
public sealed class InteriorRoof
{
    public EntityUid Grid;
    public float TileSize = 1f;
    public readonly HashSet<Vector2i> Tiles = new();

    /// <summary>True when no part of the room has a real floor above it, so the marker is the only roof there is.</summary>
    public bool SingleStorey;
}

public sealed partial class InteriorRoofSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IOverlayManager _overlay = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private WeatherSystem _weather = default!;
    [Dependency] private TagSystem _tags = default!;
    [Dependency] private CMUClientZLevelsSystem _zLevels = default!;
    [Dependency] private EntityQuery<OccluderComponent> _occluderQuery = default!;

    private static readonly ProtoId<TagPrototype> WindowTag = "Window";

    // far enough to fill the screen
    private const int Reach = 16;
    private static readonly TimeSpan Refresh = TimeSpan.FromSeconds(0.25);

    private static readonly Vector2i[] Sides = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };

    private readonly InteriorRoof _roof = new();
    private readonly Queue<Vector2i> _queue = new();
    private bool _covered;
    private MapId _lastMap = MapId.Nullspace;
    private Vector2i _lastTile;
    private TimeSpan _lastTime;

    public override void Initialize()
    {
        base.Initialize();
        _overlay.AddOverlay(new InteriorRoofOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlay.RemoveOverlay<InteriorRoofOverlay>();
    }

    /// <summary>
    /// Gets the ceiling over this spot. False out in the open and anywhere below ground, where looking up shows the street.
    /// </summary>
    public bool TryGetRoof(MapId mapId, Vector2 position, out InteriorRoof roof)
    {
        roof = _roof;
        if (mapId == MapId.Nullspace)
            return false;

        var mapUid = _map.GetMapOrInvalid(mapId);
        if (!mapUid.IsValid() || TryComp(mapUid, out CMUZLevelMapComponent? level) && level.Depth < 0)
            return false;

        if (!_map.TryFindGridAt(new MapCoordinates(position, mapId), out var gridUid, out var grid))
            return false;

        var start = _map.WorldToTile(gridUid, grid, position);
        var now = _timing.RealTime;
        if (_lastMap == mapId && _lastTile == start && _roof.Grid == gridUid && now - _lastTime < Refresh)
            return _covered;

        _lastMap = mapId;
        _lastTile = start;
        _lastTime = now;
        _covered = FillRoom(mapUid, gridUid, grid, start);
        return _covered;
    }

    /// <summary>
    /// True when this view looks up from under a roof, so rain and clouds have no business in it.
    /// </summary>
    public bool HidesWeather(IEye? viewEye)
    {
        return InteriorRoofOverlay.IsLookingUp(viewEye, out var eye) &&
               TryGetRoof(eye.BaseMapId, eye.Position.Position, out _);
    }

    private bool FillRoom(EntityUid mapUid, EntityUid gridUid, MapGridComponent grid, Vector2i start)
    {
        _roof.Grid = gridUid;
        _roof.TileSize = grid.TileSize;
        _roof.Tiles.Clear();
        _roof.SingleStorey = true;

        TryComp(gridUid, out RoofComponent? roofComp);
        var allRoof = roofComp == null && HasComp<ImplicitRoofComponent>(gridUid);

        if (!IsRoofed(start))
            return false;

        var above = MapId.Nullspace;
        if (_zLevels.TryMapOffset(mapUid, 1, out _, out var aboveMap))
            above = aboveMap.MapId;

        _queue.Clear();
        _queue.Enqueue(start);
        _roof.Tiles.Add(start);

        while (_queue.TryDequeue(out var tile))
        {
            if (_roof.SingleStorey && HasFloorAbove(gridUid, grid, tile, above))
                _roof.SingleStorey = false;

            foreach (var side in Sides)
            {
                var next = tile + side;
                if (Math.Abs(next.X - start.X) > Reach || Math.Abs(next.Y - start.Y) > Reach)
                    continue;

                if (_roof.Tiles.Contains(next) || !IsRoofed(next) || IsWall(gridUid, grid, next))
                    continue;

                _roof.Tiles.Add(next);
                _queue.Enqueue(next);
            }
        }

        return true;

        bool IsRoofed(Vector2i index)
        {
            if (!_map.TryGetTileRef(gridUid, grid, index, out var tileRef) || tileRef.Tile.IsEmpty)
                return false;

            return allRoof || !_weather.CanWeatherAffect((gridUid, grid, roofComp), tileRef);
        }
    }

    private bool HasFloorAbove(EntityUid gridUid, MapGridComponent grid, Vector2i tile, MapId above)
    {
        if (above == MapId.Nullspace)
            return false;

        var spot = new MapCoordinates(_map.GridTileToWorldPos(gridUid, grid, tile), above);
        // a catwalk counts too, you can see it and whoever stands on it
        return _map.TryFindGridAt(spot, out var upperUid, out var upper) &&
               !_map.GetTileRef(upperUid, upper, spot).Tile.IsEmpty;
    }

    private bool IsWall(EntityUid gridUid, MapGridComponent grid, Vector2i tile)
    {
        var anchored = _map.GetAnchoredEntities(gridUid, grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (_occluderQuery.TryGetComponent(uid.Value, out var occluder) && occluder.Enabled ||
                _tags.HasTag(uid.Value, WindowTag))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// Draws the ceiling over everything else when the room has nothing but its marker for a roof.
/// </summary>
public sealed partial class InteriorRoofOverlay : Overlay
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IResourceCache _cache = default!;

    private static readonly ProtoId<ShaderPrototype> UnshadedShader = "unshaded";
    private const string PlankPath = "/Textures/_ft14/Tiles/ms13/Wood/wood_common.png";
    private const int PlankPixels = 32;

    // this layer gets no lamp light, the wood is dark enough by itself to look like it is up in the shade
    private static readonly Color PlankColor = new(0.95f, 0.92f, 0.90f);
    private static readonly Color BeamColor = new(0.075f, 0.050f, 0.038f);
    private const float BeamWidth = 0.22f;

    private readonly InteriorRoofSystem _roofs;
    private readonly SharedTransformSystem _transform;
    private readonly ShaderInstance _unshaded;
    private readonly Texture _planks;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public InteriorRoofOverlay()
    {
        IoCManager.InjectDependencies(this);
        _roofs = _entManager.System<InteriorRoofSystem>();
        _transform = _entManager.System<SharedTransformSystem>();
        _unshaded = _proto.Index(UnshadedShader).Instance();
        _planks = _cache.GetTexture(PlankPath);
        // over the world but under the blind, hurt and flash effects, or looking up would cure blindness
        ZIndex = -10;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return IsLookingUp(args.Viewport.Eye, out var eye) &&
               _roofs.TryGetRoof(eye.BaseMapId, eye.Position.Position, out var roof) &&
               roof.SingleStorey;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (IsLookingUp(args.Viewport.Eye, out var eye) &&
            _roofs.TryGetRoof(eye.BaseMapId, eye.Position.Position, out var roof))
        {
            DrawRoof(args.WorldHandle, args.WorldBounds, roof);
        }
    }

    /// <summary>
    /// True on the last pass of a real look up, so faint mode and peeking up stairs do not count.
    /// </summary>
    public static bool IsLookingUp(IEye? viewEye, [NotNullWhen(true)] out ScalingViewport.ZEye? eye)
    {
        eye = viewEye as ScalingViewport.ZEye;
        return eye is { IsFinalPass: true } && (eye.Depth > 0 || eye.Depth == 0 && eye.BlurCurrentLevel);
    }

    /// <summary>
    /// Blacks out the view and draws the ceiling of the room on top.
    /// </summary>
    public void DrawRoof(DrawingHandleWorld handle, Box2Rotated worldBounds, InteriorRoof roof)
    {
        if (_entManager.Deleted(roof.Grid))
            return;

        handle.UseShader(_unshaded);
        handle.DrawRect(worldBounds, Color.Black);
        handle.SetTransform(_transform.GetWorldMatrix(roof.Grid));

        var size = roof.TileSize;
        var variants = Math.Max(1, _planks.Width / PlankPixels);
        foreach (var tile in roof.Tiles)
        {
            var corner = new Vector2(tile.X, tile.Y) * size;
            // same plank on the same tile every time so nothing flickers
            var pick = Math.Abs(tile.X * 7 + tile.Y * 13) % variants;
            handle.DrawTextureRectRegion(_planks,
                Box2.FromDimensions(corner, new Vector2(size, size)),
                PlankColor,
                UIBox2.FromDimensions(new Vector2(pick * PlankPixels, 0), new Vector2(PlankPixels, PlankPixels)));

            // a beam every other tile so it reads as a ceiling and not a floor
            if (tile.X % 2 == 0)
                handle.DrawRect(Box2.FromDimensions(corner, new Vector2(BeamWidth * size, size)), BeamColor);
        }

        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(null);
    }
}
