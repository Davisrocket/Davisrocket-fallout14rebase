// #Misfits Change - Pip-Boy tactical map cartridge system
// #Cythisiax Added - ported from fork Content.Server/_Misfits/WastelandMap/WastelandMapCartridgeSystem.cs
// #Cythisiax Edited - PipBoy contact and group blips restored on the Wizden PipBoy network (number on PipBoyNetworkComponent)
using System.Collections.Generic;
using Content.Server.CartridgeLoader;
using Content.Server._ft14.PipBoy; // #Cythisiax Added - PipBoy blips
using Content.Shared._ft14.PipBoy; // #Cythisiax Added - PipBoy blips
using Content.Shared.CartridgeLoader;
using Content.Shared.PDA;
using Content.Shared._ft14.WastelandMap;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.Server._ft14.WastelandMap;

public sealed partial class WastelandMapCartridgeSystem : EntitySystem
{
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private WastelandMapSystem _wastelandMap = default!;
    [Dependency] private PipBoyNetworkSystem _pipBoy = default!; // #Cythisiax Added - PipBoy blips

    // Track which (cartridge, loader) pairs have had their UIFragment set up by the client.
    // We must NOT send WastelandMapBoundUserInterfaceState until after CartridgeUiReadyEvent
    // fires, because UpdateCartridgeUiState uses the same PDA UI key as CartridgeLoaderUiState.
    // If both are sent in the same server tick, the BUI system only transmits the last one,
    // causing the client to never receive CartridgeLoaderUiState and never attach the fragment.
    private readonly HashSet<(EntityUid Cartridge, EntityUid Loader)> _readyPairs = new();

    private const float UpdateInterval = 1f;
    private float _accumulator;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WastelandMapComponent, CartridgeUiReadyEvent>(OnUiReady);
        SubscribeLocalEvent<WastelandMapComponent, CartridgeMessageEvent>(OnCartridgeMessage);
        SubscribeLocalEvent<WastelandMapComponent, CartridgeDeactivatedEvent>(OnDeactivated);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _accumulator += frameTime;
        if (_accumulator < UpdateInterval)
            return;

        _accumulator = 0f;

