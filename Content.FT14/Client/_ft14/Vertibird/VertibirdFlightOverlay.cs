// #Cythisiax Added - small pilot only screen overlay for the long flight over the open wastes
using System.Numerics;
using Content.Shared._ft14.Train;
using Content.Shared._ft14.Vertibird;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Enums;
using Robust.Shared.Timing;

namespace Content.Client._ft14.Vertibird;

public sealed class VertibirdFlightOverlay : Overlay
{
    private const float BarWidth = 220f;
    private const float BarHeight = 8f;
    private const float TopGap = 90f;

    /// <summary>
    /// If the server goes quiet this long the overlay puts itself away.
    /// </summary>
    private static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(2.5);

    private readonly IGameTiming _timing;
    private readonly Font _font;

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    public VertibirdFlightInfoEvent? Info;
    public TimeSpan LastUpdate;

    public VertibirdFlightOverlay(IGameTiming timing, IResourceCache cache)
    {
        _timing = timing;
        _font = new VectorFont(cache.GetResource<FontResource>("/Fonts/NotoSans/NotoSans-Bold.ttf"), 13);
        ZIndex = 120;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (Info is not { Active: true } info || _timing.CurTime - LastUpdate > StaleAfter)
            return;

        var handle = args.ScreenHandle;

        // #Cythisiax Edited - the text only changes when a new update comes in, so build it once per update not per frame
        if (ReferenceEquals(info, _linesFor))
        {
            DrawLines(handle, args, info, _lines);
            return;
        }

        var lines = new List<string>
        {
            Loc.GetString("vertibird-flight-destination", ("place", info.Destination)),
            Loc.GetString("vertibird-flight-heading", ("direction", Loc.GetString(HeadingKey(info.Heading)))),
            Loc.GetString("vertibird-flight-flown", ("tiles", (int) MathF.Max(0f, info.Flown))),
            Loc.GetString("vertibird-flight-left", ("tiles", (int) MathF.Max(0f, info.Left))),
        };

        lines.Add(info.TurnBackIn > 0f
            ? Loc.GetString("vertibird-flight-turn-back", ("tiles", (int) info.TurnBackIn))
            : Loc.GetString("vertibird-flight-turning"));

        _lines = lines;
        _linesFor = info;
        DrawLines(handle, args, info, lines);
    }

    private List<string> _lines = new();
    private VertibirdFlightInfoEvent? _linesFor;

    private void DrawLines(DrawingHandleScreen handle, in OverlayDrawArgs args, VertibirdFlightInfoEvent info, List<string> lines)
    {
        var width = BarWidth;
        var lineHeight = 0f;
        foreach (var line in lines)
        {
            var size = handle.GetDimensions(_font, line, 1f);
            width = MathF.Max(width, size.X);
            lineHeight = MathF.Max(lineHeight, size.Y);
        }

        var bounds = args.ViewportBounds;
        var padding = new Vector2(12f, 8f);
        var height = lineHeight * lines.Count + BarHeight + 6f;
        var origin = new Vector2((bounds.Width - width) / 2f, TopGap);
        handle.DrawRect(new UIBox2(origin - padding, origin + new Vector2(width, height) + padding),
            new Color(0.05f, 0.05f, 0.05f, 0.75f));

        var y = origin.Y;
        for (var i = 0; i < lines.Count; i++)
        {
            // the last line is the turn back note, so it gets a warning colour
            var color = i == lines.Count - 1 ? new Color(0.95f, 0.75f, 0.3f) : Color.White;
            handle.DrawString(_font, new Vector2(origin.X, y), lines[i], color);
            y += lineHeight;
        }

        var bar = UIBox2.FromDimensions(new Vector2(origin.X, y + 4f), new Vector2(width, BarHeight));
        handle.DrawRect(bar, new Color(0.15f, 0.15f, 0.15f, 0.9f));
        var progress = info.Total > 0f ? Math.Clamp(info.Flown / info.Total, 0f, 1f) : 0f;
        if (progress > 0f)
            handle.DrawRect(new UIBox2(bar.Left, bar.Top, bar.Left + bar.Width * progress, bar.Bottom), new Color(0.4f, 0.8f, 0.4f));
    }

    private static string HeadingKey(SideMapSide side)
    {
        return side switch
        {
            SideMapSide.West => "vertibird-flight-dir-west",
            SideMapSide.East => "vertibird-flight-dir-east",
            SideMapSide.North => "vertibird-flight-dir-north",
            SideMapSide.South => "vertibird-flight-dir-south",
            _ => "vertibird-flight-dir-unknown",
        };
    }
}

public sealed partial class VertibirdFlightOverlaySystem : EntitySystem
{
    // #Cythisiax Fixed - no readonly on Dependency fields (RA0051), system is partial (RA0049)
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IResourceCache _cache = default!;
    [Dependency] private IGameTiming _timing = default!;

    private VertibirdFlightOverlay? _overlay;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<VertibirdFlightInfoEvent>(OnInfo);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        if (_overlay != null)
            _overlays.RemoveOverlay(_overlay);

        _overlay = null;
    }

    private void OnInfo(VertibirdFlightInfoEvent ev)
    {
        if (_overlay == null)
        {
            _overlay = new VertibirdFlightOverlay(_timing, _cache);
            _overlays.AddOverlay(_overlay);
        }

        _overlay.Info = ev;
        _overlay.LastUpdate = _timing.CurTime;
    }
}
