// #Cythisiax Added - lets an inventory template decide which slots may show generic (human) clothing visuals
using System.Runtime.CompilerServices;

namespace Content.Shared.Inventory;

public partial class InventorySystem
{
    /// <summary>
    /// This is to control slots on different inventory templates.
    /// Ie... control which slots only show textures mapped for their species
    ///       and which slots default to generic textures via comp fields used here
    /// </summary>
    /// <returns>true if we allow generic visuals for all slots or the given slot</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool SlotAllowsGenericVisual(InventoryComponent comp, string slot)
    {
        return comp.AllowGenericVisuals || comp.GenericVisualSlots.Contains(slot);
    }
}
