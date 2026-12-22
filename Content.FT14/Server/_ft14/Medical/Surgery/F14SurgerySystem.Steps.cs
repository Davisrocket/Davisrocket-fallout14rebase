// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared._ft14.CCVar;
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared._ft14.Special;
using Content.Shared.Body;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Medical.Surgery;

/// <summary>Raised on the surgeon every time a surgery step is carried out.</summary>
[ByRefEvent]
public readonly record struct F14SurgeryStepDoneEvent(
    EntityUid User,
    EntityUid Body,
    EntityUid Part,
    ProtoId<F14SurgeryPrototype> Surgery,
    ProtoId<F14SurgeryStepPrototype> Step);

public sealed partial class F14SurgerySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private RotateToFaceSystem _rotateToFace = default!;
    [Dependency] private SharedSpecialSystem _special = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private static readonly ProtoId<DamageTypePrototype> UncleanDamageType = "Poison";
    private const int UncleanDamage = 5;
    private const string ScreamEmote = "Scream";

    private void InitializeSteps()
    {
        SubscribeLocalEvent<F14SurgeryTargetComponent, F14SurgeryDoAfterEvent>(OnStepDoAfter);
    }

    /// <summary>Starts a surgery step, if it can be done right now.</summary>
    public bool TryDoStep(
        EntityUid user,
        EntityUid body,
        EntityUid part,
        ProtoId<F14SurgeryPrototype> surgery,
        ProtoId<F14SurgeryStepPrototype> step)
    {
        if (!CanRunStep(user, body, part, surgery, step, out var surgeryProto, out var stepProto)
            || !CanPerformStep(user, body, part, surgeryProto, stepProto, true, out var tool, out var speed))
            return false;

        if (tool is { } held && stepProto.Tool is { } kind)
        {
            if (kind is not (F14SurgeryToolKind.Organ or F14SurgeryToolKind.Limb) && !IsToolReady(held, user))
                return false;
        }

        speed *= _special.GetIntelligenceMedicalActionSpeed(user);
        var duration = stepProto.Duration / MathF.Max(speed, 0.01f);

        var ev = new F14SurgeryDoAfterEvent
        {
            Part = GetNetEntity(part),
            Surgery = surgery,
            Step = step,
        };

        var doAfter = new DoAfterArgs(EntityManager, user, TimeSpan.FromSeconds(duration), ev, body, body)
        {
            BreakOnMove = true,
            CancelDuplicate = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
            NeedHand = true,
            BreakOnHandChange = true,
        };

        _rotateToFace.TryFaceCoordinates(user, _transform.GetMapCoordinates(body).Position);

        if (!_doAfter.TryStartDoAfter(doAfter))
            return false;

        if (tool is { } used)
        {
            GetToolSounds(used, out var startSound, out _);
            if (startSound != null)
                _audio.PlayPvs(startSound, used);
        }

        _popup.PopupEntity(Loc.GetString(stepProto.Popup,
                ("user", Identity.Entity(user, EntityManager)),
                ("target", Identity.Entity(body, EntityManager)),
                ("part", part)),
            user);
        return true;
    }

    /// <summary>Every check that has to hold both when a step starts and when it finishes.</summary>
    private bool CanRunStep(
        EntityUid user,
        EntityUid body,
        EntityUid part,
        ProtoId<F14SurgeryPrototype> surgery,
        ProtoId<F14SurgeryStepPrototype> step,
        out F14SurgeryPrototype surgeryProto,
        out F14SurgeryStepPrototype stepProto)
    {
        surgeryProto = default!;
        stepProto = default!;

        if (!_cfg.GetCVar(F14SurgeryCVars.Enabled)
            || !TryComp<F14SurgeryTargetComponent>(body, out var target)
            || !target.CanOperate
            || user == body && !_cfg.GetCVar(F14SurgeryCVars.SelfSurgery))
            return false;

        if (!_proto.TryIndex(surgery, out var foundSurgery)
            || !_proto.TryIndex(step, out var foundStep)
            || !foundSurgery.Steps.Contains(step)
            || !IsSurgeryValid(body, part, foundSurgery)
            || !IsLyingDown(body, user)
            || !PreviousStepsComplete(body, part, foundSurgery, step)
            || IsStepComplete(body, part, foundSurgery, foundStep))
            return false;

        surgeryProto = foundSurgery;
        stepProto = foundStep;
        return true;
    }

    /// <summary>Clothing out of the way and the right thing in hand.</summary>
    private bool CanPerformStep(
        EntityUid user,
        EntityUid body,
        EntityUid part,
        F14SurgeryPrototype surgery,
        F14SurgeryStepPrototype step,
        bool doPopup,
        out EntityUid? tool,
        out float speed)
    {
        tool = null;
        speed = 1f;

        var slots = GetCoveringSlots(part);
        if (slots != SlotFlags.NONE && _inventory.TryGetContainerSlotEnumerator(body, out var enumerator, slots))
        {
            while (enumerator.MoveNext(out var slot))
            {
                if (slot.ContainedEntity == null)
                    continue;

                if (doPopup)
                    _popup.PopupEntity(Loc.GetString("f14-surgery-popup-armor"), user, user, PopupType.SmallCaution);

                return false;
            }
        }

        if (step.Action == F14SurgeryAction.RemoveEnclaveCharge && !_microBomb.IsChargeKnockedOut(body))
        {
            // Said even when the step is about to finish: the knockout can run out under the knife.
            _popup.PopupEntity(Loc.GetString("enclave-charge-surgery-live"), user, user, PopupType.SmallCaution);
            return false;
        }

        if (step.Tool is not { } kind)
            return true;

        if (kind is F14SurgeryToolKind.Organ or F14SurgeryToolKind.Limb)
        {
            if (TryFindHeldPart(user, surgery, kind, out var item))
            {
                tool = item;
                return true;
            }
        }
        else
        {
            foreach (var held in _hands.EnumerateHeld((user, null)))
            {
                if (!TryGetToolSpeed(held, kind, out var toolSpeed))
                    continue;

                tool = held;
                speed = toolSpeed;
                return true;
            }
        }

        if (doPopup)
        {
            _popup.PopupEntity(Loc.GetString("f14-surgery-popup-missing-tool", ("tool", GetToolName(kind))),
                user,
                user,
                PopupType.SmallCaution);
        }

        return false;
    }

    private SlotFlags GetCoveringSlots(EntityUid part)
    {
        if (!TryComp<OrganComponent>(part, out var organ) || organ.Category is not { } category)
            return SlotFlags.NONE;

        return category.Id switch
        {
            "Head" => SlotFlags.HEAD,
            "Torso" or "ArmLeft" or "ArmRight" => SlotFlags.OUTERCLOTHING | SlotFlags.INNERCLOTHING,
            "HandLeft" or "HandRight" => SlotFlags.GLOVES,
            "LegLeft" or "LegRight" => SlotFlags.OUTERCLOTHING | SlotFlags.LEGS,
            "FootLeft" or "FootRight" => SlotFlags.FEET,
            _ => SlotFlags.NONE,
        };
    }

    private void OnStepDoAfter(Entity<F14SurgeryTargetComponent> ent, ref F14SurgeryDoAfterEvent args)
    {
        // The same event comes back on a repeat, so it is never marked handled.
        args.Repeat = false;

        if (args.Cancelled || !TryGetEntity(args.Part, out var partUid))
            return;

        var user = args.User;
        var body = ent.Owner;
        var part = partUid.Value;

        if (!CanRunStep(user, body, part, args.Surgery, args.Step, out var surgery, out var step)
            || !CanPerformStep(user, body, part, surgery, step, false, out var tool, out _))
            return;

        // Taken before anything moves in or out of the surgeon's hands.
        var held = new List<EntityUid>(_hands.EnumerateHeld((user, null)));

        EndSound(tool);
        ApplyMarks(part, step);

        // Cauterizing an incision shut also stops the bleeding.
        if ((step.Remove & F14SurgeryMarks.Incision) != 0)
            _bloodstream.TryModifyBleedAmount((body, null), -100f);

        DoAction(user, body, part, surgery, step);
        ApplyUncleanHands(user, body);
        ApplyContamination(user, body, held, step);

        if (step.Scream && !IsUnderAnesthesia(body))
            _chat.TryEmoteWithChat(body, ScreamEmote);

        var done = new F14SurgeryStepDoneEvent(user, body, part, args.Surgery, args.Step);
        RaiseLocalEvent(user, ref done);

        args.Repeat = step.Repeat && !IsStepComplete(body, part, surgery, step);
        RefreshUI(body);
    }

    private void EndSound(EntityUid? tool)
    {
        if (tool is not { } used)
            return;

        GetToolSounds(used, out _, out var endSound);
        if (endSound != null)
            _audio.PlayPvs(endSound, used);
    }

    private F14SurgeryMarks GetMarks(EntityUid part)
    {
        return TryComp<F14SurgeryPartComponent>(part, out var comp) ? comp.Marks : F14SurgeryMarks.None;
    }

    private void ApplyMarks(EntityUid part, F14SurgeryStepPrototype step)
    {
        if (TerminatingOrDeleted(part))
            return;

        if (step.Add != F14SurgeryMarks.None)
            EnsureComp<F14SurgeryPartComponent>(part).Marks |= step.Add;

        if (step.Remove != F14SurgeryMarks.None && TryComp<F14SurgeryPartComponent>(part, out var comp))
            comp.Marks &= ~step.Remove;
    }

    private void DoAction(
        EntityUid user,
        EntityUid body,
        EntityUid part,
        F14SurgeryPrototype surgery,
        F14SurgeryStepPrototype step)
    {
        switch (step.Action)
        {
            case F14SurgeryAction.None:
                break;
            case F14SurgeryAction.TendWounds:
                TendWounds(user, body, step);
                break;
            case F14SurgeryAction.RemoveLimb:
            case F14SurgeryAction.AttachLimb:
            case F14SurgeryAction.SealLimb:
                DoLimbAction(user, body, part, surgery, step);
                break;
            default:
                DoOrganAction(user, body, part, surgery, step);
                break;
        }
    }

    private void TendWounds(EntityUid user, EntityUid body, F14SurgeryStepPrototype step)
    {
        if (step.TendGroup is not { } group
            || !_proto.TryIndex(group, out var groupProto)
            || !TryComp<DamageableComponent>(body, out var damageable))
            return;

        var total = _damageable.GetPositiveDamage((body, damageable), group).GetTotal();
        if (total <= 0)
            return;

        var bonus = total * step.TendMultiplier;
        if (_mobState.IsDead(body))
            bonus *= 0.5f;

        var healing = step.TendDamage == null ? new DamageSpecifier() : new DamageSpecifier(step.TendDamage);
        foreach (var type in groupProto.DamageTypes)
        {
            healing.DamageDict[type] = healing.DamageDict.GetValueOrDefault(type) - bonus;
        }

        _damageable.TryChangeDamage(body, healing, ignoreResistances: true, origin: user);
    }

    /// <summary>Operating without gloves and a mask poisons the patient a little.</summary>
    private void ApplyUncleanHands(EntityUid user, EntityUid body)
    {
        if (HasComp<F14SurgerySanitizedComponent>(user)
            || _inventory.TryGetSlotEntity(user, "gloves", out _) && _inventory.TryGetSlotEntity(user, "mask", out _))
            return;

        var sepsis = new DamageSpecifier(_proto.Index(UncleanDamageType), UncleanDamage);
        _damageable.TryChangeDamage(body, sepsis, ignoreResistances: true, origin: user);
    }

    /// <summary>
    /// Done once the step's marks are all on (or off) the part and, if it does something else, that has happened too.
    /// </summary>
    public bool IsStepComplete(EntityUid body, EntityUid part, F14SurgeryPrototype surgery, F14SurgeryStepPrototype step)
    {
        var marks = GetMarks(part);
        if ((marks & step.Add) != step.Add || (marks & step.Remove) != F14SurgeryMarks.None)
            return false;

        switch (step.Action)
        {
            case F14SurgeryAction.None:
                return true;
            case F14SurgeryAction.TendWounds:
                return step.TendGroup is not { } group
                       || !TryComp<DamageableComponent>(body, out var damageable)
                       || _damageable.GetPositiveDamage((body, damageable), group).GetTotal() <= 0;
            case F14SurgeryAction.RemoveLimb:
            case F14SurgeryAction.AttachLimb:
            case F14SurgeryAction.SealLimb:
                return IsLimbActionDone(body, part, surgery, step);
            default:
                return IsOrganActionDone(body, part, surgery, step);
        }
    }
}
