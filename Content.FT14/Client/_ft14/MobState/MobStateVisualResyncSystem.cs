// #Cythisiax Added - keeps the damage state sprite in step with the server when a predicted death was wrong

using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Client.GameObjects;

namespace Content.Client._ft14.Mobs;

/// <summary>
/// The client predicts melee damage and so can predict a mob into the Dead state before the server agrees.
/// When the server state arrives and sets the mob back to Alive, Wizden applies it as plain component state
/// without raising MobStateChangedEvent, so the Dead sprite set through the appearance data stays on screen
/// while the mob keeps moving and shooting. This re-writes the appearance data from the real state.
/// </summary>
public sealed partial class MobStateVisualResyncSystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MobStateComponent, AfterAutoHandleStateEvent>(OnMobStateHandled);
    }

    private void OnMobStateHandled(Entity<MobStateComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (!TryComp<AppearanceComponent>(ent, out var appearance))
            return;

        if (_appearance.TryGetData<MobState>(ent, MobStateVisuals.State, out var shown, appearance) &&
            shown == ent.Comp.CurrentState)
            return;

        _appearance.SetData(ent, MobStateVisuals.State, ent.Comp.CurrentState, appearance);
    }
}
