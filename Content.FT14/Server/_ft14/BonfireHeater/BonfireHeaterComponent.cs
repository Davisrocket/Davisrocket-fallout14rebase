// #Cythisiax Added - ported from fork Content.Server/Temperature/Components/BonfireHeaterComponent.cs
using Content.Server.Temperature.Systems;

namespace Content.Server.Temperature.Components;

/// <summary>
/// Adds thermal energy to entities with <see cref="Content.Shared.Temperature.Components.TemperatureComponent"/> placed on it.
/// </summary>
[RegisterComponent, Access(typeof(BonfireHeaterSystem))]
public sealed partial class BonfireHeaterComponent : Component
{
    [DataField("baseHeatMultiplier"), ViewVariables(VVAccess.ReadWrite)]
    public float BaseHeatMultiplier = 50;
}
