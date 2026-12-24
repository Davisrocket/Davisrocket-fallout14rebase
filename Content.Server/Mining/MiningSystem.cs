using Content.Shared.Destructible;
using Content.Shared.Mining;
using Content.Shared.Mining.Components;
using Content.Shared.Random;
using Content.Shared.Random.Helpers;
using Content.Shared.Stacks; // #Cythisiax Added
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Mining;

/// <summary>
/// This handles creating ores when the entity is destroyed.
/// </summary>
public sealed partial class MiningSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedStackSystem _stack = default!; // #Cythisiax Added

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<OreVeinComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<OreVeinComponent, DestructionEventArgs>(OnDestruction);
    }

    private void OnDestruction(EntityUid uid, OreVeinComponent component, DestructionEventArgs args)
    {
        if (component.CurrentOre == null)
            return;

        var proto = ProtoMan.Index<OrePrototype>(component.CurrentOre);

        if (proto.OreEntity == null)
            return;

        var coords = Transform(uid).Coordinates;
        // #Cythisiax Fixed - a stack of timber gives planks for every log in it, not for one
        var toSpawn = 0;
        for (var item = CompOrNull<StackComponent>(uid)?.Count ?? 1; item > 0; item--)
        {
            toSpawn += _random.Next(proto.MinOreYield, proto.MaxOreYield + 1);
        }

        // #Cythisiax Edited - drops come out as stacks, not as loose single pieces
        var drops = new HashSet<EntityUid>();
        for (var i = 0; i < toSpawn; i++)
        {
            drops.Add(Spawn(proto.OreEntity, coords.Offset(_random.NextVector2(0.2f))));
        }

        _stack.MergeStacks(ref drops);
    }

    private void OnMapInit(EntityUid uid, OreVeinComponent component, MapInitEvent args)
    {
        if (component.CurrentOre != null || component.OreRarityPrototypeId == null || !_random.Prob(component.OreChance))
            return;

        component.CurrentOre = ProtoMan.Index<WeightedRandomOrePrototype>(component.OreRarityPrototypeId).Pick(_random);
    }
}
