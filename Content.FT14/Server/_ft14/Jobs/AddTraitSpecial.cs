// #Cythisiax Added - job special that grants Wizden traits (EE AddTraitSpecial). Applies each trait the same way
// Content.Server/Traits/TraitSystem does: whitelist/blacklist gate, then its components, then its JobSpecials.
using Content.Shared.Roles;
using Content.Shared.Traits;
using Content.Shared.Whitelist;
using JetBrains.Annotations;
using Robust.Shared.Prototypes;

namespace Content.Server.Jobs;

[UsedImplicitly]
public sealed partial class AddTraitSpecial : JobSpecial
{
    [DataField(required: true)]
    public List<ProtoId<TraitPrototype>> Traits { get; private set; } = new();

    public override void AfterEquip(EntityUid mob)
    {
        var entMan = IoCManager.Resolve<IEntityManager>();
        var protoMan = IoCManager.Resolve<IPrototypeManager>();
        var whitelist = entMan.System<EntityWhitelistSystem>();

        foreach (var traitId in Traits)
        {
            if (!protoMan.TryIndex(traitId, out var trait))
            {
                Robust.Shared.Log.Logger.Error($"AddTraitSpecial: no trait found with ID {traitId}!");
                continue;
            }

            if (whitelist.IsWhitelistFail(trait.Whitelist, mob) ||
                whitelist.IsWhitelistPass(trait.Blacklist, mob))
                continue;

#pragma warning disable CS0618 // TraitPrototype.Components is still the compatibility path TraitSystem uses
            if (trait.Components.Count > 0)
                entMan.AddComponents(mob, trait.Components, false);
#pragma warning restore CS0618

            foreach (var special in trait.Specials)
            {
                special.AfterEquip(mob);
            }
        }
    }
}
