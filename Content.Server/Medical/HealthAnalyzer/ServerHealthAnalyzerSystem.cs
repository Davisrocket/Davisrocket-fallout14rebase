using Content.Server._ft14.Medical.Targeting; // #Cythisiax Added
using Content.Shared.Medical.HealthAnalyzer;
using Content.Shared.MedicalScanner;
using Content.Shared.Temperature.Components;

namespace Content.Server.Medical.HealthAnalyzer;

/// <inheritdoc/>
public sealed partial class ServerHealthAnalyzerSystem : HealthAnalyzerSystem
{
    [Dependency] private EntityQuery<TemperatureComponent> _temperatureQuery;
    [Dependency] private F14LimbDamageSystem _limbDamage = default!; // #Cythisiax Added

    public override HealthAnalyzerUiState GetHealthAnalyzerUiState(EntityUid? target, bool scanMode)
    {
        var state = base.GetHealthAnalyzerUiState(target, scanMode);

        if (_temperatureQuery.TryComp(target, out var temp))
            state.Temperature = temp.Temperature;

        // #Cythisiax Added - damage of each limb
        if (target is { } patient && !Deleted(patient))
            state.Limbs = _limbDamage.GetZoneDamage(patient);

        return state;
    }
}
