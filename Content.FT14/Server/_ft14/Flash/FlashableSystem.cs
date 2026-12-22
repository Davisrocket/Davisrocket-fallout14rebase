// #Cythisiax Added - ported from fork Content.Shared/Flash/FlashableComponent.cs + Content.Server/Flash/FlashSystem.cs (Flash eye damage / duration multiplier)
using Content.Shared._ft14.Flash;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Flash;
using Robust.Shared.Random;

namespace Content.Server._ft14.Flash;

/// <summary>
/// Applies <see cref="FlashableComponent"/> modifiers through Wizden's flash events:
/// scales the flash duration via <see cref="FlashDurationMultiplierEvent"/> and rolls eye damage
/// on <see cref="AfterFlashedEvent"/> using the Blindable eye damage API.
/// </summary>
public sealed partial class FlashableSystem : EntitySystem
{
    [Dependency] private BlindableSystem _blindable = default!;
    [Dependency] private IRobustRandom _random = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FlashableComponent, FlashDurationMultiplierEvent>(OnDurationMultiplier);
        SubscribeLocalEvent<FlashableComponent, AfterFlashedEvent>(OnAfterFlashed);
    }

    private static void OnDurationMultiplier(Entity<FlashableComponent> ent, ref FlashDurationMultiplierEvent args)
    {
        args.Multiplier *= ent.Comp.DurationMultiplier;
    }

    private void OnAfterFlashed(Entity<FlashableComponent> ent, ref AfterFlashedEvent args)
    {
        // AfterFlashedEvent is also raised on the user and the used item; only the flashed entity takes eye damage.
        if (args.Target != ent.Owner || ent.Comp.EyeDamage == 0)
            return;

        if (!TryComp<BlindableComponent>(ent.Owner, out var blindable) || blindable.IsBlind)
            return;

        if (!_random.Prob(ent.Comp.EyeDamageChance))
            return;

        _blindable.AdjustEyeDamage((ent.Owner, blindable), ent.Comp.EyeDamage);
    }
}