        foreach (var (cartridge, loader) in _readyPairs)
        {
            if (!TryComp<WastelandMapComponent>(cartridge, out var map))
                continue;

            if (!TryComp<CartridgeLoaderComponent>(loader, out var loaderComp) ||
                loaderComp.ActiveProgram != cartridge)
            {
                continue;
            }

            var feed = GetLoaderFeed(loader, map);
            var mapId = GetViewerMapId(loader);
            var state = _wastelandMap.BuildState(map, mapId, feed, GetViewerActor(loader)); // #Cythisiax Fixed - viewer needed for squad blips
            state = AppendPipBoyBlips(state, loader); // #Cythisiax Added

            _cartridgeLoader.UpdateCartridgeUiState(loader, state, loader: loaderComp);
        }
    }

    private void OnUiReady(EntityUid uid, WastelandMapComponent component, ref CartridgeUiReadyEvent args)
    {
        var loaderUid = args.Loader.Owner;

        // Mark this pair as ready so the Update loop can safely push state from here on.
        _readyPairs.Add((uid, loaderUid));

        var feed = GetLoaderFeed(loaderUid, component);
        var state = _wastelandMap.BuildState(component, GetViewerMapId(loaderUid), feed, GetViewerActor(loaderUid)); // #Cythisiax Fixed - viewer needed for squad blips
        state = AppendPipBoyBlips(state, loaderUid); // #Cythisiax Added

        _cartridgeLoader.UpdateCartridgeUiState(loaderUid, state);
    }

    private void OnDeactivated(EntityUid uid, WastelandMapComponent component, ref CartridgeDeactivatedEvent args)
    {
        // Clean up so we don't update a no-longer-active program.
        _readyPairs.RemoveWhere(p => p.Cartridge == uid);
    }

    private void OnCartridgeMessage(EntityUid uid, WastelandMapComponent component, CartridgeMessageEvent args)
    {
        var loaderUid = GetEntity(args.LoaderUid);
        if (!TryComp<CartridgeLoaderComponent>(loaderUid, out var loader))
            return;

        var actor = args.Actor;
        var feed = GetLoaderFeed(loaderUid, component);
        var mapId = GetViewerMapId(loaderUid);
        var changed = args switch
        {
            WastelandMapCartridgeAddAnnotationMessageEvent add => _wastelandMap.TryAddAnnotation(actor, component, mapId, add.Annotation, feed),
            WastelandMapCartridgeRemoveAnnotationMessageEvent remove => _wastelandMap.TryRemoveAnnotation(actor, component, mapId, remove.Index, feed),
            WastelandMapCartridgeClearAnnotationsMessageEvent => _wastelandMap.TryClearAnnotations(actor, component, mapId, feed),
            _ => false,
        };

        if (!changed)
            return;

        var state = _wastelandMap.BuildState(component, mapId, feed);
        _cartridgeLoader.UpdateCartridgeUiState(loaderUid, state, loader: loader);
    }

    // #Cythisiax Fixed - whoever has the Pip-Boy open, so squad blips are relative to them
    private EntityUid? GetViewerActor(EntityUid loaderUid)
    {
        if (TryComp<UserInterfaceComponent>(loaderUid, out var ui))
        {
            foreach (var actor in _ui.GetActors((loaderUid, ui), PdaUiKey.Key))
            {
                return actor;
            }
        }

        return null;
    }

    private MapId GetViewerMapId(EntityUid loaderUid)
    {
        if (TryComp<UserInterfaceComponent>(loaderUid, out var ui))
        {
            foreach (var actor in _ui.GetActors((loaderUid, ui), PdaUiKey.Key))
            {
                return Transform(actor).MapID;
            }
        }

        return Transform(loaderUid).MapID;
    }

    private WastelandMapTacticalFeedKind GetLoaderFeed(EntityUid loaderUid, WastelandMapComponent component)
    {
        if (!TryComp<PdaComponent>(loaderUid, out var pda) || pda.ContainedId is not { } containedId)
            return _wastelandMap.GetEffectiveFeed(component);

        // #Misfits Fix - fall back to the map's own feed so loaders that hardcode one
        // (or hold a non-faction card) do not silently lose their blips.
        var feed = _wastelandMap.GetTacticalFeedFromIdCard(containedId);
        return feed != WastelandMapTacticalFeedKind.None
            ? feed
            : _wastelandMap.GetEffectiveFeed(component);
    }

    // #Cythisiax Added - PipBoy contact and group blips back on the map (PipBoy network is ported again)
    private WastelandMapBoundUserInterfaceState AppendPipBoyBlips(WastelandMapBoundUserInterfaceState state, EntityUid loaderUid)
    {
        if (!TryComp<PdaComponent>(loaderUid, out var pda) ||
            pda.ContainedId is not { } containedId ||
            !TryComp<PipBoyNetworkComponent>(containedId, out var net) ||
            net.Number is not { } ownNumber ||
            net.IsLocked)
        {
            return state;
        }

        var extraBlips = new List<WastelandMapTrackedBlip>();

        foreach (var loc in _pipBoy.GetContactLocations((containedId, net)))
        {
            extraBlips.Add(new WastelandMapTrackedBlip(loc.X, loc.Y,
                $"{loc.Name} #{loc.Number:D4}", WastelandMapTrackedBlipKind.PipBoyContact));
        }

        foreach (var (groupId, membership) in net.Groups)
        {
            if (!membership.MapTrackingEnabled)
                continue;

            foreach (var loc in _pipBoy.GetGroupLocations(groupId, ownNumber))
            {
                extraBlips.Add(new WastelandMapTrackedBlip(loc.X, loc.Y,
                    loc.Name, WastelandMapTrackedBlipKind.PipBoyGroupMember));
            }
        }

        if (extraBlips.Count == 0)
            return state;

        var merged = new WastelandMapTrackedBlip[state.TrackedBlips.Length + extraBlips.Count];
        state.TrackedBlips.CopyTo(merged, 0);
        extraBlips.CopyTo(merged, state.TrackedBlips.Length);

        return new WastelandMapBoundUserInterfaceState(
            state.MapTitle, state.MapTexturePath, state.CompactHud,
            state.BoundsLeft, state.BoundsBottom, state.BoundsRight, state.BoundsTop,
            merged, state.SharedAnnotations, state.Overwatch, state.Communications, state.Regions);
    }
}
