// #Cythisiax Added - Intelligence makes topicals faster and stronger, as on the old server
using Content.Shared._ft14.Special.Components;
using Content.Shared.Medical.Healing;

namespace Content.Shared._ft14.Special;

public sealed partial class SpecialHealingSystem : EntitySystem
{
    [Dependency] private SharedSpecialSystem _special = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SpecialComponent, GetHealingModifiersEvent>(OnGetHealingModifiers);
    }

    private void OnGetHealingModifiers(Entity<SpecialComponent> ent, ref GetHealingModifiersEvent args)
    {
        args.Speed *= _special.GetIntelligenceMedicalActionSpeed(ent.Owner, ent.Comp);
        args.Healing *= _special.GetIntelligenceTopicalHealingMultiplier(ent.Owner, ent.Comp);
    }
}
