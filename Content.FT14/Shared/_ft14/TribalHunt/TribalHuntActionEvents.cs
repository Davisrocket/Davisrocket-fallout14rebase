using Content.Shared.Actions;

namespace Content.Shared._ft14.TribalHunt;

/// <summary>
/// Raised when the tribal elder starts a new hunt contract.
/// </summary>
public sealed partial class PerformTribalStartHuntActionEvent : InstantActionEvent;

/// <summary>
/// Raised when a tribal participant starts a minor hunt.
/// </summary>
public sealed partial class PerformTribalStartMinorHuntActionEvent : InstantActionEvent;

// #Cythisiax Removed - the offer trophy action is gone, trophies go to the Tree of Life now

/// <summary>
/// Raised when a tribal participant toggles the hunt tracker GUI.
/// </summary>
public sealed partial class PerformTribalToggleHuntGuiActionEvent : InstantActionEvent;
