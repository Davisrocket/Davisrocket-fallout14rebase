// #Cythisiax Added - The random town branch on the train panel, hanging below Wendover.
using System.Numerics;
using Content.Shared._ft14.Train;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;

namespace Content.Client._ft14.Train;

/// <summary>
/// Carries the dashed branch line on down from Wendover to a circle for the random town, in the middle
/// third of the panel so it sits right under Wendover. Filled green when the train is parked there,
/// yellow ring when it's on its way.
/// </summary>
public sealed class TrainBranchMap : Control
{
    private static readonly Color Outline = Color.FromHex("#d8d8d8");
    private static readonly Color ParkedFill = Color.FromHex("#3f8f3f");
    private static readonly Color Heading = Color.FromHex("#e8c547");

    public TrainPlace? ParkedAt;
    public TrainPlace? HeadingTo;

    public TrainBranchMap()
    {
        MinHeight = 64;
        HorizontalExpand = true;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var scale = UIScale;
        var radius = 22f * scale;
        var centre = new Vector2(PixelSize.X / 2f, PixelSize.Y - radius - 4f * scale);

        TrainLineMap.DrawDashesDown(handle, centre.X, 0f, centre.Y - radius - 6f * scale, scale);

        if (ParkedAt == TrainPlace.RandomTown)
            handle.DrawCircle(centre, radius, ParkedFill);

        var color = HeadingTo == TrainPlace.RandomTown ? Heading : Outline;
        var thickness = MathF.Max(2f, 3f * scale);
        for (var i = 0f; i < thickness; i += 1f)
        {
            handle.DrawCircle(centre, radius - i, color, false);
        }
    }
}
