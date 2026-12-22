// #Cythisiax Added - lets the ghost color presets (MisfitsGhostColorSystem) set GhostComponent.Color, which Wizden
// restricts to SharedGhostSystem. A partial part, so Wizden's own file stays untouched.

using Content.Shared.Ghost.Components;

namespace Content.Shared.Ghost.Systems;

public abstract partial class SharedGhostSystem
{
    public void SetColor(Entity<GhostComponent> ghost, Color color)
    {
        if (ghost.Comp.Color == color)
            return;

        ghost.Comp.Color = color;
        Dirty(ghost);
    }
}
