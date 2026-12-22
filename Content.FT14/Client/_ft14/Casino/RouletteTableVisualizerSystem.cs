// #Cythisiax Edited - ported onto Wizden: sprite layer states go through SpriteSystem now (SpriteComponent.LayerSetState is gone)
using Content.Shared._ft14.Casino;
using Robust.Client.GameObjects;

namespace Content.Client._ft14.Casino;

public sealed partial class RouletteTableVisualizerSystem : VisualizerSystem<RouletteTableComponent>
{
    protected override void OnAppearanceChange(EntityUid uid, RouletteTableComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        if (!AppearanceSystem.TryGetData(uid, RouletteTableVisuals.State, out RouletteTableState state, args.Component))
            return;

        var spriteState = state == RouletteTableState.On ? component.OnState : component.OffState;
        SpriteSystem.LayerSetRsiState((uid, args.Sprite), 0, spriteState);
    }
}
