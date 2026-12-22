// #Cythisiax Added - ported from fork Content.Shared/Footprint/FootPrintComponent.cs
using Content.Shared.Chemistry.Components;
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Footprint;

/// <summary>
///     This is used for marking footsteps, handling footprint drawing.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FootPrintComponent : Component
{
    /// <summary>
    ///     Owner (with <see cref="FootPrintsComponent"/>) of a print (this component).
    /// </summary>
    [AutoNetworkedField]
    public EntityUid PrintOwner;

    [DataField]
    public string SolutionName = "step";

    [ViewVariables]
    public Entity<SolutionComponent>? Solution;
}
