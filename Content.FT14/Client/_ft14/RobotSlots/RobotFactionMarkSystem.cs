// #Cythisiax Added - draws the faction badge layer on top of faction robots
using Content.Shared._ft14.RobotSlots;
using Robust.Client.GameObjects;
using Robust.Shared.GameStates;
using Robust.Shared.Utility;

namespace Content.Client._ft14.RobotSlots;

// #Cythisiax Edited - moved onto Wizden's SpriteSystem layer API
public sealed partial class RobotFactionMarkSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    private const string MarkLayer = "robot-faction-mark";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RobotFactionMarkComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<RobotFactionMarkComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<RobotFactionMarkComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnStartup(EntityUid uid, RobotFactionMarkComponent comp, ComponentStartup args)
    {
        UpdateMark(uid, comp);
    }

    private void OnState(EntityUid uid, RobotFactionMarkComponent comp, ref AfterAutoHandleStateEvent args)
    {
        UpdateMark(uid, comp);
    }

    private void OnShutdown(EntityUid uid, RobotFactionMarkComponent comp, ComponentShutdown args)
    {
        if (TryComp<SpriteComponent>(uid, out var sprite) && _sprite.LayerMapTryGet((uid, sprite), MarkLayer, out var layer, false))
            _sprite.LayerSetVisible((uid, sprite), layer, false);
    }

    private void UpdateMark(EntityUid uid, RobotFactionMarkComponent comp)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;

        if (string.IsNullOrEmpty(comp.Rsi) || string.IsNullOrEmpty(comp.State))
        {
            if (_sprite.LayerMapTryGet((uid, sprite), MarkLayer, out var hidden, false))
                _sprite.LayerSetVisible((uid, sprite), hidden, false);
            return;
        }

        // Sits on top of everything else so the badge shows over the chassis, and turns with the robot
        var ent = (uid, sprite);
        var layer = _sprite.LayerMapReserve(ent, MarkLayer);
        _sprite.LayerSetRsi(ent, layer, new ResPath(comp.Rsi), comp.State);
        _sprite.LayerSetOffset(ent, layer, comp.Offset);
        _sprite.LayerSetVisible(ent, layer, true);
    }
}
