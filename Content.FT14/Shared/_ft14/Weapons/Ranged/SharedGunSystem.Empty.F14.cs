using System.Linq;
using Content.Shared.Weapons.Ranged.Components;

namespace Content.Shared.Weapons.Ranged.Systems;

public abstract partial class SharedGunSystem
{
    /// <summary>
    /// Deletes a gun's magazine and every round in it. Does nothing to things that aren't guns.
    /// </summary>
    public void DeleteAmmo(EntityUid gun)
    {
        if (!HasComp<GunComponent>(gun))
            return;

        DeleteContents(gun, MagazineSlot);
        DeleteContents(gun, ChamberSlot);

        if (TryComp<BallisticAmmoProviderComponent>(gun, out var ballistic))
        {
            DeleteContents(gun, ballistic.Container.ID);
            ballistic.Entities.Clear();
            SetBallisticUnspawned((gun, ballistic), 0);
            UpdateBallisticAppearance((gun, ballistic));
        }

        if (TryComp<RevolverAmmoProviderComponent>(gun, out var revolver))
        {
            DeleteContents(gun, RevolverContainer);

            for (var i = 0; i < revolver.AmmoSlots.Count; i++)
            {
                revolver.AmmoSlots[i] = null;
            }

            Array.Clear(revolver.Chambers);
            UpdateRevolverAppearance((gun, revolver));
            Dirty(gun, revolver);
        }
    }

    private void DeleteContents(EntityUid gun, string containerId)
    {
        if (!Containers.TryGetContainer(gun, containerId, out var container))
            return;

        foreach (var contained in container.ContainedEntities.ToArray())
        {
            Del(contained);
        }
    }
}
