// #Cythisiax Added - ported from fork (replaces BorgHandsSystem)
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;

namespace Content.Shared._ft14.Silicons;

public sealed partial class SimpleHandsSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SimpleHandsComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<SimpleHandsComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp<HandsComponent>(ent, out var hands))
            return;

        for (var i = 0; i < ent.Comp.HandCount; i++)
        {
            _hands.AddHand((ent.Owner, hands), $"{ent.Comp.BaseHandName}-{i}", HandLocation.Middle);
        }
    }
}
