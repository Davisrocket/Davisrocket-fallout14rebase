// #Cythisiax Added - Wendover train. Marker that loads the train car when an admin asks for it.
using Robust.Shared.Audio;
using Robust.Shared.Utility;

namespace Content.Server._ft14.Train;

/// <summary>
/// Put this on the first marker of a route. When an admin loads the train, from the Staff tab or with starttrain,
/// the train car shows up on top of this marker and rolls to the home station to park.
/// The marker also needs a TrainWaypointComponent so it counts as the first stop.
/// </summary>
[RegisterComponent]
public sealed partial class TrainSpawnerComponent : Component
{
    /// <summary>
    /// The train car map file to load.
    /// </summary>
    [DataField]
    public ResPath GridPath = new("/Maps/_ft14/Train/wendover_train.yml");

    /// <summary>
    /// Top speed of the train, in tiles per second. A normal brahdo runs at 5.
    /// </summary>
    [DataField]
    public float Speed = 10f;

    /// <summary>
    /// How fast it picks up speed after leaving a stop, in tiles per second gained each second.
    /// </summary>
    [DataField]
    public float Acceleration = 1f;

    /// <summary>
    /// How many tiles out from a stop the train starts slowing down.
    /// </summary>
    [DataField]
    public float BrakeDistance = 50f;

    /// <summary>
    /// Slowest it ever crawls while moving, so it never stalls just short of a stop.
    /// </summary>
    [DataField]
    public float MinSpeed = 0.75f;

    /// <summary>
    /// Which tile of the train car gets lined up on top of each marker.
    /// For the 30 by 4 car the spawner prototype sets tile 20 of the upper inside row. Put the marker on the north track row
    /// and the inside sits on both track rows with the walls on the platform edges.
    /// </summary>
    // #Cythisiax Edited - the train car got longer, the spawner prototype picks which tile lines up
    [DataField]
    public Vector2i AnchorTile = new(10, 2);

    /// <summary>
    /// Horn played on the train every time it pulls away from a stop.
    /// </summary>
    [DataField]
    public SoundSpecifier? DepartSound;

    // #Cythisiax Added - steel wheels on the track so people hear it coming
    /// <summary>
    /// Looping rumble played on the train the whole time it's rolling.
    /// </summary>
    [DataField]
    public SoundSpecifier? MovingSound;

    /// <summary>
    /// Whether the train rides the long train ride map whenever it goes between regions.
    /// </summary>
    [DataField]
    public bool RideBetweenRegions = true;

    /// <summary>
    /// The train this marker made, if it is still around.
    /// </summary>
    [ViewVariables]
    public EntityUid? Train;
}
