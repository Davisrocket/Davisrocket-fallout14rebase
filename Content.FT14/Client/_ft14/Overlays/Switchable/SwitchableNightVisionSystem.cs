// #Cythisiax Added - ported from fork Content.Client/Overlays/Switchable/NightVisionSystem.cs
using Content.Client.Overlays;
using Content.Shared._ft14.Overlays.Switchable;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Robust.Client.Graphics;

namespace Content.Client._ft14.Overlays.Switchable;

public sealed partial class SwitchableNightVisionSystem : EquipmentHudSystem<SwitchableNightVisionComponent>
{
    [Dependency] private IOverlayManager _overlayMan = default!;
    [Dependency] private ILightManager _lightManager = default!;

    private BaseSwitchableOverlay<SwitchableNightVisionComponent> _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SwitchableNightVisionComponent, SwitchableOverlayToggledEvent>(OnToggle);

        _overlay = new BaseSwitchableOverlay<SwitchableNightVisionComponent>();
    }

    protected override void OnRefreshComponentHud(Entity<SwitchableNightVisionComponent> ent,
        ref RefreshEquipmentHudEvent<SwitchableNightVisionComponent> args)
    {
        if (ent.Comp.IsEquipment)
            return;

        base.OnRefreshComponentHud(ent, ref args);
    }

    protected override void OnRefreshEquipmentHud(Entity<SwitchableNightVisionComponent> ent,
        ref InventoryRelayedEvent<RefreshEquipmentHudEvent<SwitchableNightVisionComponent>> args)
    {
        if (!ent.Comp.IsEquipment)
            return;

        // #Cythisiax Fixed - add directly: the base method calls OnRefreshComponentHud, which skips equipment here
        args.Args.Active = true;
        args.Args.Components.Add(ent.Comp);
    }

    private void OnToggle(Entity<SwitchableNightVisionComponent> ent, ref SwitchableOverlayToggledEvent args)
    {
        RefreshOverlay();
    }

    protected override void UpdateInternal(RefreshEquipmentHudEvent<SwitchableNightVisionComponent> args)
    {
        base.UpdateInternal(args);

        var active = false;
        SwitchableNightVisionComponent? nvComp = null;
        foreach (var comp in args.Components)
        {
            if (!comp.IsActive && (comp.PulseTime <= 0f || comp.PulseAccumulator >= comp.PulseTime))
                continue;

            active = true;

            if (!comp.DrawOverlay)
            {
                nvComp ??= comp;
                continue;
            }

            if (nvComp == null || !nvComp.DrawOverlay)
                nvComp = comp;
            else if (nvComp.PulseTime > 0f && comp.PulseTime <= 0f)
                nvComp = comp;
        }

        UpdateNightVision(active);
        UpdateOverlay(nvComp);
    }

    protected override void DeactivateInternal()
    {
        base.DeactivateInternal();

        UpdateNightVision(false);
        UpdateOverlay(null);
    }

    private void UpdateNightVision(bool active)
    {
        _lightManager.DrawLighting = !active;
    }

    private void UpdateOverlay(SwitchableNightVisionComponent? nvComp)
    {
        _overlay.Comp = nvComp;

        switch (nvComp)
        {
            case not null when !_overlayMan.HasOverlay<BaseSwitchableOverlay<SwitchableNightVisionComponent>>():
                _overlayMan.AddOverlay(_overlay);
                break;
            case null:
                _overlayMan.RemoveOverlay(_overlay);
                break;
        }

        if (_overlayMan.TryGetOverlay<BaseSwitchableOverlay<ThermalVisionComponent>>(out var overlay))
            overlay.IsActive = nvComp == null;
    }
}
