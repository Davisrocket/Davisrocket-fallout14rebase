// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using System.Linq;
using Content.Server.Chat.Systems;
using Content.Shared._ft14.CCVar;
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared.Body;
using Content.Shared.Buckle.Components;
using Content.Shared.Chat;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._ft14.Medical.Surgery;

/// <summary>
/// Runs operations: the start verb, the window and what it offers. Steps, tools, organs, limbs and contamination are in
/// the other parts of this class.
/// </summary>
public sealed partial class F14SurgerySystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private OrganRelationSystem _organTree = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    /// <summary>The body parts that can be operated on, head to toe.</summary>
    private static readonly ProtoId<OrganCategoryPrototype>[] ExternalParts =
    {
        "Head",
        "Torso",
        "ArmLeft",
        "ArmRight",
        "HandLeft",
        "HandRight",
        "LegLeft",
        "LegRight",
        "FootLeft",
        "FootRight",
    };

    private List<F14SurgeryPrototype>? _surgeries;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<F14SurgeryTargetComponent, MapInitEvent>(OnTargetMapInit);
        SubscribeLocalEvent<F14SurgeryTargetComponent, GetVerbsEvent<InteractionVerb>>(OnGetStartVerb);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);

        Subs.BuiEvents<F14SurgeryTargetComponent>(F14SurgeryUiKey.Key, subs =>
        {
            subs.Event<F14SurgeryStepChosenMessage>(OnStepChosen);
        });

        Subs.CVar(_cfg, F14SurgeryCVars.Enabled, OnEnabledChanged, true);

        InitializeSteps();
        InitializeTools();
        InitializeContamination();
    }

    private void OnTargetMapInit(Entity<F14SurgeryTargetComponent> ent, ref MapInitEvent args)
    {
        // Added here so no mob prototype has to declare the window.
        _ui.SetUi((ent.Owner, null), F14SurgeryUiKey.Key, new InterfaceData("F14SurgeryBui"));
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<F14SurgeryPrototype>())
            _surgeries = null;

        if (args.WasModified<EntityPrototype>() || args.WasModified<F14SurgeryToolProfilePrototype>())
            ClearToolCache();
    }

    private void OnEnabledChanged(bool enabled)
    {
        if (enabled)
            return;

        var query = EntityQueryEnumerator<F14SurgeryTargetComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            _ui.CloseUi((uid, null), F14SurgeryUiKey.Key);
        }
    }

    private void OnGetStartVerb(Entity<F14SurgeryTargetComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!_cfg.GetCVar(F14SurgeryCVars.Enabled)
            || !args.CanInteract
            || !args.CanAccess
            || args.Using is not { } used
            || !IsAnyTool(used))
            return;

        var user = args.User;
        var target = ent.Owner;

        args.Verbs.Add(new InteractionVerb
        {
            Act = () => AttemptStartSurgery(user, target),
            Icon = new SpriteSpecifier.Rsi(new ResPath("/Textures/Objects/Specific/Medical/Surgery/scalpel.rsi"), "scalpel"),
            Text = Loc.GetString("f14-surgery-verb-text"),
            Message = Loc.GetString("f14-surgery-verb-message"),
            DoContactInteraction = true,
        });
    }

    private void AttemptStartSurgery(EntityUid user, EntityUid target)
    {
        if (!_cfg.GetCVar(F14SurgeryCVars.Enabled) || !IsLyingDown(target, user))
            return;

        if (!TryComp<F14SurgeryTargetComponent>(target, out var surgeryTarget) || !surgeryTarget.CanOperate)
        {
            _popup.PopupEntity(Loc.GetString("f14-surgery-popup-cannot-operate"), user, user);
            return;
        }

        if (user == target && !_cfg.GetCVar(F14SurgeryCVars.SelfSurgery))
        {
            _popup.PopupEntity(Loc.GetString("f14-surgery-popup-self"), user, user);
            return;
        }

        if (user != target)
        {
            _chat.TrySendInGameICMessage(user,
                Loc.GetString("misfits-chat-surgery-start", ("target", Identity.Entity(target, EntityManager))),
                InGameICChatType.Emote,
                ChatTransmitRange.Normal,
                ignoreActionBlocker: true);
            _chat.TrySendInGameICMessage(target,
                Loc.GetString("misfits-chat-surgery-victim", ("user", Identity.Entity(user, EntityManager))),
                InGameICChatType.Emote,
                ChatTransmitRange.Normal,
                ignoreActionBlocker: true);
        }

        _ui.OpenUi((target, null), F14SurgeryUiKey.Key, user);
        RefreshUI(target);
    }

    /// <summary>Knocked down, or buckled to something that lays them flat. Tells the surgeon if not.</summary>
    private bool IsLyingDown(EntityUid body, EntityUid user)
    {
        if (_standing.IsDown(body))
            return true;

        if (TryComp<BuckleComponent>(body, out var buckle) && TryComp<StrapComponent>(buckle.BuckledTo, out var strap))
        {
            var rotation = strap.Rotation;
            if (rotation.GetCardinalDir() is Direction.West or Direction.East)
                return true;
        }

        _popup.PopupEntity(Loc.GetString("f14-surgery-popup-lying"), user, user);
        return false;
    }

    private void OnStepChosen(Entity<F14SurgeryTargetComponent> ent, ref F14SurgeryStepChosenMessage args)
    {
        if (!TryGetEntity(args.Part, out var part))
            return;

        TryDoStep(args.Actor, ent.Owner, part.Value, args.Surgery, args.Step);
    }

    private void RefreshUI(EntityUid body)
    {
        if (!_ui.IsUiOpen((body, null), F14SurgeryUiKey.Key))
            return;

        _ui.SetUiState((body, null), F14SurgeryUiKey.Key, BuildState(body));
    }

    /// <summary>What the window shows for this patient.</summary>
    public F14SurgeryBuiState BuildState(EntityUid body)
    {
        var surgeries = AllSurgeries();
        var organs = _body.EnumerateOrgans<OrganComponent>((body, null))
            .Where(organ => organ.Comp1.Category is { } category && ExternalParts.Contains(category))
            .OrderBy(organ => Array.IndexOf(ExternalParts, organ.Comp1.Category!.Value))
            .Select(organ => organ.Owner)
            .ToList();

        var parts = new List<F14SurgeryPartEntry>();
        foreach (var part in organs)
        {
            var listed = surgeries.Where(surgery => IsSurgeryValid(body, part, surgery)).ToHashSet();
            if (listed.Count == 0)
                continue;

            var shown = new HashSet<F14SurgeryPrototype>(listed);
            foreach (var surgery in listed)
            {
                if (TryGetChain(surgery, out var chain))
                    shown.UnionWith(chain);
            }

            var options = shown
                .OrderBy(surgery => surgery.Priority)
                .ThenBy(surgery => Loc.GetString(surgery.Name), StringComparer.CurrentCulture)
                .Select(surgery => BuildOption(body, part, surgery, listed.Contains(surgery)))
                .ToList();

            parts.Add(new F14SurgeryPartEntry(GetNetEntity(part), Name(part), options));
        }

        return new F14SurgeryBuiState(parts);
    }

    private F14SurgeryOption BuildOption(EntityUid body, EntityUid part, F14SurgeryPrototype surgery, bool listed)
    {
        var next = 0;
        while (next < surgery.Steps.Count
               && _proto.TryIndex(surgery.Steps[next], out var step)
               && IsStepComplete(body, part, surgery, step))
        {
            next++;
        }

        return new F14SurgeryOption(surgery.ID, next, IsRequirementMet(body, part, surgery), listed);
    }

    /// <summary>Whether this surgery is on offer for this part of this body, going by its conditions.</summary>
    public bool IsSurgeryValid(EntityUid body, EntityUid part, F14SurgeryPrototype surgery)
    {
        if (!TryComp<OrganComponent>(part, out var organ)
            || organ.Body != body
            || organ.Category is not { } category
            || !ExternalParts.Contains(category))
            return false;

        if (surgery.Parts != null && !surgery.Parts.Contains(category)
            || surgery.ExcludedParts.Contains(category)
            || !TryGetChain(surgery, out _))
            return false;

        if (surgery.NeedsWounds && !IsWounded(body) && (GetMarks(part) & F14SurgeryMarks.Incision) == 0)
            return false;

        if (surgery.NeedsEnclaveCharge && !_microBomb.HasCharge(body))
            return false;

        if (!OrganConditionMet(body, part, surgery) || !LimbConditionMet(body, part, surgery))
            return false;

        return surgery.Lobotomized is not { } lobotomized || IsLobotomized(body) == lobotomized;
    }

    private bool IsWounded(EntityUid body)
    {
        return TryComp<DamageableComponent>(body, out var damageable)
               && _damageable.GetPositiveDamage((body, damageable)).GetTotal() > 0;
    }

    private List<F14SurgeryPrototype> AllSurgeries()
    {
        if (_surgeries != null)
            return _surgeries;

        _surgeries = _proto.EnumeratePrototypes<F14SurgeryPrototype>().OrderBy(surgery => surgery.ID).ToList();

        foreach (var surgery in _surgeries)
        {
            if (!TryGetChain(surgery, out _))
                Log.Error($"Surgery {surgery.ID} has a requirement loop or a missing requirement.");
        }

        return _surgeries;
    }

    /// <summary>
    /// The surgery and everything it requires, the one to do first in front. False on a loop or a missing prototype.
    /// </summary>
    private bool TryGetChain(F14SurgeryPrototype surgery, out List<F14SurgeryPrototype> chain)
    {
        chain = new List<F14SurgeryPrototype> { surgery };

        var current = surgery;
        while (current.Requirement is { } requirement)
        {
            if (!_proto.TryIndex(requirement, out var next) || chain.Contains(next))
                return false;

            chain.Add(next);
            current = next;
        }

        chain.Reverse();
        return true;
    }

    private bool IsRequirementMet(EntityUid body, EntityUid part, F14SurgeryPrototype surgery)
    {
        if (!TryGetChain(surgery, out var chain))
            return false;

        foreach (var required in chain)
        {
            if (required == surgery)
                break;

            foreach (var stepId in required.Steps)
            {
                if (!_proto.TryIndex(stepId, out var step) || !IsStepComplete(body, part, required, step))
                    return false;
            }
        }

        return true;
    }

    /// <summary>Everything before this step, requirements included, has been done.</summary>
    private bool PreviousStepsComplete(EntityUid body, EntityUid part, F14SurgeryPrototype surgery, ProtoId<F14SurgeryStepPrototype> stepId)
    {
        if (!TryGetChain(surgery, out var chain))
            return false;

        foreach (var current in chain)
        {
            foreach (var previousId in current.Steps)
            {
                if (previousId == stepId)
                    break;

                if (!_proto.TryIndex(previousId, out var previous) || !IsStepComplete(body, part, current, previous))
                    return false;
            }
        }

        return true;
    }
}
