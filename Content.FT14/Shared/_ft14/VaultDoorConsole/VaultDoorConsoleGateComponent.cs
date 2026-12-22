// #Cythisiax Added - ported from fork Content.Shared/_Misfits/VaultDoorConsole/VaultDoorConsoleGateComponent.cs
// #Cythisiax Edited - raid fields (RaidActive, BypassRaidRequirement) and LockoutMessage restored; RaidRequest is live again.
using Robust.Shared.GameStates;

namespace Content.Shared._ft14.VaultDoorConsole;

/// <summary>
/// Marks a terminal that requires a Pip-Boy to open its UI, and (unless bypassed) an active raid on its faction.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VaultDoorConsoleGateComponent : Component
{
    // #Cythisiax Added - restored; set server-side each tick from RaidRequestSystem.IsFactionUnderActiveRaid
    [DataField, AutoNetworkedField]
    public bool RaidActive;

    // #Cythisiax Added - restored; admin bypass for the raid requirement
    [DataField, AutoNetworkedField]
    public bool BypassRaidRequirement;

    // #Cythisiax Added - restored; faction flavour for the "no raid on record" refusal, Vault-Tec wording by default
    [DataField]
    public string LockoutMessage = "SECURITY LOCKOUT: no active operation against this vault is on record.";
}
