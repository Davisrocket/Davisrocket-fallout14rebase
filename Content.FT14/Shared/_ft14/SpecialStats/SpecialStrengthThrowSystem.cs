using Content.Shared._ft14.Special;
using Content.Shared._ft14.Special.Components;
using Content.Shared.Throwing;

namespace Content.Shared._ft14.SpecialStats;

public sealed partial class SpecialStrengthThrowSystem : EntitySystem
{
    [Dependency] private SharedSpecialSystem _special = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SpecialComponent, BeforeThrowEvent>(OnBeforeThrow);
    }

    private void OnBeforeThrow(Entity<SpecialComponent> ent, ref BeforeThrowEvent args)
    {
        args.ThrowSpeed *= _special.GetStrengthThrowSpeedMultiplier(ent.Owner, ent.Comp);
    }
}
