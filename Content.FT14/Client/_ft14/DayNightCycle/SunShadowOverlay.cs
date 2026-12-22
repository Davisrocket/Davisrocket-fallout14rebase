// #Cythisiax Added - ported from fork Content.Client/_Misfits/DayNightCycle/SunShadowOverlay.cs
// sun shadows on the floor
// first we paint a see through "who is standing where" picture of the screen (walls, roofed tiles)
// then we draw the real sprites of mobs and big objects into a second picture with the SunSilhouette shader
// each pixel of that one remembers how high above the feet it is, so the sun shader can lean the sprite over onto the floor
// then one full screen quad with the SunShadow shader marches through both pictures toward the sun and darkens the floor
// mask channels are R tall caster (walls and windows), G no sun here (roofed, indoor or no floor at all), B fence seen end on, A drawn
// both pictures are a bit bigger than the screen so things just out of view still throw their shadow in
// only ever 0 or 1 in each channel because the engine turns draw colours from srgb to linear and that would wreck in between values

using System.Numerics;
using Content.Client.Clickable;
using Content.Client.Graphics;
using Content.Client.Weather;
using Content.Shared._ft14.DayNightCycle;
using Content.Shared.Examine;
using Content.Shared.Item;
using Content.Shared.Light.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Projectiles;
using Content.Shared.Stealth.Components;
using Content.Shared.Tag;
using Content.Shared.Wall;
using Robust.Client.ComponentTrees; // #Cythisiax Added - query OccluderSystem and SpriteTreeSystem like Wizden overlays
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Utility;
using Robust.Shared.Enums;
using Robust.Shared.Graphics;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client._ft14.DayNightCycle;

