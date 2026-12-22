// #Cythisiax Added - JobSpecial (used by traits) that swaps one organ of the spawned body for another prototype.
// Gives the fork's roundstart prosthetics (a profile editor choice there) a home in the lobby trait picker.
using Content.Shared.Body;
using Content.Shared.Roles;
using JetBrains.Annotations;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Prosthetics;

[UsedImplicitly]
public sealed partial class ReplaceOrganSpecial : JobSpecial
{
    /// <summary>
    /// Category of the organ to replace, e.g. HandLeft.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<OrganCategoryPrototype> Category;

    /// <summary>
    /// The organ that takes its place.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId<OrganComponent> Organ;

    public override void AfterEquip(EntityUid mob)
    {
        var entMan = IoCManager.Resolve<IEntityManager>();
        entMan.System<RoundstartProstheticSystem>().ReplaceOrgan(mob, Category, Organ);
    }
}
