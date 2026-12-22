// #Cythisiax Added - The little line map on the train panel in the admin Staff tab.
using System.Numerics;
using Content.Shared._ft14.Train;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;

namespace Content.Client._ft14.Train;

/// <summary>
/// Draws the main line stops as a simple line map. The War Zone on the left, then Wendover, the Glowing Sea
/// and Mohave Valley on the right, joined by dashed track. Each stop sits over a quarter of the width,
/// so the names and buttons laid out in quarters under it line up. // #Cythisiax Edited - Mohave added The random town branch hangs below
/// Wendover and is drawn by TrainBranchMap.
/// Where the train is parked gets filled in green, and where it's heading gets a yellow outline.
/// </summary>
public sealed class TrainLineMap : Control
{
    private static readonly Color Outline = Color.FromHex("#d8d8d8");
    private static readonly Color Track = Color.FromHex("#9b1b30");
    private static readonly Color ParkedFill = Color.FromHex("#3f8f3f");
    private static readonly Color Heading = Color.FromHex("#e8c547");

    public TrainPlace? ParkedAt;
    public TrainPlace? HeadingTo;

    public TrainLineMap()
    {
        MinHeight = 70;
        HorizontalExpand = true;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var scale = UIScale;
        var width = PixelSize.X;
        var mid = PixelSize.Y / 2f;
        var radius = 22f * scale;
        var halfWide = 48f * scale;
        var halfTall = 20f * scale;

        // #Cythisiax Edited - four stops now, each over a quarter of the width, Mohave Valley past the Glowing Sea
        var war = new Vector2(width / 8f, mid);
        var home = new Vector2(width * 3f / 8f, mid);
        var sea = new Vector2(width * 5f / 8f, mid);
        var mohave = new Vector2(width * 7f / 8f, mid);

        // The track first, so the stops sit on top of it.
        var pad = 6f * scale;
        DrawDashes(handle, war.X + radius + pad, home.X - halfWide - pad, mid, scale);
        DrawDashes(handle, home.X + halfWide + pad, sea.X - radius - pad, mid, scale);
        DrawDashes(handle, sea.X + radius + pad, mohave.X - radius - pad, mid, scale); // #Cythisiax Added

        // #Cythisiax Added - the branch line starts out of the bottom of Wendover and runs down the panel
        DrawDashesDown(handle, home.X, mid + halfTall + pad, PixelSize.Y, scale);

        DrawCircleStop(handle, war, radius, scale, TrainPlace.WarZone);
        DrawRectStop(handle, home, halfWide, halfTall, scale, TrainPlace.Wendover);
        DrawCircleStop(handle, sea, radius, scale, TrainPlace.GlowingSea);
        DrawCircleStop(handle, mohave, radius, scale, TrainPlace.Mohave); // #Cythisiax Added
    }

    // #Cythisiax Added - for the branch line going down to the random town
    public static void DrawDashesDown(DrawingHandleScreen handle, float x, float from, float to, float scale)
    {
        var dash = 10f * scale;
        var gap = 6f * scale;
        var half = 1.5f * scale;
        for (var y = from; y < to; y += dash + gap)
        {
            var end = MathF.Min(y + dash, to);
            handle.DrawRect(new UIBox2(x - half, y, x + half, end), Track);
        }
    }

    private void DrawDashes(DrawingHandleScreen handle, float from, float to, float y, float scale)
    {
        var dash = 10f * scale;
        var gap = 6f * scale;
        var half = 1.5f * scale;
        for (var x = from; x < to; x += dash + gap)
        {
            var end = MathF.Min(x + dash, to);
            handle.DrawRect(new UIBox2(x, y - half, end, y + half), Track);
        }
    }

    private void DrawCircleStop(DrawingHandleScreen handle, Vector2 centre, float radius, float scale, TrainPlace place)
    {
        if (ParkedAt == place)
            handle.DrawCircle(centre, radius, ParkedFill);

        var color = HeadingTo == place ? Heading : Outline;

        // Circles only draw one pixel wide, so stack a few to get a thicker ring.
        var thickness = MathF.Max(2f, 3f * scale);
        for (var i = 0f; i < thickness; i += 1f)
        {
            handle.DrawCircle(centre, radius - i, color, false);
        }
    }

    private void DrawRectStop(DrawingHandleScreen handle, Vector2 centre, float halfWide, float halfTall, float scale, TrainPlace place)
    {
        var box = new UIBox2(centre.X - halfWide, centre.Y - halfTall, centre.X + halfWide, centre.Y + halfTall);
        if (ParkedAt == place)
            handle.DrawRect(box, ParkedFill);

        var color = HeadingTo == place ? Heading : Outline;
        var thickness = MathF.Max(2f, 3f * scale);
        handle.DrawRect(new UIBox2(box.Left, box.Top, box.Right, box.Top + thickness), color);
        handle.DrawRect(new UIBox2(box.Left, box.Bottom - thickness, box.Right, box.Bottom), color);
        handle.DrawRect(new UIBox2(box.Left, box.Top, box.Left + thickness, box.Bottom), color);
        handle.DrawRect(new UIBox2(box.Right - thickness, box.Top, box.Right, box.Bottom), color);
    }
}
