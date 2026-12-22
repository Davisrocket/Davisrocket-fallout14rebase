using Content.Server._ft14.CombatMode;
using Content.Shared.CombatMode;

namespace Content.Server.CombatMode;

public sealed partial class CombatModeSystem
{
    /// <summary>
    /// Also raises <see cref="CombatModeActivatedEvent"/> when combat mode turns on, for the ping sound and Assaultrons.
    /// </summary>
    public override void SetInCombatMode(EntityUid entity, bool value, CombatModeComponent? component = null)
    {
        if (!Resolve(entity, ref component))
            return;

        var wasActive = component.IsInCombatMode;
        base.SetInCombatMode(entity, value, component);

        if (value && !wasActive)
            RaiseLocalEvent(entity, new CombatModeActivatedEvent());
    }
}
