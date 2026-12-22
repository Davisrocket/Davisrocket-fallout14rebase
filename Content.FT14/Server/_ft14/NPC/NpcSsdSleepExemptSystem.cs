using Content.Server.NPC.HTN;
using Content.Shared.Mind.Components;
using Content.Shared.SSDIndicator;

namespace Content.Server._ft14.NPC;

/// <summary>
/// AI-controlled humanoids (raiders etc.) inherit SSDIndicator from BaseSpeciesMobOrganic and never have a player attached,
/// so Wizden's SSD logic force-slept them and nothing could wake them. Exempt anything running HTN from SSD sleep.
/// </summary>
/// <remarks>
/// HTNSystem already owns ComponentStartup/ComponentShutdown on HTNComponent (duplicate subscriptions throw),
/// so this hooks the SSD indicator's startup instead. Startup runs after every component of the entity is added.
/// </remarks>
public sealed partial class NpcSsdSleepExemptSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SSDIndicatorComponent, ComponentStartup>(OnSsdStartup);
    }

    private void OnSsdStartup(Entity<SSDIndicatorComponent> ent, ref ComponentStartup args)
    {
        if (!HasComp<HTNComponent>(ent))
            return;

        // NPCs never have a player attached, so remove MindExaminable to stop SSD icons and catatonic text.
        RemComp<MindExaminableComponent>(ent);

        if (!ent.Comp.CanFallAsleep)
            return;

        // The SSD sleep check is shared code, so the client must see this too or it predicts the sleep
        // and the server keeps undoing it (mobs drawn lying down while walking, Stunned removal spam).
        ent.Comp.CanFallAsleep = false;
        Dirty(ent);
    }
}
