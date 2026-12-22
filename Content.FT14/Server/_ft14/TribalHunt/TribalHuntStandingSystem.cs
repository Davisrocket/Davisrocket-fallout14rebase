// #Cythisiax Added - counts won hunts per hunter and shows it on examine
using Content.Shared.Examine;

namespace Content.Server._ft14.TribalHunt;

public sealed class TribalHuntStandingSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TribalHuntCompletedEvent>(OnHuntCompleted);
        SubscribeLocalEvent<TribalHuntStandingComponent, ExaminedEvent>(OnExamined);
    }

    // every joined hunter gets a mark on their record
    private void OnHuntCompleted(TribalHuntCompletedEvent args)
    {
        foreach (var hunter in args.Hunters)
        {
            if (TerminatingOrDeleted(hunter))
                continue;

            var standing = EnsureComp<TribalHuntStandingComponent>(hunter);
            standing.Hunts++;
            if (args.Legendary)
                standing.LegendaryHunts++;
        }
    }

    private void OnExamined(Entity<TribalHuntStandingComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Hunts <= 0)
            return;

        args.PushMarkup(Loc.GetString("tribal-hunt-standing-examine",
            ("hunts", ent.Comp.Hunts), ("legendary", ent.Comp.LegendaryHunts)));
    }
}
