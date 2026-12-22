// #Cythisiax Edited - ported onto Wizden: TriggerSystem is now Content.Shared.Trigger.Systems, EMP is
// Content.Shared.Emp, PlayerSpawnCompleteEvent is Content.Shared.GameTicking, and the prototype ids are
// ProtoId/EntProtoId fields. The detonation now triggers the implant with the implanted body as the
// trigger user, because Wizden's GibOnTrigger (targetUser: true) gibs the trigger user.
using System.Linq;
using Content.Server.Administration.Logs;
using Content.Shared._ft14.Enclave;
using Content.Shared.Database;
using Content.Shared.Emp;
using Content.Shared.Forensics.Components; // #Cythisiax Added - fingerprint lock on the remote
using Content.Shared.GameTicking;
using Content.Shared.IdentityManagement;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Radio; // #Cythisiax Added - jammer check goes through RadioSendAttemptEvent
using Content.Shared.Radio.Components; // #Cythisiax Added
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Content.Shared.Trigger.Systems;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Enclave;

/// <summary>
/// Implants Enclave personnel and services the Enclave remote detonator UI.
/// The implant grants no action and can only be set off by the detonator.
/// </summary>
public sealed partial class EnclaveMicroBombSystem : EntitySystem
{
    private static readonly ProtoId<DepartmentPrototype> EnclaveDepartmentId = "Enclave";
    private static readonly EntProtoId ImplantPrototypeId = "EnclaveMicroBombImplant";
    private static readonly ProtoId<RadioChannelPrototype> JamProbeChannel = "Common"; // #Cythisiax Added - channel used to ask the jammers whether they block a body

