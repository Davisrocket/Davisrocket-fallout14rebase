// #Cythisiax Added - ported from fork F14Pending/Shared/_ft14/C27/MisfitsC27ArmorSystem.cs
// C-27 weapon gating (MisfitsC27WeaponComponent handlers) dropped for now: MisfitsC27WeaponComponent is not ported yet.
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory.Events;
using Content.Shared.Popups;

namespace Content.Shared._ft14.C27;

// #Misfits Add - Shared system that gates equipping of C-27 armor / helmet items: only entities
// whose HumanoidProfileComponent.Species == "C27" can put them on. Mirrors the pattern used
// by PowerArmorProficiencySystem so prediction cancels the equip animation immediately on the
// client side.
public sealed partial class MisfitsC27ArmorSystem : EntitySystem
{

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MisfitsC27ArmorComponent, BeingEquippedAttemptEvent>(OnEquipAttempt);
        // #Misfits Add - Present C-27 chassis as synthetic for identity purposes. Mirrors
        // SharedBorgSystem.OnTryGetIdentityShortInfo: when a C-27 is seen without ID, use the
        // entity name (e.g. "c-27 humanoid robot") instead of the default "old person" fallback.
        SubscribeLocalEvent<TryGetIdentityShortInfoEvent>(OnTryGetIdentityShortInfo);
    }

    private void OnTryGetIdentityShortInfo(TryGetIdentityShortInfoEvent args)
    {
        if (args.Handled)
            return;

        if (!TryComp<HumanoidProfileComponent>(args.Target, out var humanoid))
            return;

        if (!IsC27Species(humanoid.Species))
            return;

        args.Title = Name(args.Target).Trim();
        args.Handled = true;
    }

    private void OnEquipAttempt(Entity<MisfitsC27ArmorComponent> item, ref BeingEquippedAttemptEvent args)
    {
        // Trophy / admin-spawned variants: skip the gate entirely.
        if (!item.Comp.RequiresC27Species)
            return;

        // Non-humanoids (e.g. animal spawns, dummies) trivially can't wear C-27 armor.
        if (!TryComp<HumanoidProfileComponent>(args.EquipTarget, out var humanoid))
        {
            args.Reason = "c27-armor-species-required";
            args.Cancel();
            return;
        }

        // Species ProtoId compares case-sensitively as a string.
        if (IsC27Species(humanoid.Species) &&
            (item.Comp.AllowedSpecies == null || item.Comp.AllowedSpecies.Contains(humanoid.Species)))
            return;

        args.Reason = "c27-armor-species-required";
        args.Cancel();
    }

    private static bool IsC27Species(string species)
    {
        return species == "C27"
            || species == "C27NCR"
            || species == "C27BoS"
            // #Cythisiax Removed - Z.A.X. not wanted: || species == "C27ZAX"
            || species == "C27Integrator" // #Misfits Add - Integrator chassis configuration
            || species == "C27Assault" // #Misfits Add - Assault chassis configuration
            || species == "C27Recon"; // #Misfits Add - Recon chassis configuration
    }
}
