// #Cythisiax Added - fork API, moved out of Wizden's ClothingSystem.cs unchanged
using Content.Shared.Clothing.Components;

namespace Content.Shared.Clothing.EntitySystems;

public abstract partial class ClothingSystem
{
    // #Cythisiax Added - fork API, changes only the equipped RSI so personal loadout skins keep the job armor mechanics
    public void SetSprite(EntityUid uid, string? sprite, ClothingComponent? clothing = null)
    {
        if (!Resolve(uid, ref clothing, false) || clothing.RsiPath == sprite)
            return;

        clothing.RsiPath = sprite;
        _itemSys.VisualsChanged(uid);
        Dirty(uid, clothing);
    }

    // #Cythisiax Added - fork API
    public void SetClothingVisuals(
        EntityUid uid,
        Dictionary<string, List<PrototypeLayerData>> clothingVisuals,
        ClothingComponent? clothing = null)
    {
        if (!Resolve(uid, ref clothing, false))
            return;

        clothing.ClothingVisuals = clothingVisuals;
        _itemSys.VisualsChanged(uid);
        Dirty(uid, clothing);
    }
}
