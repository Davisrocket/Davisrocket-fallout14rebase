// #Cythisiax Added - personal bunker plant revert, moved out of Wizden's BotanySystem.Seed.cs unchanged
using Content.Shared.Botany.Items.Components;
using JetBrains.Annotations;

namespace Content.Shared.Botany.Systems;

public sealed partial class BotanySystem
{
    // #Cythisiax Added - personal bunkers revert rolled mutations on loaded seeds and produce: the item falls back to
    // its plant prototype. SeedComponent/ProduceComponent are write-restricted to this system.
    [PublicAPI]
    public void ResetPlantSnapshot(EntityUid uid)
    {
        if (TryComp<SeedComponent>(uid, out var seed) && seed.PlantData != null)
        {
            DeletePlantSnapshot(seed.PlantData);
            seed.PlantData = null;
            Dirty(uid, seed);
        }

        if (TryComp<ProduceComponent>(uid, out var produce) && produce.PlantData != null)
        {
            DeletePlantSnapshot(produce.PlantData);
            produce.PlantData = null;
            Dirty(uid, produce);
        }
    }
}
