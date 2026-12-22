// #Cythisiax Added - Bits of the train system the horn cord, schedule board, fares and ride events lean on.
using Robust.Shared.Audio;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;

namespace Content.Server._ft14.Train;

public sealed partial class TrainSystem
{
    /// <summary>
    /// The train's big horn, the same one Wendover hears when it rolls in.
    /// </summary>
    private static readonly SoundSpecifier HornSound = new SoundPathSpecifier("/Audio/Items/airhorn.ogg");

    /// <summary>
    /// The train whose car this thing sits on, if it's on one.
    /// </summary>
    public Entity<TrainComponent>? TrainUnder(EntityUid uid)
    {
        if (Transform(uid).GridUid is not { } grid || !TryComp<TrainComponent>(grid, out var train))
            return null;

        return (grid, train);
    }

    /// <summary>
    /// The first train out right now, for boards and machines that aren't on the train itself.
    /// </summary>
    public Entity<TrainComponent>? AnyTrain()
    {
        var query = EntityQueryEnumerator<TrainComponent>();
        if (query.MoveNext(out var uid, out var train))
            return (uid, train);

        return null;
    }

    /// <summary>
    /// Blows the horn loud enough for everyone near the train to hear it.
    /// </summary>
    public void SoundHorn(EntityUid train)
    {
        _audio.PlayPvs(HornSound, train, AudioParams.Default.WithVolume(4f).WithMaxDistance(40f));
    }

    /// <summary>
    /// True while the train is out on the long train ride between maps.
    /// </summary>
    public bool IsOnRide(TrainComponent train)
    {
        return train.AfterRide != null && train.JumpTarget == null && train.Target is { } end
               && !TerminatingOrDeleted(end) && HasComp<TrainRideEndComponent>(end);
    }

    /// <summary>
    /// Public way to send a Wendover Rail message to everyone on the train's map, for the ride events.
    /// </summary>
    public void AnnounceToTrainMap(EntityUid train, string message, bool horn = false)
    {
        AnnounceOnTrainMap(train, message, horn);
    }

    /// <summary>
    /// Everyone standing on board.
    /// </summary>
    public List<ICommonSession> Riders(EntityUid train)
    {
        return GetRiderSessions(train);
    }

    /// <summary>
    /// Slows the train down toward a stop while a ride event holds it up. It keeps pointing at the far end
    /// of the ride so it picks up again the same way once it's let go.
    /// </summary>
    private void BrakeTowards(Entity<TrainComponent, PhysicsComponent> ent, EntityUid rideEnd, float frameTime)
    {
        var (uid, train, body) = ent;
        if (train.CurrentSpeed <= 0f)
            return;

        var speed = MathF.Max(0f, train.CurrentSpeed - train.RideBrake * frameTime);
        if (speed <= 0f)
        {
            Stop(uid, body);
            return;
        }

        train.CurrentSpeed = speed;
        var trainXform = Transform(uid);
        var delta = _xform.GetWorldPosition(rideEnd) - _xform.GetWorldPosition(trainXform);
        if (delta.LengthSquared() < 0.01f)
            return;

        var direction = delta / delta.Length();
        _physics.SetLinearVelocity(uid, direction * speed, body: body);
        RunOver(uid, trainXform, direction, speed * frameTime);
    }
}
