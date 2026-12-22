// #Misfits Change - Currency wallet UI messages
using Content.Shared.Actions;

namespace Content.Shared._ft14.Currency;

/// <summary>
/// Action event raised when the player wants to open the currency wallet UI.
/// </summary>
public sealed partial class OpenCurrencyWalletEvent : InstantActionEvent
{
}

// #Cythisiax Removed - wallet state, withdraw, HUD open and deposit held messages are gone, the ATM handles all that now
