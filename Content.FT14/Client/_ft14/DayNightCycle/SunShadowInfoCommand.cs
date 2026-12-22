// #Cythisiax Added - client diagnostic command to inspect live sun shadow state and caster counts
using Robust.Shared.Console;

namespace Content.Client._ft14.DayNightCycle;

public sealed partial class SunShadowInfoCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _systems = default!;

    public string Command => "sunshadow_info";
    public string Description => "Prints live client sun shadow state, timing, direction and caster counts.";
    public string Help => "Usage sunshadow_info";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var sun = _systems.GetEntitySystem<SunStateSystem>();
        var state = sun.State;
        var overlay = sun.Overlay;
        var elevDeg = state.Elevation * (180f / MathF.PI);

        shell.WriteLine($"Enabled={sun.Enabled} StrengthScale={sun.StrengthScale:F2} TimeOverride={sun.TimeOverride:F3}");
        shell.WriteLine($"Active={state.Active} Map={state.Map} Cycle={sun.LastCycleTime:F4} ElevationDeg={elevDeg:F1}");
        shell.WriteLine($"Strength={state.Strength:F3} SunDir=({state.SunDir.X:F3}, {state.SunDir.Y:F3}) LenPerHeight={state.LenPerHeight:F2}");
        shell.WriteLine($"Occluders={overlay?.LastOccluderCount ?? 0} Casters={overlay?.LastCasterCount ?? 0} RoofRects={overlay?.LastRoofRectCount ?? 0}");
    }
}
