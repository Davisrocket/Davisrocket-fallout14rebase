using Content.Shared.Temperature.Systems;
using Content.Server.Medical;
using Content.Server.Temperature.Components;
using Content.Shared._ft14.Medical.Cryogenics;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Medical.Cryogenics;
using Content.Shared.Medical.HealthAnalyzer;
using Content.Shared.MedicalScanner;
using Content.Shared.Temperature;
using Content.Shared.Temperature.Components;
using Content.Shared.UserInterface;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Medical.Cryogenics;

/// <summary>
/// Runs the reagent-coolant chamber of the Misfits cryo pod on top of the Wizden cryo pod.
/// The patient body is handled by the Wizden <see cref="CryoPodComponent"/> and the health readout uses the
/// Wizden health analyzer state. Medical is nubody only, so no body part targeting is read here.
/// </summary>
public sealed partial class MisfitsCryoPodSystem : EntitySystem
{
    [Dependency] private SharedSolutionContainerSystem _solutionContainerSystem = default!;
    [Dependency] private BloodstreamSystem _bloodstreamSystem = default!;
    [Dependency] private ReactiveSystem _reactiveSystem = default!;
    [Dependency] private ItemSlotsSystem _itemSlotsSystem = default!;
    [Dependency] private SharedTemperatureSystem _temperature = default!;
    [Dependency] private SharedUserInterfaceSystem _uiSystem = default!;
    [Dependency] private HealthAnalyzerSystem _healthAnalyzer = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private MetaDataSystem _metaDataSystem = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MisfitsCryoPodComponent, AfterActivatableUIOpenEvent>(OnActivateUI);
        SubscribeLocalEvent<MisfitsCryoPodComponent, EntRemovedFromContainerMessage>(OnEjected);
        SubscribeLocalEvent<MisfitsCryoPodComponent, MisfitsCryoPodDepositReagentMessage>(OnDeposit);
        SubscribeLocalEvent<MisfitsCryoPodComponent, MisfitsCryoPodSetTransferAmountMessage>(OnSetTransferAmount);
        SubscribeLocalEvent<MisfitsCryoPodComponent, EntInsertedIntoContainerMessage>(OnBeakerChanged);

