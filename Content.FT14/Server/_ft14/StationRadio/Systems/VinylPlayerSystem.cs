// #Cythisiax Added - ported from fork Content.Server/_Goobstation/StationRadio/Systems/VinylPlayerSystem.cs
using Content.Shared._ft14.StationRadio.Components;
using Content.Shared.DeviceLinking.Systems;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.Power;
using Content.Shared.Power.EntitySystems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;

namespace Content.Server._ft14.StationRadio.Systems;

public sealed partial class VinylPlayerSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private DeviceLinkSystem _link = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VinylPlayerComponent, EntityTerminatingEvent>(OnDelete);
        SubscribeLocalEvent<VinylPlayerComponent, PowerChangedEvent>(OnPowerChanged);
        SubscribeLocalEvent<VinylPlayerComponent, EntInsertedIntoContainerMessage>(OnVinylInserted);
        SubscribeLocalEvent<VinylPlayerComponent, EntRemovedFromContainerMessage>(OnVinylRemove);
        SubscribeLocalEvent<VinylPlayerComponent, NewLinkEvent>(OnNewLink);
        SubscribeLocalEvent<VinylPlayerComponent, SourcePortDisconnectedEvent>(OnDisconnect);
    }

    private void OnPowerChanged(Entity<VinylPlayerComponent> ent, ref PowerChangedEvent args)
    {
        SetAudioState(ent, !args.Powered ? AudioState.Paused : AudioState.Playing);
    }

    private void OnNewLink(Entity<VinylPlayerComponent> ent, ref NewLinkEvent args)
    {
        if (args.SourcePort != ent.Comp.MusicOutputPort)
            return;

        ent.Comp.ServerEntity = args.Sink;
    }

    private void OnDisconnect(Entity<VinylPlayerComponent> ent, ref SourcePortDisconnectedEvent args)
    {
        if (args.Port != ent.Comp.MusicOutputPort)
            return;
        StopAudio(ent);
        ent.Comp.ServerEntity = null;
    }

    private void OnDelete(Entity<VinylPlayerComponent> ent, ref EntityTerminatingEvent args)
    {
        StopAudio(ent);
    }

    private void OnVinylInserted(Entity<VinylPlayerComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        StartAudio(ent, args.Entity);
    }

    private void OnVinylRemove(Entity<VinylPlayerComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        StopAudio(ent);
    }

    public void StartAudio(Entity<VinylPlayerComponent> ent, Entity<VinylComponent?> vinyl)
    {
        var (uid, comp) = ent;
        if (_net.IsClient
            || comp.RequiresPower
            && !_power.IsPowered(uid)
            || !Resolve(vinyl.Owner, ref vinyl.Comp, false)
            || vinyl.Comp.Song == null)
            return;

        var audio = _audio.PlayPredicted(vinyl.Comp.Song, uid, uid, AudioParams.Default.WithVolume(-5f).WithMaxDistance(4.5f));
        if (audio != null)
            comp.SoundEntity = audio.Value.Entity;

        if (ent.Comp.ServerEntity == null)
            return;

        var payload = new StationRadioPlayAudioPayload
        {
            Sound = vinyl.Comp.Song,
            Playback = 0.0f,
        };

        _link.InvokePort(ent.Owner, ent.Comp.MusicOutputPort, ref payload);
    }

    public void StopAudio(Entity<VinylPlayerComponent> ent)
    {
        ent.Comp.SoundEntity = _audio.Stop(ent.Comp.SoundEntity);

        if (ent.Comp.ServerEntity == null)
            return;

        var payload = new StationRadioStopAudioPayload();

        _link.InvokePort(ent.Owner, ent.Comp.MusicOutputPort, ref payload);
    }

    public void SetAudioState(Entity<VinylPlayerComponent> ent, AudioState state)
    {
        _audio.SetState(ent.Comp.SoundEntity, state);

        if (ent.Comp.ServerEntity == null)
            return;

        var payload = new StationRadioSetAudioStatePayload
        {
            State = state,
        };

        _link.InvokePort(ent.Owner, ent.Comp.MusicOutputPort, ref payload);
    }
}