    private static readonly HashSet<string> ImplantExemptJobs =
    [
        "EnclaveCommander",
        "EnclaveReformer",
    ];

    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private SharedSubdermalImplantSystem _implants = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TriggerSystem _trigger = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);
        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<EnclaveMicroBombComponent, EmpPulseEvent>(OnEmpPulse);

        Subs.BuiEvents<EnclaveDetonatorComponent>(EnclaveDetonatorUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnDetonatorOpened);
            subs.Event<EnclaveDetonatorRefreshMessage>(OnDetonatorRefresh);
            subs.Event<EnclaveDetonatorActivateMessage>(OnDetonatorActivate);
        });
    }

    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        if (args.JobId == null ||
            ImplantExemptJobs.Contains(args.JobId) ||
            !_prototypes.Resolve(EnclaveDepartmentId, out var department))
        {
            return;
        }

        if (!department.Roles.Any(role => role.Id == args.JobId))
            return;

        Implant(args.Mob);
    }

    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead && TryGetImplant(args.Target, out _, out _))
            UpdateAllDetonators();
    }

    private void OnEmpPulse(Entity<EnclaveMicroBombComponent> ent, ref EmpPulseEvent args)
    {
        // EmpDisabledComponent is added by EmpSystem after this event and
        // expires automatically using the EMP pulse duration. Cancelling an
        // active countdown lets the EMP interrupt a pending detonation too.
        args.Affected = true;
        args.Disabled = true;
        ent.Comp.CountdownActive = false;

        // #Cythisiax Added - the draft says an EMP knocks it out for a flat 5 minutes
        var until = _timing.CurTime + ent.Comp.EmpDisableTime;
        if (until > ent.Comp.EmpDisabledUntil)
            ent.Comp.EmpDisabledUntil = until;
    }

    // #Cythisiax Added - true while an EMP has the charge knocked out
    private bool IsKnockedOut(EntityUid implant, EnclaveMicroBombComponent comp)
    {
        return comp.EmpDisabledUntil > _timing.CurTime || HasComp<EmpDisabledComponent>(implant);
    }

    // #Cythisiax Added - a running radio jammer near the body stops the remote signal reaching it.
    // Wizden's jammer range is [Access]-locked to JammerSystem, so ask it the same way a radio does.
    private bool IsJammed(EntityUid body)
    {
        if (!_prototypes.Resolve(JamProbeChannel, out var channel))
            return false;

        var ev = new RadioSendAttemptEvent(channel, body);
        RaiseLocalEvent(ref ev);
        return ev.Cancelled;
    }

    // #Cythisiax Added - the remote only works for the print it's locked to. A Commander or the General
    // locks it to themselves the first time they use it
    private bool CanUseDetonator(Entity<EnclaveDetonatorComponent> ent, EntityUid user)
    {
        var print = CompOrNull<FingerprintComponent>(user)?.Fingerprint;
        if (print != null && print == ent.Comp.BoundFingerprint)
            return true;

        if (print != null &&
            TryComp<MindContainerComponent>(user, out var mindContainer) &&
            mindContainer.Mind is { } mind &&
            _jobs.MindTryGetJob(mind, out var job) &&
            ImplantExemptJobs.Contains(job.ID))
        {
            ent.Comp.BoundFingerprint = print;
            return true;
        }

        _popup.PopupEntity(Loc.GetString("enclave-detonator-print-rejected"), user, user, PopupType.SmallCaution);
        return false;
    }

    private void OnDetonatorOpened(Entity<EnclaveDetonatorComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateDetonator(ent.Owner);
    }

    private void OnDetonatorRefresh(Entity<EnclaveDetonatorComponent> ent, ref EnclaveDetonatorRefreshMessage args)
    {
        UpdateDetonator(ent.Owner);
    }

    private void OnDetonatorActivate(Entity<EnclaveDetonatorComponent> ent, ref EnclaveDetonatorActivateMessage args)
    {
        if (!TryGetEntity(args.Target, out var target) ||
            !TryGetImplant(target.Value, out var implant, out _))
        {
            UpdateDetonator(ent.Owner);
            return;
        }

        // #Cythisiax Added - the remote is print locked
        if (!CanUseDetonator(ent, args.Actor))
            return;

        // #Cythisiax Edited - also uses the 5 minute knockout, and a jammer near the target blocks the signal
        if (TryComp<EnclaveMicroBombComponent>(implant, out var bombComp) && IsKnockedOut(implant, bombComp))
        {
            _popup.PopupEntity(Loc.GetString("enclave-detonator-no-signal"), args.Actor, args.Actor, PopupType.SmallCaution);
            UpdateDetonator(ent.Owner);
            return;
        }

        if (IsJammed(target.Value))
        {
            _popup.PopupEntity(Loc.GetString("enclave-detonator-jammed"), args.Actor, args.Actor, PopupType.SmallCaution);
            UpdateDetonator(ent.Owner);
            return;
        }

        if (TryComp<EnclaveMicroBombComponent>(implant, out var component))
            BeginCountdown(implant, component, args.Actor);

        UpdateAllDetonators();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<EnclaveMicroBombComponent, SubdermalImplantComponent>();
        while (query.MoveNext(out var uid, out var enclaveBomb, out var subdermal))
        {
            if (!enclaveBomb.CountdownActive)
                continue;

            if (subdermal.ImplantedEntity is not { } body || TerminatingOrDeleted(body))
            {
                enclaveBomb.CountdownActive = false;
                continue;
            }

            // #Cythisiax Added - walking into a jammer mid countdown cuts the signal and stops it
            if (IsJammed(body))
            {
                enclaveBomb.CountdownActive = false;
                _popup.PopupEntity(Loc.GetString("enclave-microbomb-signal-lost"), body, body);
                continue;
            }

            if (enclaveBomb.NextNumber > 0 && now >= enclaveBomb.NextAnnouncement)
            {
                _popup.PopupEntity(enclaveBomb.NextNumber.ToString(), body, PopupType.LargeCaution);
                _audio.PlayPvs(enclaveBomb.BeepSound, body);
                enclaveBomb.NextNumber--;
                enclaveBomb.NextAnnouncement += TimeSpan.FromSeconds(1);
            }

            if (now < enclaveBomb.DetonationTime)
                continue;

            enclaveBomb.CountdownActive = false;

            // #Cythisiax Edited - the user of the trigger is the implanted body: GibOnTrigger (targetUser)
            // gibs it, and the explosion still comes from the implant. The detonator holder is logged instead.
            if (enclaveBomb.Initiator is { } initiator)
            {
                _adminLog.Add(LogType.Explosion, LogImpact.Extreme,
                    $"{ToPrettyString(initiator):user} detonated the micro-bomb implant of {ToPrettyString(body):target}");
            }

            _trigger.Trigger(uid, body);
        }
    }

    private void BeginCountdown(EntityUid implant, EnclaveMicroBombComponent component, EntityUid? initiator)
    {
        if (component.CountdownActive ||
            !TryComp<SubdermalImplantComponent>(implant, out var subdermal) ||
            subdermal.ImplantedEntity is not { } body ||
            TerminatingOrDeleted(body))
        {
            return;
        }

        component.CountdownActive = true;
        component.NextNumber = 5;
        component.Initiator = initiator;

        // Give the breach warning a brief moment on screen before beginning a
        // true five-second numeric countdown.
        component.NextAnnouncement = _timing.CurTime + TimeSpan.FromSeconds(0.25);
        component.DetonationTime = component.NextAnnouncement + TimeSpan.FromSeconds(5);

        _popup.PopupEntity(
            Loc.GetString("enclave-microbomb-breach-warning"),
            body,
            PopupType.LargeCaution);
    }

    /// <summary>
    /// Adds a networked Enclave microbomb unless the target already has one.
    /// Used both for spawned Enclave jobs and accepted recruits.
    /// </summary>
    public void Implant(EntityUid target)
    {
        if (TryGetImplant(target, out _, out _))
            return;

        _implants.AddImplant(target, ImplantPrototypeId);
        UpdateAllDetonators();
    }

    // #Cythisiax Added - for the surgery that cuts the charge out
    /// <summary>Whether this body carries a charge.</summary>
    public bool HasCharge(EntityUid body)
    {
        return TryGetImplant(body, out _, out _);
    }

    /// <summary>False without a charge or while it can still be set off.</summary>
    public bool IsChargeKnockedOut(EntityUid body)
    {
        return TryGetImplant(body, out var implant, out var comp) && IsKnockedOut(implant, comp);
    }

    /// <summary>Destroys a knocked out charge.</summary>
    public bool TryRemoveCharge(EntityUid body)
    {
        if (!TryGetImplant(body, out var implant, out var comp) || !IsKnockedOut(implant, comp))
            return false;

        // It is a permanent implant, which refuses to be taken out any other way.
        Del(implant);
        UpdateAllDetonators();
        return true;
    }

    private bool TryGetImplant(
        EntityUid target,
        out EntityUid implant,
        out EnclaveMicroBombComponent component)
    {
        if (TerminatingOrDeleted(target))
        {
            implant = default;
            component = default!;
            return false;
        }

        var query = EntityQueryEnumerator<EnclaveMicroBombComponent, SubdermalImplantComponent>();
        while (query.MoveNext(out var uid, out var enclaveBomb, out var subdermal))
        {
            if (subdermal.ImplantedEntity != target)
                continue;

            implant = uid;
            component = enclaveBomb;
            return true;
        }

        implant = default;
        component = default!;
        return false;
    }

    private EnclaveDetonatorBoundUserInterfaceState BuildState()
    {
        var personnel = new List<EnclaveMicroBombEntry>();
        var listed = new HashSet<EntityUid>();
        var query = EntityQueryEnumerator<EnclaveMicroBombComponent, SubdermalImplantComponent>();

        while (query.MoveNext(out _, out _, out var subdermal))
        {
            // Misfits Tweak - the dead are listed rather than skipped. The detonation
            // path never cared about mob state, so hiding corpses here was the only
            // thing stopping an implant being blown post-mortem.
            if (subdermal.ImplantedEntity is not { } body ||
                TerminatingOrDeleted(body) ||
                !listed.Add(body))
            {
                continue;
            }

            var isDead = TryComp<MobStateComponent>(body, out var mobState) &&
                         mobState.CurrentState == MobState.Dead;

            personnel.Add(new EnclaveMicroBombEntry(
                GetNetEntity(body),
                Identity.Name(body, EntityManager),
                GetEnclaveRole(body),
                isDead));
        }

        return new EnclaveDetonatorBoundUserInterfaceState(personnel
            .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray());
    }

    private string GetEnclaveRole(EntityUid body)
    {
        if (!TryComp<MindContainerComponent>(body, out var mindContainer) || mindContainer.Mind is not { } mind)
            return Loc.GetString("enclave-detonator-role-unknown");

        if (HasComp<EnclaveRecruitMindComponent>(mind))
            return Loc.GetString("job-name-enclave-recruit");

        // #Cythisiax Edited - Wizden MindTryGetJob has a single prototype out parameter.
        if (_jobs.MindTryGetJob(mind, out var jobPrototype))
            return jobPrototype.LocalizedName;

        return Loc.GetString("enclave-detonator-role-unknown");
    }

    private void UpdateDetonator(EntityUid uid)
    {
        _ui.SetUiState(uid, EnclaveDetonatorUiKey.Key, BuildState());
    }

    private void UpdateAllDetonators()
    {
        var query = EntityQueryEnumerator<EnclaveDetonatorComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            UpdateDetonator(uid);
        }
    }

}
