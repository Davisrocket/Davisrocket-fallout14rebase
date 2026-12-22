using Content.Shared.Chemistry.Components;
using Robust.Client.GameObjects;

namespace Content.Client.Chemistry.EntitySystems;

public sealed partial class PillSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PillComponent, AfterAutoHandleStateEvent>(OnHandleState);
    }

    private void OnHandleState(EntityUid uid, PillComponent component, ref AfterAutoHandleStateEvent args)
    {
        if (!TryComp(uid, out SpriteComponent? sprite))
            return;

        if (!_sprite.TryGetLayer((uid, sprite), 0, out var layer, false))
            return;

        // #Cythisiax Edited - only an RSI that has the pill states: Fallout14 pills draw their own art (ms13_drugs.rsi)
        var state = $"pill{component.PillType + 1}";
        if (layer.ActualRsi is { } rsi && !rsi.TryGetState(state, out _))
            return;

        _sprite.LayerSetRsiState(layer, state);
    }
}
