// #Misfits Add: Examine flavor text for Critical/SoftCritical mob states.
// Lets bystanders know someone is down and needs medical attention.
using Content.Shared.Examine;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;

// #Misfits Fix: namespace deliberately NOT named MobState to avoid shadowing Content.Shared.Mobs.MobState
namespace Content.Shared._ft14.CritExamine;

/// <summary>
///     Pushes human-readable flavor text onto the examine panel when a mob is
///     in Critical or SoftCritical state, so nearby players know to intervene.
/// </summary>
public sealed partial class CritExamineSystem : EntitySystem
{
    [Dependency] private MobStateSystem _mobState = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MobStateComponent, ExaminedEvent>(OnExamined);
    }

    private void OnExamined(Entity<MobStateComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var state = ent.Comp.CurrentState;

        if (state == MobState.Critical)
        {
            args.PushMarkup(Loc.GetString("misfits-crit-examine-critical",
                ("target", Identity.Entity(ent, EntityManager))));
        }
        // #Cythisiax Removed - SoftCritical branch, Wizden MobState has no soft-crit state
    }
}
