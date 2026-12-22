// SPDX-License-Identifier: AGPL-3.0-or-later


namespace Content.Shared._ft14.Genetics.Abilities;

/// <summary>
/// Mutation component that increases mob's flat metabolism rate when active.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class MetabolismSpeedMutationComponent : Component
{
    [DataField(required: true)]
    public float Bonus;

    /// <summary>
    /// #Cythisiax Added - true while applied to a mob; Wizden pulls the rate through GetMetabolicMultiplierEvent.
    /// </summary>
    [ViewVariables]
    public bool Active;
}
