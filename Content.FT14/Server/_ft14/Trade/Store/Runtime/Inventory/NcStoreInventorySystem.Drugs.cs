// #Cythisiax Added - hand filled drug containers count by what is inside them, not only by prototype id (issue 232)
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Trade;

public sealed partial class NcStoreInventorySystem
{
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;

    // Prefilled solutions of each drug container prototype (empty array for anything else).
    private readonly Dictionary<string, (string Name, Solution Fill)[]> _drugFillCache = new(StringComparer.Ordinal);
    // Filled drug prototypes, keyed by the prototype they are filled versions of.
    private Dictionary<string, List<EntityPrototype>>? _filledVariants;

    /// <summary>
    ///     The single prototype an item is sold as. Every counting and taking path must go through this.
    ///     An empty syringe, inhaler or pill counts as a filled drug only while it holds exactly that drug's full
    ///     fill, so a part used, diluted or wrongly filled one does not. Everything else keeps its own prototype.
    /// </summary>
    public EntityPrototype GetSellPrototype(EntityUid item, EntityPrototype proto)
    {
        // items that come prefilled sell as themselves, like before
        if (!IsDrugContainer(proto) || GetDrugFill(proto).Length > 0)
            return proto;

        if (GetFilledVariants().TryGetValue(proto.ID, out var variants))
        {
            foreach (var variant in variants)
            {
                if (HoldsFill(item, GetDrugFill(variant)))
                    return variant;
            }
        }

        return proto;
    }

    private bool IsDrugContainer(EntityPrototype proto)
    {
        return proto.TryComp<InjectorComponent>(out _, _compFactory) ||
               proto.TryComp<PillComponent>(out _, _compFactory);
    }

    private (string Name, Solution Fill)[] GetDrugFill(EntityPrototype proto)
    {
        if (_drugFillCache.TryGetValue(proto.ID, out var cached))
            return cached;

        var fills = new List<(string Name, Solution Fill)>();
        if (proto.TryComp<SolutionComponent>(out var own, _compFactory) && own.Solution.Contents.Count > 0)
            fills.Add((own.Id, AsSpawned(own.Solution)));

        foreach (var (name, solution) in _solutions.EnumerateSolutions(proto))
        {
            if (solution.Contents.Count > 0)
                fills.Add((name, AsSpawned(solution)));
        }

        var result = fills.ToArray();
        _drugFillCache[proto.ID] = result;
        return result;
    }

    // Some prototypes are filled past their maximum; the excess spills off when the item spawns.
    private static Solution AsSpawned(Solution fill)
    {
        var copy = fill.Clone();
        if (copy.MaxVolume > 0 && copy.Volume > copy.MaxVolume)
            copy.SplitSolution(copy.Volume - copy.MaxVolume);

        return copy;
    }

    private Dictionary<string, List<EntityPrototype>> GetFilledVariants()
    {
        if (_filledVariants != null)
            return _filledVariants;

        _filledVariants = new(StringComparer.Ordinal);
        foreach (var child in _protos.EnumeratePrototypes<EntityPrototype>())
        {
            if (child.Abstract || child.Parents == null || !IsDrugContainer(child) || GetDrugFill(child).Length == 0)
                continue;

            foreach (var parent in child.Parents)
            {
                if (!_filledVariants.TryGetValue(parent, out var list))
                    _filledVariants[parent] = list = new();

                list.Add(child);
            }
        }

        return _filledVariants;
    }

    private bool HoldsFill(EntityUid item, (string Name, Solution Fill)[] fills)
    {
        foreach (var (name, fill) in fills)
        {
            if (!_solutions.TryGetSolution(item, name, out _, out var held) || held.Volume != fill.Volume)
                return false;

            foreach (var reagent in fill.Contents)
            {
                if (held.GetTotalPrototypeQuantity(reagent.Reagent.Prototype) != reagent.Quantity)
                    return false;
            }
        }

        return true;
    }
}
