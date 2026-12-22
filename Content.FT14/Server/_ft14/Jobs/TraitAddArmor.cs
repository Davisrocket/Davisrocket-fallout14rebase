// #Cythisiax Added - JobSpecial for EE TraitAddArmor. The EE DamageableComponent stacked a list of DamageModifierSets;
// the port's DamageableComponent holds a single DamageModifierSetId. So the first listed set is applied, and only when
// the character has no set yet (species sets are kept). A second armor trait therefore cannot stack.
using System.Linq;
using Content.Shared.Roles;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using JetBrains.Annotations;

namespace Content.Server.Jobs;

[UsedImplicitly]
public sealed partial class TraitAddArmor : JobSpecial
{
    /// <summary>
    /// The DamageModifierSet prototype IDs this trait adds.
    /// </summary>
    [DataField]
    public List<string> DamageModifierSets { get; private set; } = new();

    public override void AfterEquip(EntityUid mob)
    {
        var entMan = IoCManager.Resolve<IEntityManager>();
        var damageable = entMan.EnsureComponent<DamageableComponent>(mob);
        if (damageable.DamageModifierSetId != null)
            return;

        var first = DamageModifierSets.FirstOrDefault();
        if (first is null)
            return;

        entMan.System<DamageableSystem>().SetDamageModifierSetId((mob, damageable), first);
    }
}
