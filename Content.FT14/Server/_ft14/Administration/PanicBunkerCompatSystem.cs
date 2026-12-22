// #Cythisiax Added - maps the fork's game.panic_bunker.min_overall_hours onto Wizden's minutes CVar.
using Content.Shared.CCVar;
using Robust.Shared.Configuration;

namespace Content.Server._ft14.Administration;

public sealed partial class PanicBunkerCompatSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;

    public override void Initialize()
    {
        base.Initialize();
        // onValueChanged with invokeImmediately applies the startup value too.
        _cfg.OnValueChanged(CCVars.PanicBunkerMinOverallHours, OnHoursChanged, true);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _cfg.UnsubValueChanged(CCVars.PanicBunkerMinOverallHours, OnHoursChanged);
    }

    private void OnHoursChanged(int hours)
    {
        if (hours > 0)
            _cfg.SetCVar(CCVars.PanicBunkerMinOverallMinutes, hours * 60);
    }
}
