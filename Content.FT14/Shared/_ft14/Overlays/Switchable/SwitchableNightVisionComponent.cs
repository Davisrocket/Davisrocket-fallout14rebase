// #Cythisiax Added - ported from fork Content.Shared/Overlays/Switchable/NightVisionComponent.cs
// Renamed from NightVisionComponent/ToggleNightVisionEvent: Wizden already registers Content.Shared.Overlays.NightVisionComponent (YAML `type: NightVision`).
using Content.Shared.Actions;
using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;
using Robust.Shared.Maths;

namespace Content.Shared._ft14.Overlays.Switchable;

[RegisterComponent, NetworkedComponent]
public sealed partial class SwitchableNightVisionComponent : SwitchableOverlayComponent
{
    public override string? ToggleAction { get; set; } = "ToggleSwitchableNightVision";

    public override Color Color { get; set; } = Color.FromHex("#98FB98");
}

public sealed partial class ToggleSwitchableNightVisionEvent : InstantActionEvent;