        SubscribeLocalEvent<MisfitsCryoPodComponent, ActivatableUIOpenAttemptEvent>(
            OnActivateUIAttempt, after: new[] { typeof(SharedCryoPodSystem) }); // Fixed - Wizden's attempt handler is declared on SharedCryoPodSystem, ordering after the server subclass never matched
    }

    private void OnActivateUIAttempt(Entity<MisfitsCryoPodComponent> entity, ref ActivatableUIOpenAttemptEvent args)
    {
        if (!args.Cancelled || !TryComp<CryoPodComponent>(entity, out var cryoPod))
            return;

        var contained = cryoPod.BodyContainer.ContainedEntity;
        if (contained == args.User || !HasComp<ActiveCryoPodComponent>(entity))
            return;

        args.Uncancel();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _gameTiming.CurTime;
        var metaDataQuery = GetEntityQuery<MetaDataComponent>();
        var query = EntityQueryEnumerator<ActiveCryoPodComponent, MisfitsCryoPodComponent, CryoPodComponent>();

        while (query.MoveNext(out var uid, out _, out var misfits, out var cryoPod))
        {
            metaDataQuery.TryGetComponent(uid, out var metaData);
            if (curTime < misfits.NextUpdateTime + _metaDataSystem.GetPauseTime(uid, metaData))
                continue;
            misfits.NextUpdateTime = curTime + TimeSpan.FromSeconds(misfits.TransferTime);

            ProcessCycle(uid, misfits, cryoPod);
            PushState(uid, misfits, cryoPod);
        }
    }

    private void OnActivateUI(Entity<MisfitsCryoPodComponent> entity, ref AfterActivatableUIOpenEvent args)
    {
        if (TryComp<CryoPodComponent>(entity, out var cryoPod))
            PushState(entity.Owner, entity.Comp, cryoPod);
    }

    private void OnEjected(Entity<MisfitsCryoPodComponent> entity, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != CryoPodComponent.BodyContainerName)
            return;

        _uiSystem.CloseUi(entity.Owner, MisfitsCryoPodUiKey.Key);
    }

    private void OnBeakerChanged(Entity<MisfitsCryoPodComponent> entity, ref EntInsertedIntoContainerMessage args)
    {
        if (TryComp<CryoPodComponent>(entity, out var cryoPod))
            PushState(entity.Owner, entity.Comp, cryoPod);
    }

    private void OnDeposit(Entity<MisfitsCryoPodComponent> entity, ref MisfitsCryoPodDepositReagentMessage args)
    {
        var misfits = entity.Comp;

        var beaker = _itemSlotsSystem.GetItemOrNull(entity.Owner, misfits.BeakerSlotId);
        if (beaker is not { } beakerUid ||
            !_solutionContainerSystem.TryGetFitsInDispenser((beakerUid, null, null), out var beakerSoln, out var beakerSolution))
            return;

        if (!_solutionContainerSystem.ResolveSolution(entity.Owner, misfits.SolutionName, ref misfits.ChamberSolution, out var chamberSolution))
            return;

        var amount = FixedPoint2.Min(args.Amount, beakerSolution.GetTotalPrototypeQuantity(args.ReagentId));
        amount = FixedPoint2.Min(amount, chamberSolution.AvailableVolume);
        if (amount <= FixedPoint2.Zero)
            return;

        _solutionContainerSystem.RemoveReagent(beakerSoln.Value, args.ReagentId, amount);
        _solutionContainerSystem.TryAddReagent(misfits.ChamberSolution!.Value, args.ReagentId, amount, out _);

        if (TryComp<CryoPodComponent>(entity.Owner, out var cryoPod))
            PushState(entity.Owner, misfits, cryoPod);
    }

    private void OnSetTransferAmount(Entity<MisfitsCryoPodComponent> entity, ref MisfitsCryoPodSetTransferAmountMessage args)
    {
        var misfits = entity.Comp;
        misfits.TransferAmount = FixedPoint2.Clamp(args.Amount, misfits.MinTransferAmount, misfits.MaxTransferAmount);

        if (TryComp<CryoPodComponent>(entity.Owner, out var cryoPod))
            PushState(entity.Owner, misfits, cryoPod);
    }

    private void ProcessCycle(EntityUid uid, MisfitsCryoPodComponent misfits, CryoPodComponent cryoPod)
    {
        var patient = cryoPod.BodyContainer.ContainedEntity;
        if (patient is not { } patientUid)
            return;

        // #Cythisiax Fixed - fork parity: the chamber seals the patient off from the surrounding air. Wizden's pod holds its
        // own gas, this one has none, so without this the room air (at the pod's 15x conductance) warmed them straight back up.
        if (TryComp<InsideCryoPodComponent>(patientUid, out var inside))
            inside.ConductanceMod = 0f;

        if (!_solutionContainerSystem.ResolveSolution(uid, misfits.SolutionName, ref misfits.ChamberSolution, out var solution))
            return;

        var chamber = misfits.ChamberSolution!.Value;

        if (solution.Volume > FixedPoint2.Zero && TryComp<BloodstreamComponent>(patientUid, out var bloodstream))
        {
            var toInject = _solutionContainerSystem.SplitSolution(chamber, FixedPoint2.Min(misfits.TransferAmount, solution.Volume));
            if (toInject.Volume > FixedPoint2.Zero)
            {
                _bloodstreamSystem.TryAddToBloodstream((patientUid, bloodstream), toInject);
                _reactiveSystem.DoEntityReaction(patientUid, toInject, ReactionMethod.Injection);
            }
        }

        if (TryComp<TemperatureComponent>(patientUid, out var temperature))
        {
            var diff = temperature.Temperature - misfits.TargetTemperature;
            if (diff > 0.5f)
            {
                var coolantQ = solution.GetTotalPrototypeQuantity(misfits.CoolantReagent).Float();
                var fraction = MathF.Min(misfits.MaxCoolingFraction, misfits.BaseCoolingFraction + coolantQ * misfits.CoolingBoostPerUnit);
                var newTemp = MathF.Max(misfits.TargetTemperature, temperature.Temperature - diff * fraction);
                // Wizden has no absolute temperature setter, so move the patient to newTemp by the heat that takes.
                _temperature.ChangeHeat((patientUid, temperature), (newTemp - temperature.Temperature) * temperature.HeatCapacity, ignoreHeatResistance: true);
            }
        }
    }

    private void PushState(EntityUid uid, MisfitsCryoPodComponent misfits, CryoPodComponent cryoPod)
    {
        if (!_uiSystem.IsUiOpen(uid, MisfitsCryoPodUiKey.Key))
            return;

        var patient = cryoPod.BodyContainer.ContainedEntity;
        var patientTemp = 0f;
        if (patient is { } patientUid && TryComp<TemperatureComponent>(patientUid, out var temperature))
            patientTemp = temperature.Temperature;

        var healthScan = _healthAnalyzer.GetHealthAnalyzerUiState(patient, true);

        var patientReagents = Array.Empty<MisfitsCryoReagentReadout>();
        if (patient is { } patientForReagents &&
            TryComp<BloodstreamComponent>(patientForReagents, out var patientBloodstream) &&
            _solutionContainerSystem.TryGetSolution(patientForReagents, patientBloodstream.BloodSolutionName, out _, out var chemSolution))
        {
            // #Cythisiax Fixed - Wizden keeps blood and drugs in one solution; list only what is not the patient's own blood
            var drugs = new Solution();
            foreach (var (reagentId, quantity) in chemSolution.Contents)
            {
                var isBlood = false;
                foreach (var (bloodReagent, _) in patientBloodstream.BloodReferenceSolution.Contents)
                    isBlood |= bloodReagent.Prototype == reagentId.Prototype;

                if (!isBlood)
                    drugs.AddReagent(reagentId, quantity);
            }

            patientReagents = BuildReadouts(drugs);
        }

        FixedPoint2 chamberMaxVol = FixedPoint2.Zero;
        var chamberReagents = Array.Empty<MisfitsCryoReagentReadout>();
        if (_solutionContainerSystem.ResolveSolution(uid, misfits.SolutionName, ref misfits.ChamberSolution, out var chamberSolution))
        {
            chamberMaxVol = chamberSolution.MaxVolume;
            chamberReagents = BuildReadouts(chamberSolution);
        }

        var hasBeaker = false;
        var beakerName = string.Empty;
        FixedPoint2 beakerMaxVol = FixedPoint2.Zero;
        var beakerReagents = Array.Empty<MisfitsCryoReagentReadout>();

        var beaker = _itemSlotsSystem.GetItemOrNull(uid, misfits.BeakerSlotId);
        if (beaker is { } beakerUid &&
            _solutionContainerSystem.TryGetFitsInDispenser((beakerUid, null, null), out _, out var beakerSolution))
        {
            hasBeaker = true;
            beakerName = Name(beakerUid);
            beakerMaxVol = beakerSolution.MaxVolume;
            beakerReagents = BuildReadouts(beakerSolution);
        }

        var state = new MisfitsCryoPodBoundUserInterfaceState(
            healthScan,
            patientTemp,
            misfits.TargetTemperature,
            patientReagents,
            chamberMaxVol,
            chamberReagents,
            hasBeaker,
            beakerName,
            beakerMaxVol,
            beakerReagents,
            misfits.TransferAmount,
            misfits.MinTransferAmount,
            misfits.MaxTransferAmount);

        _uiSystem.SetUiState(uid, MisfitsCryoPodUiKey.Key, state);
    }

    private MisfitsCryoReagentReadout[] BuildReadouts(Solution solution)
    {
        var readouts = new MisfitsCryoReagentReadout[solution.Contents.Count];
        for (var i = 0; i < solution.Contents.Count; i++)
        {
            var (reagentId, quantity) = solution.Contents[i];
            var proto = _prototype.Index<ReagentPrototype>(reagentId.Prototype);
            readouts[i] = new MisfitsCryoReagentReadout(reagentId.Prototype, proto.LocalizedName, proto.SubstanceColor, quantity);
        }

        return readouts;
    }
}
