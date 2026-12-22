// #Cythisiax Added - moved out of Wizden's DamageOtherOnHitSystem.cs unchanged
using Content.Server.Administration.Logs;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Camera;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Effects;
using Content.Shared.Mobs.Components;
using Content.Shared.Throwing;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;

namespace Content.Server.Damage.Systems;

public sealed partial class DamageOtherOnHitSystem
{
    // #Cythisiax Added - fork throw stamina cost
    private void OnBeforeThrow(Entity<StaminaComponent> ent, ref BeforeThrowEvent args)
    {
        if (args.Cancelled || !TryComp<DamageOtherOnHitComponent>(args.ItemUid, out var damage) || damage.StaminaCost <= 0)
            return;

        if (ent.Comp.CritThreshold - ent.Comp.StaminaDamage <= damage.StaminaCost)
        {
            args.Cancelled = true;
            _popup.PopupEntity(Loc.GetString("throw-no-stamina", ("item", args.ItemUid)), ent, ent);
            return;
        }

        _stamina.TakeStaminaDamage(ent, damage.StaminaCost, ent.Comp, visual: false);
    }
}
