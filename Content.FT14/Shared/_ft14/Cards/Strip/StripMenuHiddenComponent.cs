// #Cythisiax Added - ported from fork Content.Shared/Strip/Components/StripMenuHiddenComponent.cs (marker for card CardBase)
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Cards.Strip;

/// <summary>
///     An item with this component is always hidden in the strip menu, regardless of other circumstances.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class StripMenuHiddenComponent : Component;
