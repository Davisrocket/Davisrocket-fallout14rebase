// #Cythisiax Added - live's explosion fire, ported out of Wizden's ExplosionOverlay
// every tile the blast reaches gets a flame that joins up with its neighbours, so the fire shows the blast's real shape
// around walls and corners, then it burns down over a few seconds instead of vanishing

using System.Numerics;
using Content.Client.Explosion;
using Content.Shared.Explosion.Components;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._ft14.Effects;

internal sealed partial class ExplosionFlameOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> FireShader = "TileFire";

    // how far the flame quad hangs past the tile, must match the consts in tile_fire.swsl
    private const float OverSide = 0.45f;
    private const float OverTop = 0.8f;
    private const float OverBottom = 0.45f;

    private const float BurnDownTime = 7f;
    private const int MaxBurnDowns = 16;

    // six vertices per tile, flushed whenever the buffer fills up
    private const int MaxVerts = 6 * 1024;

    private readonly IEntityManager _entMan;
    private readonly IGameTiming _timing;
    private readonly SharedAppearanceSystem _appearance;
    private readonly SharedTransformSystem _xform;
    private readonly ShaderInstance _shader;

    private readonly DrawVertexUV2DColor[] _verts = new DrawVertexUV2DColor[MaxVerts];
    private int _vertCount;

    private readonly HashSet<Vector2i> _lit = new();
    private readonly List<BurningFire> _burnDowns = new();

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    public ExplosionFlameOverlay(IEntityManager entMan, SharedAppearanceSystem appearance)
    {
        _entMan = entMan;
        _timing = IoCManager.Resolve<IGameTiming>();
        _appearance = appearance;
        _xform = entMan.System<SharedTransformSystem>();

        // one shared instance, the per tile data rides in the vertex colour
        _shader = IoCManager.Resolve<IPrototypeManager>().Index(FireShader).InstanceUnique();
        _shader.SetParameter("tintStrength", 0.35f);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        handle.UseShader(_shader);

        var query = _entMan.EntityQueryEnumerator<ExplosionVisualsComponent, ExplosionVisualsTexturesComponent>();
        while (query.MoveNext(out var uid, out var visuals, out var textures))
        {
            if (visuals.Epicenter.MapId != args.MapId)
                continue;

            if (!_appearance.TryGetData(uid, ExplosionAppearanceData.Progress, out int index))
                continue;

            index = Math.Min(index, visuals.Intensity.Count - 1);
            SetTint(textures.FireColor ?? Color.White);
            var intensity = GetIntensity(visuals, textures, index);

            foreach (var (gridId, tiles) in visuals.Tiles)
            {
                if (!_entMan.TryGetComponent(gridId, out MapGridComponent? grid))
                    continue;

                CollectTiles(tiles, index, _lit);
                DrawTiles(handle, args.WorldBounds, _xform.GetWorldMatrix(gridId), grid.TileSize, _lit, intensity, 1f);
            }

            if (visuals.SpaceTiles == null)
                continue;

            CollectTiles(visuals.SpaceTiles, index, _lit);
            DrawTiles(handle, args.WorldBounds, visuals.SpaceMatrix, visuals.SpaceTileSize, _lit, intensity, 1f);
        }

        DrawBurnDowns(handle, args.WorldBounds, args.MapId);

        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(null);
    }

    /// <summary>
    /// Remembers the tiles of an explosion that is ending, so its fire can burn down instead of blinking out.
    /// </summary>
    public void AddBurnDown(ExplosionVisualsComponent visuals, ExplosionVisualsTexturesComponent textures)
    {
        if (visuals.Epicenter.MapId == MapId.Nullspace)
            return;

        var last = visuals.Intensity.Count - 1;
        var burn = new BurningFire(
            visuals.Epicenter.MapId,
            (float) _timing.RealTime.TotalSeconds,
            GetIntensity(visuals, textures, last),
            textures.FireColor ?? Color.White);

        foreach (var (gridId, tileSets) in visuals.Tiles)
        {
            if (!_entMan.TryGetComponent(gridId, out MapGridComponent? grid))
                continue;

            var part = new BurningPart(gridId, Matrix3x2.Identity, grid.TileSize);
            CollectTiles(tileSets, last, part.Tiles);
            burn.Parts.Add(part);
        }

        if (visuals.SpaceTiles != null)
        {
            var part = new BurningPart(null, visuals.SpaceMatrix, visuals.SpaceTileSize);
            CollectTiles(visuals.SpaceTiles, last, part.Tiles);
            burn.Parts.Add(part);
        }

        if (_burnDowns.Count >= MaxBurnDowns)
            _burnDowns.RemoveAt(0);

        _burnDowns.Add(burn);
    }

    private void DrawBurnDowns(DrawingHandleWorld handle, Box2Rotated worldBounds, MapId mapId)
    {
        var now = (float) _timing.RealTime.TotalSeconds;

        for (var i = _burnDowns.Count - 1; i >= 0; i--)
        {
            var burn = _burnDowns[i];
            var left = 1f - (now - burn.Start) / BurnDownTime;
            if (left <= 0f)
            {
                _burnDowns.RemoveAt(i);
                continue;
            }

            if (burn.Map != mapId)
                continue;

            SetTint(burn.Tint);

            foreach (var part in burn.Parts)
            {
                var matrix = part.SpaceMatrix;
                if (part.Grid is { } grid)
                {
                    if (!_entMan.EntityExists(grid))
                        continue;

                    matrix = _xform.GetWorldMatrix(grid);
                }

                DrawTiles(handle, worldBounds, matrix, part.TileSize, part.Tiles, burn.Intensity, left);
            }
        }
    }

    private void SetTint(Color tint)
    {
        _shader.SetParameter("tint", new Vector3(tint.R, tint.G, tint.B));
    }

    /// <summary>
    /// One strength for the whole blast. Giving each ring its own shows tile sized colour steps in the fire.
    /// </summary>
    private static float GetIntensity(ExplosionVisualsComponent visuals, ExplosionVisualsTexturesComponent textures, int index)
    {
        var strongest = 0f;
        for (var i = 0; i <= index; i++)
        {
            strongest = Math.Max(strongest, visuals.Intensity[i]);
        }

        var scale = Math.Max(textures.IntensityPerState * Math.Max(textures.FireFrames.Count, 1), 0.001f);
        return Math.Clamp(strongest / scale, 0f, 1f);
    }

    private static void CollectTiles(Dictionary<int, List<Vector2i>> tileSets, int index, HashSet<Vector2i> lit)
    {
        lit.Clear();
        for (var i = 0; i <= index; i++)
        {
            if (tileSets.TryGetValue(i, out var tiles))
                lit.UnionWith(tiles);
        }
    }

    /// <param name="heat">How much fire is left, 1 while the explosion is live and falling to 0 as it burns down.</param>
    private void DrawTiles(
        DrawingHandleWorld handle,
        Box2Rotated worldBounds,
        Matrix3x2 worldMatrix,
        ushort tileSize,
        HashSet<Vector2i> lit,
        float intensity,
        float heat)
    {
        Matrix3x2.Invert(worldMatrix, out var invMatrix);
        var bounds = invMatrix.TransformBox(worldBounds).Enlarged(tileSize * 2);
        handle.SetTransform(worldMatrix);

        foreach (var tile in lit)
        {
            if (!bounds.Contains((tile + Vector2Helpers.Half) * tileSize))
                continue;

            var seed = (((tile.X * 73856093) ^ (tile.Y * 19349663)) & 0xFFFF) / 65535f;

            // the shader reads these through the vertex colour, which the engine treats as srgb, so pre encode it
            var data = Color.ToSrgb(new Color(NeighbourMask(lit, tile) / 255f, intensity, heat, Math.Max(seed, 0.01f)));
            AddTileQuad(handle, tile, tileSize, data);
        }

        Flush(handle);
    }

    // sides are N 1, E 2, S 4, W 8, then corners NE 16, SE 32, SW 64, NW 128
    private static int NeighbourMask(HashSet<Vector2i> lit, Vector2i tile)
    {
        var mask = 0;
        if (lit.Contains(new Vector2i(tile.X, tile.Y + 1))) mask |= 1;
        if (lit.Contains(new Vector2i(tile.X + 1, tile.Y))) mask |= 2;
        if (lit.Contains(new Vector2i(tile.X, tile.Y - 1))) mask |= 4;
        if (lit.Contains(new Vector2i(tile.X - 1, tile.Y))) mask |= 8;
        if (lit.Contains(new Vector2i(tile.X + 1, tile.Y + 1))) mask |= 16;
        if (lit.Contains(new Vector2i(tile.X + 1, tile.Y - 1))) mask |= 32;
        if (lit.Contains(new Vector2i(tile.X - 1, tile.Y - 1))) mask |= 64;
        if (lit.Contains(new Vector2i(tile.X - 1, tile.Y + 1))) mask |= 128;
        return mask;
    }

    private void AddTileQuad(DrawingHandleWorld handle, Vector2i tile, ushort tileSize, Color data)
    {
        if (_vertCount + 6 > _verts.Length)
            Flush(handle);

        // uv is the tile corner in grid space, uv2 is the spot inside the tile, 0 to 1 is the tile and the rest is overhang
        var corner = new Vector2(tile.X, tile.Y);
        var bl = Vertex(corner, -OverSide, -OverBottom, tileSize, data);
        var br = Vertex(corner, 1f + OverSide, -OverBottom, tileSize, data);
        var tr = Vertex(corner, 1f + OverSide, 1f + OverTop, tileSize, data);
        var tl = Vertex(corner, -OverSide, 1f + OverTop, tileSize, data);

        _verts[_vertCount++] = bl;
        _verts[_vertCount++] = br;
        _verts[_vertCount++] = tr;
        _verts[_vertCount++] = bl;
        _verts[_vertCount++] = tr;
        _verts[_vertCount++] = tl;
    }

    private static DrawVertexUV2DColor Vertex(Vector2 corner, float x, float y, ushort tileSize, Color data)
    {
        return new DrawVertexUV2DColor
        {
            Position = (corner + new Vector2(x, y)) * tileSize,
            UV = corner,
            UV2 = new Vector2(x, y),
            Color = data,
        };
    }

    private void Flush(DrawingHandleWorld handle)
    {
        if (_vertCount == 0)
            return;

        handle.DrawPrimitives(
            DrawPrimitiveTopology.TriangleList,
            Texture.White,
            new ReadOnlySpan<DrawVertexUV2DColor>(_verts, 0, _vertCount));

        _vertCount = 0;
    }

    private sealed class BurningFire(MapId map, float start, float intensity, Color tint)
    {
        public readonly MapId Map = map;
        public readonly float Start = start;
        public readonly float Intensity = intensity;
        public readonly Color Tint = tint;
        public readonly List<BurningPart> Parts = new();
    }

    /// <summary>
    /// Burning tiles on one grid, or loose space tiles placed by the matrix when there is no grid.
    /// </summary>
    private sealed class BurningPart(EntityUid? grid, Matrix3x2 spaceMatrix, ushort tileSize)
    {
        public readonly EntityUid? Grid = grid;
        public readonly Matrix3x2 SpaceMatrix = spaceMatrix;
        public readonly ushort TileSize = tileSize;
        public readonly HashSet<Vector2i> Tiles = new();
    }
}
