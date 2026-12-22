// #Misfits Add - Core shared grab stage logic layered on top of the existing pull system
using Content.Shared._ft14.MartialArts;
using Content.Shared.CombatMode;
using Content.Shared.Damage.Systems;
using Content.Shared.Hands;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Pulling.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Physics.Components;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared._ft14.Grab;

/// <summary>
/// Handles grab stage escalation on top of the pull system.
/// Grabs are initiated when a puller attacks their pulled target while in combat mode.
/// Grabs escalate from Soft → Hard → Suffocate and apply increasing
/// movement penalties and disable the grabbed entity's actions.
/// </summary>
public sealed partial class GrabIntentSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private MovementSpeedModifierSystem _speedMod = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedCombatModeSystem _combatMode = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SharedVirtualItemSystem _virtualItem = default!;

    // #Cythisiax Added - Wizden has no ContestsSystem, 71 kg was the fork's average body mass
    private const float AverageMass = 71f;

    // grab stage bookkeeping deletes its own virtual items, the delete event must not lower the stage again
    private bool _clearingVirtualItems;

    public override void Initialize()
    {
        base.Initialize();

        // Listen for grab attempts raised by the melee system when puller attacks their pull target
        SubscribeLocalEvent<GrabbableComponent, GrabAttemptEvent>(OnGrabAttempt);

        // When the pull stops (puller releases or pull breaks), clear grab state
        SubscribeLocalEvent<PullableComponent, PullStoppedMessage>(OnPullStopped);

        // #Cythisiax Added - the grabbed entity moving tries to break free, Hard and Suffocate holds can refuse
        SubscribeLocalEvent<GrabbableComponent, AttemptStopPullingEvent>(OnAttemptStopPulling);

        // Virtual item shutdown means the grab hold item was dropped → lower grab stage
        SubscribeLocalEvent<GrabIntentComponent, VirtualItemDeletedEvent>(OnVirtualItemDeleted);

        // Puller moving speed refresh hook
        SubscribeLocalEvent<GrabIntentComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshMoveSpeed);
    }

    /// <summary>
    /// Current grab stage of <paramref name="puller"/> on <paramref name="target"/>, No when they are not holding them.
    /// </summary>
    public GrabStage GetGrabStage(EntityUid puller, EntityUid target)
    {
        if (!TryComp<GrabIntentComponent>(puller, out var grabComp)
            || _pulling.GetPulling(puller) != target)
            return GrabStage.No;

        return grabComp.GrabStage;
    }

    // ---- Primary grab escalation ----

    /// <summary>
    /// Attempts to escalate the grab on the target. Called when the puller attacks the entity they are pulling.
    /// </summary>
    private void OnGrabAttempt(EntityUid uid, GrabbableComponent grabbable, ref GrabAttemptEvent args)
    {
        var puller = args.Puller;

        // Must be in combat mode to escalate the grab
        if (!_combatMode.IsInCombatMode(puller))
            return;

        // Must actually be pulling this entity
        if (!TryComp<PullerComponent>(puller, out var pullerComp) || pullerComp.Pulling != uid)
            return;

        // Ensure puller has a GrabIntentComponent, a fresh one starts at stage No
        var grabComp = EnsureComp<GrabIntentComponent>(puller);

        var result = TryGrab(puller, grabComp, uid, grabbable);
        if (result == GrabAttemptResult.Succeeded)
        {
            // Signal the melee system to NOT do a normal light attack
            args.Cancel();
        }
    }

    /// <summary>
    /// Core grab logic. Escalates the grab stage or applies suffocate-stage stamina damage instead.
    /// </summary>
    public GrabAttemptResult TryGrab(EntityUid puller, GrabIntentComponent grabComp, EntityUid target, GrabbableComponent? grabbable = null)
    {
        if (!Resolve(target, ref grabbable, false))
            return GrabAttemptResult.Failed;

        var now = _timing.CurTime;

        if (grabComp.NextStageChange > now)
            return GrabAttemptResult.OnCooldown;

        grabComp.NextStageChange = now + grabComp.StageChangeCooldown;

        // At Suffocate, deal stamina damage instead of escalating further
        if (grabComp.GrabStage == GrabStage.Suffocate)
        {
            _stamina.TakeStaminaDamage(target, grabComp.SuffocateGrabStaminaDamage, source: puller);
            _audio.PlayPredicted(grabComp.SuffocateSound, puller, puller);
            Dirty(puller, grabComp);
            return GrabAttemptResult.Succeeded;
        }

        // Calculate next stage
        var newStage = (GrabStage) ((int) grabComp.GrabStage + 1);

        // Allow martial arts to override starting stage (e.g. skip straight to Hard)
        var overrideEv = new CheckGrabOverridesEvent(puller, target, newStage);
        RaiseLocalEvent(target, ref overrideEv);
        if (overrideEv.OverrideStage.HasValue)
            newStage = overrideEv.OverrideStage.Value;

        TrySetGrabStages(puller, grabComp, target, grabbable, newStage);

        return GrabAttemptResult.Succeeded;
    }

    /// <summary>
    /// Sets grab stage on both puller and pulled, applies speed modifiers and virtual items.
    /// Also raises ComboAttackPerformedEvent(Grab) for the martial arts combo engine.
    /// </summary>
    public void TrySetGrabStages(EntityUid puller, GrabIntentComponent grabComp, EntityUid target, GrabbableComponent grabbable, GrabStage newStage)
    {
        var oldStage = grabComp.GrabStage;

        grabComp.GrabStage = newStage;
        grabbable.GrabStage = newStage;

        // Update escape chance for the grabbed entity
        if (grabComp.EscapeChances.TryGetValue(newStage, out var baseEscape))
        {
            // Modify by mass ratio: heavier target escapes easier
            var massRatio = GetMassRatio(target);
            grabbable.GrabEscapeChance = Math.Clamp(baseEscape * massRatio, 0.05f, 1f);
        }

        Dirty(puller, grabComp);
        Dirty(target, grabbable);

        // Apply/refresh speed modifiers on puller
        _speedMod.RefreshMovementSpeedModifiers(puller);

        // Manage virtual items (spawned at Suffocate to occupy puller hands)
        UpdateVirtualItems(puller, grabComp, target, newStage);

        // Play grab audio
        _audio.PlayPredicted(grabComp.GrabSound, puller, puller);

        var stageChangedEv = new GrabStageChangedEvent(puller, target, oldStage, newStage);
        RaiseLocalEvent(puller, stageChangedEv);

        // Raise combo event so martial arts engine can process Grab-type input
        if (HasComp<CanPerformComboComponent>(puller))
        {
            RaiseLocalEvent(puller, new MisfitsComboAttackPerformedEvent(puller, target, puller, MisfitsComboAttackType.Grab));
        }
    }

    /// <summary>
    /// Target body mass against an average human, stand-in for the fork's MassContest.
    /// </summary>
    private float GetMassRatio(EntityUid target)
    {
        if (!TryComp<PhysicsComponent>(target, out var physics) || physics.FixturesMass <= 0f)
            return 1f;

        return Math.Clamp(physics.FixturesMass / AverageMass, 0.25f, 2f);
    }

    /// <summary>
    /// Handles refresh speed modifier event — applies grab speed penalty to the puller.
    /// </summary>
    private void OnRefreshMoveSpeed(EntityUid uid, GrabIntentComponent comp, RefreshMovementSpeedModifiersEvent args)
    {
        if (comp.GrabStage == GrabStage.No)
            return;

        if (comp.GrabberSpeedModifiers.TryGetValue(comp.GrabStage, out var mod))
            args.ModifySpeed(mod, mod);
    }

    // ---- Grab release ----

    /// <summary>
    /// Lowers the grab stage by one. Called when the puller drops out of combat mode with a grabbed entity.
    /// </summary>
    public void TryLowerGrabStage(EntityUid puller, GrabIntentComponent grabComp, EntityUid target)
    {
        if (!TryComp<GrabbableComponent>(target, out var grabbable))
            return;

        if (grabComp.GrabStage == GrabStage.No)
            return;

        var newStage = (GrabStage) Math.Max(0, (int) grabComp.GrabStage - 1);
        TrySetGrabStages(puller, grabComp, target, grabbable, newStage);
    }

    /// <summary>
    /// Force-sets the grab stage to a specific value, bypassing cooldowns.
    /// Used by martial arts combo effects (e.g. ShadowStrike instant neck grab).
    /// Silently returns if the puller is not currently grabbing the target.
    /// </summary>
    public void TryForceGrabStage(EntityUid puller, EntityUid target, GrabStage stage)
    {
        if (!TryComp<GrabIntentComponent>(puller, out var grabComp))
            return;

        if (!TryComp<GrabbableComponent>(target, out var grabbable))
            return;

        // Only applies if this puller is currently grabbing this target
        if (!TryComp<PullableComponent>(target, out var pullable) || pullable.Puller != puller)
            return;

        TrySetGrabStages(puller, grabComp, target, grabbable, stage);
    }

    /// <summary>
    /// Fully releases the grab, returning both entities to GrabStage.No.
    /// </summary>
    public void ReleaseGrab(EntityUid puller, GrabIntentComponent grabComp, EntityUid target)
    {
        if (grabComp.GrabStage == GrabStage.No)
        {
            RemCompDeferred<GrabIntentComponent>(puller);
            return;
        }

        if (!TryComp<GrabbableComponent>(target, out var grabbable))
        {
            RemCompDeferred<GrabIntentComponent>(puller);
            return;
        }

        var wasStage = grabComp.GrabStage;
        grabComp.GrabStage = GrabStage.No;
        grabbable.GrabStage = GrabStage.No;

        Dirty(puller, grabComp);
        Dirty(target, grabbable);

        // Remove virtual items
        ClearVirtualItems(puller, grabComp);

        _speedMod.RefreshMovementSpeedModifiers(puller);

        var ev = new GrabReleasedEvent(puller, target, wasStage);
        RaiseLocalEvent(puller, ev);
        RaiseLocalEvent(target, ev);

        RemCompDeferred<GrabIntentComponent>(puller);
    }

    // ---- Pull stopped ----

    /// <summary>
    /// When the pull relationship ends (any reason), clear grab state.
    /// </summary>
    private void OnPullStopped(EntityUid uid, PullableComponent pullable, PullStoppedMessage args)
    {
        // #Cythisiax Edited - Wizden raises the message on both ends, only the pulled side releases
        if (uid != args.PulledUid)
            return;

        var puller = args.PullerUid;
        if (!TryComp<GrabIntentComponent>(puller, out var grabComp))
            return;

        ReleaseGrab(puller, grabComp, uid);
    }

    // ---- Virtual item management ----

    private void UpdateVirtualItems(EntityUid puller, GrabIntentComponent grabComp, EntityUid target, GrabStage newStage)
    {
        // #Cythisiax Edited - virtual items spawn on the server only, the client would predict entities it cannot own
        if (_net.IsClient)
            return;

        var newCount = grabComp.GrabVirtualItemStageCount.GetValueOrDefault(newStage, 0);
        var currentCount = grabComp.SpawnedVirtualItems.Count;

        // Spawn more virtual items if needed
        while (currentCount < newCount)
        {
            if (_virtualItem.TrySpawnVirtualItemInHand(target, puller, out var virtItem))
            {
                grabComp.SpawnedVirtualItems.Add(virtItem.Value);
                currentCount++;
            }
            else
            {
                break; // No free hands
            }
        }

        // Remove virtual items if stage lowered
        _clearingVirtualItems = true;
        try
        {
            while (grabComp.SpawnedVirtualItems.Count > newCount)
            {
                var last = grabComp.SpawnedVirtualItems[^1];
                grabComp.SpawnedVirtualItems.RemoveAt(grabComp.SpawnedVirtualItems.Count - 1);
                if (TryComp<VirtualItemComponent>(last, out var lastVirt))
                    _virtualItem.DeleteVirtualItem((last, lastVirt), puller);
            }
        }
        finally
        {
            _clearingVirtualItems = false;
        }
    }

    private void ClearVirtualItems(EntityUid puller, GrabIntentComponent grabComp)
    {
        _clearingVirtualItems = true;
        try
        {
            foreach (var vi in grabComp.SpawnedVirtualItems)
            {
                if (TryComp<VirtualItemComponent>(vi, out var virtComp))
                    _virtualItem.DeleteVirtualItem((vi, virtComp), puller);
            }
        }
        finally
        {
            _clearingVirtualItems = false;
        }

        grabComp.SpawnedVirtualItems.Clear();
    }

    /// <summary>
    /// When a virtual item holding the grab is deleted by something else (hand lost, item forced out), lower the grab stage.
    /// Fired via VirtualItemDeletedEvent raised by DeleteVirtualItem on the user (puller) entity.
    /// </summary>
    private void OnVirtualItemDeleted(EntityUid uid, GrabIntentComponent grabComp, VirtualItemDeletedEvent args)
    {
        // our own cleanup
        if (_clearingVirtualItems || _net.IsClient)
            return;

        // only the virtual item for the entity we are actually holding counts
        if (!TryComp<PullerComponent>(uid, out var pullerComp)
            || pullerComp.Pulling == null
            || pullerComp.Pulling.Value != args.BlockingEntity)
            return;

        // the stage only needs a virtual item while it requires one
        var required = grabComp.GrabVirtualItemStageCount.GetValueOrDefault(grabComp.GrabStage, 0);
        if (required <= 0 || grabComp.SpawnedVirtualItems.Count == 0)
            return;

        // The event fires before the item is queued for deletion, so forget the first one that is on its way out
        for (var i = 0; i < grabComp.SpawnedVirtualItems.Count; i++)
        {
            var vi = grabComp.SpawnedVirtualItems[i];
            if (!TryComp<VirtualItemComponent>(vi, out var virt) || virt.BlockingEntity != args.BlockingEntity)
                continue;

            grabComp.SpawnedVirtualItems.RemoveAt(i);
            break;
        }

        TryLowerGrabStage(uid, grabComp, pullerComp.Pulling.Value);
    }

    // ---- Grabbed entity escape ----

    /// <summary>
    /// The grabbed entity moving tries to break the pull. Soft holds always let go, Hard and Suffocate roll for it.
    /// </summary>
    private void OnAttemptStopPulling(EntityUid uid, GrabbableComponent grabbable, ref AttemptStopPullingEvent args)
    {
        // only the grabbed entity breaking free by itself is contested, the puller letting go always works
        if (args.User != uid || grabbable.GrabStage == GrabStage.No)
            return;

        var result = TryEscape(uid, grabbable);
        if (result == GrabResistResult.Succeeded)
            return;

        args.Cancelled = true;

        if (result == GrabResistResult.Failed && _net.IsServer)
            _popup.PopupEntity(Loc.GetString("grab-escape-failed", ("target", uid)), uid, uid);
    }

    /// <summary>
    /// Attempt by the grabbed entity to break free. Called when they try to move at Hard/Suffocate.
    /// </summary>
    public GrabResistResult TryEscape(EntityUid grabbed, GrabbableComponent grabbable)
    {
        var now = _timing.CurTime;

        if (grabbable.NextEscapeAttempt > now)
            return GrabResistResult.TooSoon;

        grabbable.NextEscapeAttempt = now + grabbable.EscapeAttemptCooldown;
        Dirty(grabbed, grabbable);

        // Soft grab: always escape (movement breaks the pull entirely)
        if (grabbable.GrabStage == GrabStage.Soft)
            return GrabResistResult.Succeeded;

        // Seeded RNG for prediction: use entity net ID + current tick
        var seed = (int) (now.Ticks % int.MaxValue) ^ GetNetEntity(grabbed).Id;
        var rng = new System.Random(seed);
        var roll = (float) rng.NextDouble();

        if (roll <= grabbable.GrabEscapeChance * grabbable.EscapeAttemptModifier)
            return GrabResistResult.Succeeded;

        return GrabResistResult.Failed;
    }
}
