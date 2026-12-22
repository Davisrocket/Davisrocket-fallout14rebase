// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Added - hooks the fork's PressureImmunityComponent into Wizden's barotrauma refresh.

using Content.Server.Atmos.EntitySystems;
using Content.Shared._ft14.Atmos;
using Content.Shared.Atmos;

namespace Content.Server._ft14.Atmos;

public sealed partial class PressureImmunitySystem : EntitySystem
{
    [Dependency] private BarotraumaSystem _barotrauma = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PressureImmunityComponent, RefreshPressureImmunityEvent>(OnRefresh);
        SubscribeLocalEvent<PressureImmunityComponent, ComponentStartup>(OnChanged);
        SubscribeLocalEvent<PressureImmunityComponent, ComponentShutdown>(OnChanged);
    }

    private void OnRefresh(Entity<PressureImmunityComponent> ent, ref RefreshPressureImmunityEvent args)
    {
        // Shutdown refreshes before the component is gone; don't grant immunity while it is being removed.
        if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            args.IsImmune = true;
    }

    private void OnChanged<T>(Entity<PressureImmunityComponent> ent, ref T args)
    {
        if (!TerminatingOrDeleted(ent))
            _barotrauma.RefreshPressureImmunity(ent);
    }
}