public sealed partial class SunShadowOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> UnshadedShader = "unshaded"; // #Cythisiax Edited - RA0033: no literal prototype ids
    [Dependency] private IClickMapManager _clickMaps = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly ProtoId<ShaderPrototype> ShadowShader = "SunShadow";
    private static readonly ProtoId<TagPrototype> WindowTag = "Window";

    // roofs are only rechecked a few times a second, the screen mask itself is redrawn every frame
    private const float RoofInterval = 0.25f;
    private const float RoofMargin = 9f; // #Cythisiax Edited - was 3, has to cover the extra border too

    // #Cythisiax Added - extra border round the screen in tiles, the big one is for the long shadows at low sun
    private const float SmallPad = 4f;
    private const float BigPad = 8f;

    // tallest sprite the shader climbs, same number as SIL_MAX_H in sun_shadow.swsl
    private const float TallestSprite = 3f;

    private static readonly ProtoId<ShaderPrototype> SilhouetteShader = "SunSilhouette";

    // most sprites we will draw shadows for in one frame, closest to the eye win
    private const int MaxCasters = 160; // #Cythisiax Edited - tires, chairs, barrels and flags count now too

    // things drawn at floor level only count when they are taller than this or have a solid body, that is rugs and paper out
    private const float TallHeight = 1.2f;

    // flatter than this on screen is not worth a shadow
    private const float LowHeight = 0.4f;

    // how far away a mob can be and still throw a shadow, only if you could actually see it
    private const float MobSightRange = 30f;

    // anything bigger than this is probably a map sized thing
    private const float MaxSize = 8f;

    // a fence running up the screen is this thin and at least this long
    private const float FenceThin = 0.35f;
    private const float FenceLong = 0.7f;
    private const float FenceDrawWidth = 0.25f;

    // a car is at least this long and this deep, those throw a block and not a thin line
    private const float CarLong = 1.5f;
    private const float CarDeep = 0.5f;

    private readonly SunStateSystem _sun;
    private readonly SharedTransformSystem _transform;
    private readonly SharedMapSystem _map;
    private readonly OccluderSystem _occluderSystem;
    private readonly SpriteTreeSystem _spriteTree;
    private readonly SpriteSystem _sprites;
    private readonly WeatherSystem _weather;
    private readonly TagSystem _tags;

    private readonly EntityQuery<OccluderComponent> _occluderQuery;
    private readonly EntityQuery<ItemComponent> _itemQuery;
    private readonly EntityQuery<WallMountComponent> _wallMountQuery;
    private readonly EntityQuery<ProjectileComponent> _projectileQuery;
    private readonly EntityQuery<PhysicsComponent> _physicsQuery;
    private readonly EntityQuery<FixturesComponent> _fixturesQuery;
    private readonly EntityQuery<MobStateComponent> _mobStateQuery;
    private readonly EntityQuery<StealthComponent> _stealthQuery;
    private readonly ExamineSystemShared _examine;

    private ShaderInstance? _shader;

    // the mask has to be drawn without lighting or lamp light leaks into the on off values
    private readonly ShaderInstance _unshaded;
    // #Cythisiax Edited - each viewport keeps its own pictures so two views never fight over one
    private readonly OverlayResourceCache<CachedResources> _resources = new();

    private ShaderPrototype? _silProto;

    // one shader copy per caster this frame, because each one has its own feet line
    private readonly List<ShaderInstance> _silPool = new();

    // reused every frame so we do not allocate
    // #Cythisiax Edited - use OccluderSystem and SpriteTreeSystem lists instead of EntityLookup flags
    private readonly List<Entity<OccluderComponent, TransformComponent>> _occluderList = new();
    private readonly List<Entity<SpriteComponent, TransformComponent>> _spriteList = new();
    private readonly List<Caster> _candidates = new();
    private readonly List<Caster> _casters = new();
    // windows and end on fences go in the mask with the walls
    private readonly List<Box2> _windows = new();
    private readonly List<Box2> _fences = new();
    private float _tallestCaster;
    // the painted part of each picture, measured once per picture and kept
    private readonly Dictionary<(RSI Rsi, RSI.StateId State, RsiDirection Dir), Box2> _paintedBoxes = new();
    private static readonly Comparison<Caster> CasterOrder = (a, b) => a.DistSq.CompareTo(b.DistSq);

    /// <summary>
    /// Diagnostic counts from the most recent rendered frame.
    /// </summary>
    public int LastOccluderCount { get; private set; }
    public int LastCasterCount { get; private set; }
    public int LastRoofRectCount { get; private set; }

    private struct Caster
    {
        public EntityUid Uid;
        public SpriteComponent Sprite;
        public Vector2 Pos;
        public Angle Rot;
        public float FeetOffset;
        public float Height;
        public float DistSq;
        public bool Moves;
    }
    private List<Entity<MapGridComponent>> _grids = new();

    private sealed partial class RoofGrid
    {
        public EntityUid Grid;
        public float TileSize;
        public readonly List<Box2> Rects = new();
        public readonly List<Box2> Sunny = new();
        public readonly HashSet<Vector2i> Tiles = new();
    }

    // #Cythisiax Edited - one roof list per map, two floors on screen used to rebuild it every frame
    private sealed partial class RoofCache
    {
        public readonly List<RoofGrid> Grids = new();
        public int Count;
        public Box2 Box;
        public TimeSpan Time;
    }

    private const int MaxRoofCaches = 8;
    private readonly Dictionary<MapId, RoofCache> _roofCaches = new();
    private RoofCache _roof = new();

    // the mask draw callback can not capture the "in" args so the bits it needs live in fields
    private readonly Action _drawMaskAction;
    private DrawingHandleWorld? _maskHandle;
    private Matrix3x2 _maskInv;
    private MapId _maskMap;
    private Box2 _maskAabb;

    // same idea for the sprite picture
    private readonly Action _drawSilAction;
    private DrawingHandleScreen? _silHandle;
    private Angle _silEyeRot;
    private float _silPixelsPerTile;
    private float _silHeight;

    // R G B A, kept in 0..1
    private static readonly Color RoofColor = new(0f, 1f, 0f, 1f);
    private static readonly Color SunnyColor = new(0f, 0f, 0f, 1f);
    private static readonly Color WallColor = new(1f, 1f, 0f, 1f);
    private static readonly Color FenceColor = new(0f, 0f, 1f, 1f);

    // world space drawing goes through the overlay space below entities, drawn after the floor and decals
    // the ZIndex only has to beat the other below entity overlays, so every sprite still draws on top
    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowEntities;

    public SunShadowOverlay(SunStateSystem sun)
    {
        IoCManager.InjectDependencies(this);
        _sun = sun;
        _transform = _entManager.System<SharedTransformSystem>();
        _map = _entManager.System<SharedMapSystem>();
        _occluderSystem = _entManager.System<OccluderSystem>();
        _spriteTree = _entManager.System<SpriteTreeSystem>();
        _sprites = _entManager.System<SpriteSystem>();
        _weather = _entManager.System<WeatherSystem>();
        _tags = _entManager.System<TagSystem>();

        _occluderQuery = _entManager.GetEntityQuery<OccluderComponent>();
        _itemQuery = _entManager.GetEntityQuery<ItemComponent>();
        _wallMountQuery = _entManager.GetEntityQuery<WallMountComponent>();
        _projectileQuery = _entManager.GetEntityQuery<ProjectileComponent>();
        _stealthQuery = _entManager.GetEntityQuery<StealthComponent>();
        _physicsQuery = _entManager.GetEntityQuery<PhysicsComponent>();
        _fixturesQuery = _entManager.GetEntityQuery<FixturesComponent>();
        _mobStateQuery = _entManager.GetEntityQuery<MobStateComponent>();
        _examine = _entManager.System<ExamineSystemShared>();

        _drawMaskAction = DrawMask;
        _drawSilAction = DrawSilhouettes;
        _unshaded = _proto.Index(UnshadedShader).Instance();

        // after the other below entity overlays (the ship arrival one sits at 0)
        ZIndex = 10;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        // #Cythisiax Edited - ensure sun state is populated for this viewport map and respects the toggle CVar
        _sun.EnsureMapState(args.MapId);
        var state = _sun.State;
        if (!_sun.Enabled || !state.Active || state.Strength < 0.01f || state.Map != args.MapId)
            return false;

        var mapUid = _map.GetMapOrInvalid(args.MapId);
        return _entManager.HasComponent<DayNightCycleComponent>(mapUid);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var state = _sun.State;
        if (!state.Active || state.Strength < 0.01f)
            return;

        if (args.Viewport.Eye is not { } eye)
            return;

        // the shader prototype can be missing for a moment, just skip until it shows up
        if (_shader == null)
        {
            if (!_proto.TryIndex(ShadowShader, out var shaderProto))
                return;

            _shader = shaderProto.InstanceUnique();
        }

        var viewport = args.Viewport;
        var size = viewport.RenderTarget.Size; // #Cythisiax Edited - match RenderTarget size like GridStencilSystem
        var invMatrix = viewport.GetWorldToLocalMatrix();
        var pixelsPerTile = EyeManager.PixelsPerMeter * viewport.RenderScale.X / eye.Zoom.X;

        // #Cythisiax Fixed - walls just off screen threw no shadow, so long shadows popped in while walking
        var padTiles = state.LenPerHeight * TallestSprite > SmallPad ? BigPad : SmallPad;
        var pad = (int) MathF.Ceiling(padTiles * pixelsPerTile);
        var bufferSize = size + new Vector2i(pad * 2, pad * 2);

        var res = _resources.GetForViewport(viewport, static _ => new CachedResources());

        if (res.Mask?.Texture.Size != bufferSize)
        {
            res.Mask?.Dispose();
            // not srgb because this is data and not a colour, and no smoothing so edges never blend
            res.Mask = _clyde.CreateRenderTarget(bufferSize, new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8), new TextureSampleParameters { Filter = false }, name: "sun-shadow-mask");
        }

        // the sprite picture, always cleared so old frames never linger
        if (res.Silhouette?.Texture.Size != bufferSize)
        {
            res.Silhouette?.Dispose();
            res.Silhouette = _clyde.CreateRenderTarget(bufferSize, new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8), new TextureSampleParameters { Filter = false }, name: "sun-shadow-silhouette");
        }

        RefreshRoofs(args.MapId, args.WorldAABB);

        var eyePos = eye.Position.Position;
        var eyePixel = Vector2.Transform(eyePos, invMatrix);
        var eyePixelFlipped = new Vector2(eyePixel.X, size.Y - eyePixel.Y);

        // #Cythisiax Fixed - which way world east and north point on screen, a turned camera used to bend the shadows the wrong way
        var axisX = new Vector2(invMatrix.M11, -invMatrix.M12) / pixelsPerTile;
        var axisY = new Vector2(invMatrix.M21, -invMatrix.M22) / pixelsPerTile;

        // same as the screen but shoved over by the border
        var bufferMatrix = invMatrix;
        bufferMatrix.M31 += pad;
        bufferMatrix.M32 += pad;

        _maskAabb = args.WorldAABB.Enlarged(padTiles + 1f);
        // has to run before the mask, it also finds the windows and fences that go in there
        CollectCasters(args.MapId, _maskAabb, eyePos, eye.Rotation);

        _maskHandle = args.WorldHandle;
        _maskInv = bufferMatrix;
        _maskMap = args.MapId;
        // starts out as no sun anywhere, then the open floor gets cut out of it
        args.WorldHandle.RenderInRenderTarget(res.Mask, _drawMaskAction, RoofColor);
        _maskHandle = null;

        _silHandle = args.RenderHandle.DrawingHandleScreen;
        _silEyeRot = eye.Rotation;
        _silPixelsPerTile = pixelsPerTile;
        _silHeight = bufferSize.Y;
        args.WorldHandle.RenderInRenderTarget(res.Silhouette, _drawSilAction, Color.Transparent);
        _silHandle = null;

        _shader.SetParameter("MASK_TEXTURE", res.Mask.Texture);
        _shader.SetParameter("SIL_TEXTURE", res.Silhouette.Texture);
        _shader.SetParameter("eyePos", eyePos);
        _shader.SetParameter("eyePixel", eyePixelFlipped);
        _shader.SetParameter("axisX", axisX);
        _shader.SetParameter("axisY", axisY);
        _shader.SetParameter("bufPad", new Vector2(pad, pad));
        _shader.SetParameter("bufPixelSize", new Vector2(1f / bufferSize.X, 1f / bufferSize.Y));
        _shader.SetParameter("pixelsPerTile", pixelsPerTile);
        _shader.SetParameter("sunDir", axisX * state.SunDir.X + axisY * state.SunDir.Y);
        _shader.SetParameter("lenPerHeight", state.LenPerHeight);
        _shader.SetParameter("maxReach", state.MaxReach);
        _shader.SetParameter("shadowStrength", state.Strength);
        _shader.SetParameter("shadowTint", state.ShadowTint);
        _shader.SetParameter("sunTint", state.SunTint);
        _shader.SetParameter("softness", state.Softness);
        _shader.SetParameter("silEnabled", _casters.Count > 0 ? 1f : 0f);
        _shader.SetParameter("silMaxHeight", _tallestCaster);
        _shader.SetParameter("debugView", (float) _sun.DebugView);

        var handle = args.WorldHandle;
        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(_shader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
    }

    /// <summary>
    /// Works out which tiles are roofed or blocked from the sky. Slow, so it is cached for a short while
    /// and only redone when the view leaves the cached area.
    /// </summary>
    private void RefreshRoofs(MapId mapId, Box2 worldAabb)
    {
        var now = _timing.RealTime;
        if (_roofCaches.TryGetValue(mapId, out var cached))
        {
            _roof = cached;
            if ((now - _roof.Time).TotalSeconds < RoofInterval && _roof.Box.Contains(worldAabb))
                return;
        }
        else
        {
            // old maps never come back, so just start over once a few have piled up
            if (_roofCaches.Count >= MaxRoofCaches)
                _roofCaches.Clear();

            _roof = new RoofCache();
            _roofCaches[mapId] = _roof;
        }

        _roof.Time = now;
        _roof.Box = worldAabb.Enlarged(RoofMargin);
        _roof.Count = 0;

        _grids.Clear();
        _map.FindGridsIntersecting(mapId, _roof.Box, ref _grids);

        foreach (var grid in _grids)
        {
            if (_roof.Count == _roof.Grids.Count)
                _roof.Grids.Add(new RoofGrid());

            var roofGrid = _roof.Grids[_roof.Count];
            roofGrid.Grid = grid.Owner;
            roofGrid.TileSize = grid.Comp.TileSize;
            roofGrid.Rects.Clear();
            roofGrid.Sunny.Clear();
            roofGrid.Tiles.Clear();
            _roof.Count++;

            _entManager.TryGetComponent(grid.Owner, out RoofComponent? roofComp);
            // #Cythisiax Added - treat grids with ImplicitRoofComponent and no RoofComponent as fully roofed
            var implicitRoof = roofComp == null && _entManager.HasComponent<ImplicitRoofComponent>(grid.Owner);

            foreach (var tile in _map.GetTilesIntersecting(grid.Owner, grid.Comp, _roof.Box))
            {
                // empty spots stay out of both lists, so an upper floor never shades the ground you see through it
                if (tile.Tile.IsEmpty)
                    continue;

                var rect = new Box2(tile.GridIndices * grid.Comp.TileSize,
                    (tile.GridIndices + Vector2i.One) * grid.Comp.TileSize);

                // same test the weather stencil uses
                if (!implicitRoof && _weather.CanWeatherAffect((grid.Owner, grid.Comp, roofComp), tile))
                {
                    AddSunny(roofGrid.Sunny, rect);
                    continue;
                }

                roofGrid.Tiles.Add(tile.GridIndices);
                roofGrid.Rects.Add(rect);
            }
        }

        var roofRectTotal = 0;
        for (var i = 0; i < _roof.Count; i++)
            roofRectTotal += _roof.Grids[i].Rects.Count;
        LastRoofRectCount = roofRectTotal;
    }

    // glues tiles that follow each other into one long box so there is a lot less to draw
    private static void AddSunny(List<Box2> list, Box2 rect)
    {
        if (list.Count > 0)
        {
            var last = list[^1];
            if (last.Left == rect.Left && last.Right == rect.Right && last.Top == rect.Bottom)
            {
                list[^1] = new Box2(last.Left, last.Bottom, last.Right, rect.Top);
                return;
            }

            if (last.Bottom == rect.Bottom && last.Top == rect.Top && last.Right == rect.Left)
            {
                list[^1] = new Box2(last.Left, last.Bottom, rect.Right, last.Top);
                return;
            }
        }

        list.Add(rect);
    }

    private void DrawMask()
    {
        var handle = _maskHandle;
        if (handle == null)
            return;

        handle.UseShader(_unshaded);

        // open floor first, then the roofs so a roofed grid parked on open ground still wins
        DrawTileRects(handle, sunny: true);
        DrawTileRects(handle, sunny: false);

        // everything else is drawn in plain world space
        handle.SetTransform(_maskInv);

        // #Cythisiax Edited - query OccluderTree directly like AmbientOcclusionOverlay so every light-blocking wall casts shadows
        _occluderList.Clear();
        _occluderSystem.QueryAabb(_occluderList, _maskMap, _maskAabb);

        // walls last so the taller one wins, and they never get sun on the tile they sit on
        foreach (var fence in _fences)
        {
            handle.DrawRect(fence, FenceColor);
        }

        // #Cythisiax Added - windows count as wall so a building shadow has no holes in it
        foreach (var window in _windows)
        {
            handle.DrawRect(window, WallColor);
        }

        var drawnWalls = 0;
        foreach (var (_, occ, xform) in _occluderList)
        {
            if (!occ.Enabled)
                continue;

            var bounds = occ.LocalBounds.IsEmpty() ? Box2.UnitCentered : occ.LocalBounds;
            var center = _transform.GetWorldPosition(xform) + bounds.Center;
            // make sure a row of walls leaves no hairline gaps
            var box = Box2.CenteredAround(center, new Vector2(MathF.Max(bounds.Width, 1f), MathF.Max(bounds.Height, 1f)));
            handle.DrawRect(box, WallColor);
            drawnWalls++;
        }

        LastOccluderCount = drawnWalls;

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
    }

    private void DrawTileRects(DrawingHandleWorld handle, bool sunny)
    {
        for (var i = 0; i < _roof.Count; i++)
        {
            var roofGrid = _roof.Grids[i];
            var rects = sunny ? roofGrid.Sunny : roofGrid.Rects;
            if (rects.Count == 0 || _entManager.Deleted(roofGrid.Grid))
                continue;

            handle.SetTransform(Matrix3x2.Multiply(_transform.GetWorldMatrix(roofGrid.Grid), _maskInv));

            foreach (var rect in rects)
            {
                handle.DrawRect(rect, sunny ? SunnyColor : RoofColor);
            }
        }
    }

    /// <summary>
    /// Picks the sprites that throw a shadow this frame, closest to the eye first, up to the cap.
    /// </summary>
    private void CollectCasters(MapId mapId, Box2 box, Vector2 eyePos, Angle eyeRot)
    {
        _casters.Clear();
        _candidates.Clear();
        _windows.Clear();
        _fences.Clear();
        _tallestCaster = 0f;

        // no shader means no silhouettes, the walls still work without it
        _silProto ??= _proto.TryIndex(SilhouetteShader, out var proto) ? proto : null;
        if (_silProto == null)
        {
            LastCasterCount = 0;
            return;
        }

        // #Cythisiax Edited - query SpriteTree directly so trees, cacti, signs and static sundries cast shadows
        _spriteList.Clear();
        _spriteTree.QueryAabb(_spriteList, mapId, box);

        foreach (var (uid, sprite, xform) in _spriteList)
        {
            if (_mobStateQuery.TryGetComponent(uid, out var mobState))
            {
                // living mobs, the dead and downed ones lie flat so they get no standing shadow
                if (mobState.CurrentState != MobState.Alive)
                    continue;

                if (_stealthQuery.TryGetComponent(uid, out var stealth) && stealth.Enabled)
                    continue;

                TryAddCaster(uid, sprite, xform, true, eyePos, eyeRot);
                continue;
            }

            if (_itemQuery.HasComponent(uid) || _projectileQuery.HasComponent(uid) || _wallMountQuery.HasComponent(uid))
                continue;

            if (_stealthQuery.TryGetComponent(uid, out var hidden) && hidden.Enabled)
                continue;

            // walls are already in the mask
            if (_occluderQuery.TryGetComponent(uid, out var occ) && occ.Enabled)
                continue;

            TryAddCaster(uid, sprite, xform, false, eyePos, eyeRot);
        }

        _candidates.Sort(CasterOrder);

        foreach (var cand in _candidates)
        {
            if (_casters.Count >= MaxCasters)
                break;

            // no shadow for anyone you could not see anyway, or it gives away hidden and sneaking players
            if (cand.Moves && !CanSee(eyePos, cand.Pos, mapId))
                continue;

            _casters.Add(cand);
            _tallestCaster = MathF.Max(_tallestCaster, MathF.Min(cand.Height, TallestSprite));
        }

        LastCasterCount = _casters.Count;
    }

    // the engine one always counts the middle of the tile too, that makes a railing on the tile edge look thick
    private bool TryGetHardBox(EntityUid uid, Vector2 pos, Angle rot, out Box2 box)
    {
        box = default;
        if (!_fixturesQuery.TryGetComponent(uid, out var fixtures))
            return false;

        var transform = new Transform(pos, (float) rot.Theta);
        var found = false;
        foreach (var fixture in fixtures.Fixtures.Values)
        {
            if (!fixture.Hard)
                continue;

            for (var i = 0; i < fixture.Shape.ChildCount; i++)
            {
                var part = fixture.Shape.ComputeAABB(transform, i);
                box = found ? box.Union(part) : part;
                found = true;
            }
        }

        return found;
    }

    private bool CanSee(Vector2 eyePos, Vector2 pos, MapId mapId)
    {
        return _examine.InRangeUnOccluded(new MapCoordinates(eyePos, mapId), new MapCoordinates(pos, mapId), MobSightRange, null);
    }

    // floor decor turns its solid body off, but having one at all means it stands up
    private bool HasSolidShape(EntityUid uid)
    {
        if (!_fixturesQuery.TryGetComponent(uid, out var fixtures))
            return false;

        foreach (var fixture in fixtures.Fixtures.Values)
        {
            if (fixture.Hard)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The box round the painted pixels of a sprite, in tiles from its middle the way it stands on screen.
    /// </summary>
    private bool TryGetPaintedBox(SpriteComponent sprite, Angle rot, Angle eyeRot, out Box2 box)
    {
        box = default;
        var found = false;

        // same steps the engine takes when it draws the sprite
        var turned = (rot + eyeRot).Reduced().FlipPositive();
        var snap = sprite.SnapCardinals ? turned.GetCardinalDir().ToAngle() : Angle.Zero;
        var spin = Matrix3Helpers.CreateRotation(sprite.NoRotation ? Angle.Zero : turned - snap);
        var spriteMatrix = Matrix3x2.Multiply(sprite.LocalMatrix, spin);

        var layers = sprite.LayerData;
        for (var l = 0; l < layers.Count; l++)
        {
            var layer = layers[l];
            // people have a lot of empty layers waiting for clothes, those would count as a full picture
            if (layer.Blank || !_sprites.IsVisible(layer))
                continue;

            var dir = RsiDirection.South;
            var part = Box2.CenteredAround(Vector2.Zero, (Vector2) layer.PixelSize / EyeManager.PixelsPerMeter);
            if (layer.Texture == null && layer.ActualRsi is { } rsi && rsi.TryGetState(layer.State, out var state))
            {
                dir = SpriteComponent.Layer.GetDirection(state.RsiDirections, turned);
                var drawn = sprite.EnableDirectionOverride ? sprite.DirectionOverride.Convert(state.RsiDirections) : dir;
                part = GetPaintedBox(rsi, layer.State, drawn.OffsetRsiDir(layer.DirOffset));
            }

            if (part.Width <= 0f || part.Height <= 0f)
                continue;

            layer.GetLayerDrawMatrix(dir, out var layerMatrix);
            part = Matrix3x2.Multiply(layerMatrix, spriteMatrix).TransformBox(part);
            box = found ? box.Union(part) : part;
            found = true;
        }

        return found;
    }

    private Box2 GetPaintedBox(RSI rsi, RSI.StateId state, RsiDirection dir)
    {
        var key = (rsi, state, dir);
        if (_paintedBoxes.TryGetValue(key, out var box))
            return box;

        // the click maps know which pixels are painted, they also say yes up to two pixels away
        // so asking from two pixels outside the picture tests just the edge row and the answer is exact
        const int near = 2;
        var (width, height) = rsi.Size;

        bool Row(int y)
        {
            for (var x = 0; x < width + near; x += near * 2 + 1)
            {
                if (_clickMaps.IsOccluding(rsi, state, dir, 0, new Vector2i(x, y)))
                    return true;
            }

            return false;
        }

        bool Column(int x)
        {
            for (var y = 0; y < height + near; y += near * 2 + 1)
            {
                if (_clickMaps.IsOccluding(rsi, state, dir, 0, new Vector2i(x, y)))
                    return true;
            }

            return false;
        }

        var top = -near;
        while (top < height && !Row(top))
            top++;

        // nothing painted at all
        if (top >= height)
            return _paintedBoxes[key] = default;

        var bottom = height - 1 + near;
        while (!Row(bottom))
            bottom--;

        var left = -near;
        while (!Column(left))
            left++;

        var right = width - 1 + near;
        while (!Column(right))
            right--;

        // back to the real pixels, then to tiles with up being up
        var min = new Vector2(left + near - width / 2f, height / 2f - (bottom - near + 1));
        var max = new Vector2(right - near + 1 - width / 2f, height / 2f - (top + near));
        return _paintedBoxes[key] = new Box2(min / EyeManager.PixelsPerMeter, max / EyeManager.PixelsPerMeter);
    }

    private void TryAddCaster(EntityUid uid, SpriteComponent sprite, TransformComponent xform, bool isMob, Vector2 eyePos, Angle eyeRot)
    {
        if (!sprite.Visible || sprite.ContainerOccluded)
            return;

        _physicsQuery.TryGetComponent(uid, out var body);

        // #Cythisiax Fixed - flags and barrels on the map are often not bolted down, so loose things count too
        if (!isMob && !xform.Anchored && body == null)
            return;

        // ghosts, smoke and sparks have no shadow, and things on a wall have the wall right behind them
        if (!isMob && sprite.DrawDepth is >= (int) DrawDepth.Gasses or (int) DrawDepth.WallMountedItems)
            return;

        // #Cythisiax Fixed - train tracks and rugs lie flat, shelters and barrel piles are drawn at the same level but do stand up
        var floorLevel = !isMob && sprite.DrawDepth <= (int) DrawDepth.HighFloorObjects;
        if (floorLevel && (sprite.DrawDepth < (int) DrawDepth.FloorObjects || !sprite.NoRotation))
            return;

        var hard = !isMob && body is { Hard: true, CanCollide: true };
        var (pos, rot) = _transform.GetWorldPositionRotation(xform);
        var hardBox = default(Box2);
        hard = hard && TryGetHardBox(uid, pos, rot, out hardBox);

        // before the indoor check, windows sit under the edge of the roof
        if (hard && hardBox.Width > 0.9f && hardBox.Height > 0.9f && _tags.HasTag(uid, WindowTag))
        {
            _windows.Add(hardBox);
            return;
        }

        if (IsIndoor(xform))
            return;

        // anything that can move might be hiding behind a wall
        var moves = isMob || body is { BodyType: not BodyType.Static } && !xform.Anchored;

        // #Cythisiax Fixed - a fence going up the screen is a long thin wall and not a row of poles
        var eyeTurns = (int) MathF.Round((float) eyeRot.Theta / (MathF.PI / 2f));
        var sideways = eyeTurns % 2 != 0;
        var across = sideways ? hardBox.Height : hardBox.Width;
        var along = sideways ? hardBox.Width : hardBox.Height;
        // #Cythisiax Fixed - a cactus has a thin tall body too, but its picture never turns and a fence one does
        if (hard && !sprite.NoRotation && across <= FenceThin && along >= FenceLong)
        {
            if (moves && !CanSee(eyePos, pos, xform.MapID))
                return;

            // full tile long so two pieces in a row leave no gap
            var thick = MathF.Max(across, FenceDrawWidth);
            var length = MathF.Max(along, 1f);
            _fences.Add(Box2.CenteredAround(hardBox.Center, sideways ? new Vector2(length, thick) : new Vector2(thick, length)));
            return;
        }

        // #Cythisiax Fixed - uses the painted pixels, the engine box has room for every rotation so shadows started way below the feet
        if (!TryGetPaintedBox(sprite, rot, eyeRot, out var bounds))
            return;

        if (!isMob)
        {
            if (bounds.Height < LowHeight || bounds.Width > MaxSize || bounds.Height > MaxSize)
                return;

            if (floorLevel && bounds.Height <= TallHeight && !HasSolidShape(uid))
                return;

            // hangs on a wall or a ceiling
            if (!hard && bounds.Bottom > 0f)
                return;
        }

        // a wide thing at a slant has no clear feet line
        var turns = (float) (rot + eyeRot).Theta / (MathF.PI / 2f);
        if (!sprite.NoRotation && bounds.Width > CarLong && MathF.Abs(turns - MathF.Round(turns)) > 0.03f)
            return;

        // #Cythisiax Added - a car is as deep as it is long, so it goes in with the fences as a block
        var longSide = MathF.Max(hardBox.Width, hardBox.Height);
        var shortSide = MathF.Min(hardBox.Width, hardBox.Height);
        if (hard && !sprite.NoRotation && longSide >= CarLong && shortSide >= CarDeep)
        {
            if (moves && !CanSee(eyePos, pos, xform.MapID))
                return;

            // the solid part stops above the wheels, so stretch it down to them
            if (eyeTurns % 4 == 0)
                hardBox.Bottom = MathF.Min(hardBox.Bottom, pos.Y + bounds.Bottom);

            _fences.Add(hardBox);
            return;
        }

        _candidates.Add(new Caster
        {
            Uid = uid,
            Sprite = sprite,
            Pos = pos,
            Rot = rot,
            FeetOffset = bounds.Bottom,
            Height = bounds.Height,
            DistSq = (pos - eyePos).LengthSquared(),
            Moves = moves,
        });
    }

    /// <summary>
    /// Draws every caster sprite with its own copy of the silhouette shader. We go through the screen handle
    /// DrawEntity because that sets up a world style view for the sprite and leaves our shader alone.
    /// </summary>
    // reused to park layer shaders while a caster draws
    private readonly List<SpriteComponent.Layer> _stashedLayers = new();
    private readonly List<ShaderInstance> _stashedShaders = new();

    private void DrawSilhouettes()
    {
        var handle = _silHandle;
        if (handle == null || _silProto == null)
            return;

        handle.SetTransform(Matrix3x2.Identity);

        var scale = new Vector2(_silPixelsPerTile / EyeManager.PixelsPerMeter);

        for (var i = 0; i < _casters.Count; i++)
        {
            var caster = _casters[i];

            if (i == _silPool.Count)
                _silPool.Add(_silProto.InstanceUnique());

            var shader = _silPool[i];
            if (_entManager.Deleted(caster.Uid))
                continue;

            var pixel = Vector2.Transform(caster.Pos, _maskInv);
            shader.SetParameter("pixelsPerTile", _silPixelsPerTile);
            shader.SetParameter("feetPixel", _silHeight - pixel.Y + caster.FeetOffset * _silPixelsPerTile);

            var sprite = caster.Sprite;

            // layers with their own shader (every humanoid has a stencil one) would knock our shader off
            // halfway through the sprite, so we pull those shaders off just for this one draw and put them back after
            _stashedLayers.Clear();
            _stashedShaders.Clear();
            var layers = sprite.LayerData;
            for (var l = 0; l < layers.Count; l++)
            {
                if (layers[l].Shader == null)
                    continue;

                _stashedLayers.Add(layers[l]);
                _stashedShaders.Add(layers[l].Shader!);
                layers[l].Shader = null;
            }

            try
            {
                handle.UseShader(shader);
                handle.DrawEntity(caster.Uid,
                    pixel,
                    scale,
                    caster.Rot,
                    _silEyeRot,
                    sprite.EnableDirectionOverride ? sprite.DirectionOverride : null,
                    sprite);
            }
            finally
            {
                for (var l = 0; l < _stashedLayers.Count; l++)
                {
                    _stashedLayers[l].Shader = _stashedShaders[l];
                }
            }
        }

        handle.UseShader(null);
    }

    private bool IsIndoor(TransformComponent xform)
    {
        var parent = xform.ParentUid;

        for (var i = 0; i < _roof.Count; i++)
        {
            var roofGrid = _roof.Grids[i];
            if (roofGrid.Grid != parent)
                continue;

            var local = xform.LocalPosition;
            var tile = new Vector2i((int) MathF.Floor(local.X / roofGrid.TileSize), (int) MathF.Floor(local.Y / roofGrid.TileSize));
            return roofGrid.Tiles.Contains(tile);
        }

        return false;
    }

    protected override void DisposeBehavior()
    {
        _resources.Dispose();
        base.DisposeBehavior();
    }

    private sealed class CachedResources : IDisposable
    {
        public IRenderTexture? Mask;

        // the sprite picture, R is height above the feet and G says a sprite is here
        public IRenderTexture? Silhouette;

        public void Dispose()
        {
            Mask?.Dispose();
            Silhouette?.Dispose();
        }
    }
}
