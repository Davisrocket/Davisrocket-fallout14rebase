// #Cythisiax Added - ported from fork Content.Server/_Misfits/Silicon/StationAiCameraHackSystem.cs onto Wizden StationAi.
// Changes from the fork: the AI/core/power/line-of-sight checks reuse StationAiNpcCommandSystem (the same checks the
// fork duplicated here), SurveillanceCameraComponent lives in Content.Shared.SurveillanceCamera.Components, and the
// vision/whitelist switches use Wizden's SharedStationAiSystem.SetVisionEnabled/SetWhitelistEnabled.
using Content.Shared._ft14.Silicon;
using Content.Shared.DoAfter;
using Content.Shared.Silicons.StationAi;
using Content.Shared.StationAi;
using Content.Shared.SurveillanceCamera.Components; // #Cythisiax Edited - fork: Content.Server.SurveillanceCamera
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;

namespace Content.Server._ft14.Silicon;

/// <summary>
/// [Changed by MisfitsCrew/Operator] Lets Z.A.X/Station AI remotely compromise visible cameras
/// that are not currently available for AI interaction.
/// </summary>
public sealed partial class StationAiCameraHackSystem : EntitySystem // #Cythisiax Edited - partial (RA0049)
{
    private static readonly TimeSpan HackDelay = TimeSpan.FromSeconds(30);
    private static readonly SoundSpecifier HackSound = new SoundCollectionSpecifier("sparks");

    // #Cythisiax Edited - no readonly on [Dependency] fields (RA0051)
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedStationAiSystem _stationAi = default!;
    [Dependency] private StationAiNpcCommandSystem _commands = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StationAiHeldComponent, StationAiHackCameraActionEvent>(OnHackCamera);
        SubscribeLocalEvent<SurveillanceCameraComponent, StationAiHackCameraDoAfterEvent>(OnHackDoAfter);
    }

    private void OnHackCamera(Entity<StationAiHeldComponent> ent, ref StationAiHackCameraActionEvent args)
    {
        if (args.Handled ||
            !_commands.ValidateAi(ent.Owner) ||
            !HasComp<SurveillanceCameraComponent>(args.Target) ||
            HasCameraAccess(args.Target) ||
            !_commands.CanSee(ent.Owner, Transform(args.Target).Coordinates))
        {
            return;
        }

        args.Handled = true;

        var doAfterComp = EnsureComp<DoAfterComponent>(args.Target);
        var doAfterArgs = new DoAfterArgs(
            EntityManager,
            args.Target,
            HackDelay,
            new StationAiHackCameraDoAfterEvent(),
            args.Target,
            target: args.Target)
        {
            BreakOnMove = true,
            DuplicateCondition = DuplicateConditions.SameTarget | DuplicateConditions.SameEvent,
            NeedHand = false,
            RequireCanInteract = false
        };

        if (!_doAfter.TryStartDoAfter(doAfterArgs, doAfterComp))
            return;

        _audio.PlayPvs(HackSound, args.Target, AudioParams.Default.WithVolume(-10f).WithMaxDistance(6f));
    }

    private void OnHackDoAfter(Entity<SurveillanceCameraComponent> ent, ref StationAiHackCameraDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        // #Cythisiax Edited - SetVisionEnabled/SetWhitelistEnabled return false when the value is already set, so no
        // need to read the restricted Enabled fields first (StationAi components are Access-restricted to the system).
        var vision = EnsureComp<StationAiVisionComponent>(ent.Owner);
        _stationAi.SetVisionEnabled((ent.Owner, vision), true);

        var whitelist = EnsureComp<StationAiWhitelistComponent>(ent.Owner);
        _stationAi.SetWhitelistEnabled((ent.Owner, whitelist), true);
    }

    private bool HasCameraAccess(EntityUid uid)
    {
        return TryComp(uid, out StationAiWhitelistComponent? whitelist) && whitelist.Enabled;
    }
}
