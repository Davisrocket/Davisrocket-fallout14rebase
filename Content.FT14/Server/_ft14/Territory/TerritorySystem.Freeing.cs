using Content.Shared.Tools;
// #Cythisiax Added - ported from fork Content.Server/_Misfits/Territory/TerritorySystem.Freeing.cs
// #Cythisiax Added - held banners can't be broken anymore. Anyone could walk up and smash one and the
// owner lost the area without ever knowing. Now another faction has to bring 3 people into the banner's
// circle and hold it, the owner gets told right away, and the banner only falls when the timer fills
using System;
using System.Collections.Generic;
using Content.Server.Construction;
using Content.Server.EUI; // #Cythisiax Added
using System.Threading.Tasks; // #Cythisiax Added - flag placement confirm
using Content.Shared.Construction; // #Cythisiax Added
using Robust.Shared.Prototypes; // #Cythisiax Added
using Content.Shared._ft14.Territory;
using Content.Shared.Cuffs.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Interaction;
using Content.Shared.NPC.Components;
using Content.Shared.Popups;
using Content.Shared._ft14.StealthBoy;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs; // #Cythisiax Added - Capture verb
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Player;

namespace Content.Server._ft14.Territory;

public sealed partial class TerritorySystem
{
    private static readonly ProtoId<ToolQualityPrototype> PryingId = "Prying"; // #Cythisiax Edited - RA0033: no literal prototype ids
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private EuiManager _eui = default!; // #Cythisiax Added - act of war confirm window

    /// <summary>How long another faction has to hold a banner's circle to tear it down.</summary>
    public static readonly TimeSpan FreeTime = TimeSpan.FromMinutes(3);

    /// <summary>#Cythisiax Added - how long a freshly taken area is safe from being torn down by anyone else.</summary>
    public static readonly TimeSpan CaptureCooldown = TimeSpan.FromMinutes(10);

    // short of people for this long and the attempt is called off, so the owner hears it stopped
    private static readonly TimeSpan FreeGiveUp = TimeSpan.FromSeconds(30);

    private void InitializeFreeing()
    {
        SubscribeLocalEvent<TerritoryBannerComponent, BeforeDamageChangedEvent>(OnBannerDamage);
        SubscribeLocalEvent<TerritoryBannerComponent, InteractUsingEvent>(OnBannerInteractUsing,
            before: new[] { typeof(ConstructionSystem) });
        SubscribeLocalEvent<TerritoryBannerComponent, GetVerbsEvent<Verb>>(OnBannerGetVerbs); // #Cythisiax Added
    }

    // #Cythisiax Added - the Capture verb on an enemy banner. Auto captures confused people about who was
    // escalating, so tearing a held banner down has to be a clear choice someone makes
    private void OnBannerGetVerbs(Entity<TerritoryBannerComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !IsHeldBanner(ent, out var region))
            return;

        var faction = GetFaction(args.User);
        if (faction == null || faction == region.Owner || region.Freer != null)
            return;

        var user = args.User;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("territory-capture-verb"),
            Act = () => TryCaptureVerb(ent, user, false),
        });
    }

    /// <summary>
    /// #Cythisiax Added - checks a Capture. Not confirmed yet opens the act of war window, confirmed starts it.
    /// </summary>
    public void TryCaptureVerb(EntityUid banner, EntityUid user, bool confirmed)
    {
        if (!IsHeldBanner(banner, out var region) || region.Owner is not { } owner || region.Freer != null)
            return;

        var faction = GetFaction(user);
        if (faction == null || faction == owner || !_mobState.IsAlive(user))
            return;

        if (!_banners.TryGetValue(banner, out var key) || !TryGetConfig(key.Map, out var config)
            || key.Index >= config.Regions.Count)
        {
            return;
        }

        // freshly taken ground is safe for a while, say how long is left
        var left = region.CooldownUntil - _timing.CurTime;
        if (left > TimeSpan.Zero)
        {
            _popup.PopupEntity(Loc.GetString("territory-capture-cooldown",
                ("minutes", (int) left.TotalMinutes), ("seconds", left.Seconds)), banner, user, PopupType.MediumCaution);
            return;
        }

        // still needs 3 of your own inside the circle to begin
        var center = _transform.GetMapCoordinates(banner, Transform(banner));
        var here = CountFactionsAround(center).GetValueOrDefault(faction);
        if (here < MinForce)
        {
            _popup.PopupEntity(Loc.GetString("territory-capture-need-people", ("needed", MinForce), ("count", here)),
                banner, user, PopupType.MediumCaution);
            return;
        }

        // staff want it said plainly that this is an act of war before anything happens
        if (!confirmed)
        {
            if (TryComp<ActorComponent>(user, out var actor))
            {
                // everything gets checked again on Yes since time passed while the window was open
                _eui.OpenEui(new TerritoryCaptureConfirmEui("territory-capture-confirm-title", "territory-capture-confirm-text",
                    yes =>
                    {
                        if (yes)
                            TryCaptureVerb(banner, user, true);
                    }), actor.PlayerSession);
            }
            return;
        }

        // they could have walked off while the window was open
        var userPos = _transform.GetMapCoordinates(user);
        if (userPos.MapId != center.MapId
            || (userPos.Position - center.Position).LengthSquared() > CaptureRadius * CaptureRadius)
        {
            _popup.PopupEntity(Loc.GetString("territory-capture-too-far"), user, user, PopupType.MediumCaution);
            return;
        }

        var areaName = config.Regions[key.Index].Name;
        StartFreeing(region, owner, faction, areaName, config.FactionColors.GetValueOrDefault(faction, Color.White));

        // and admins get told who kicked it off so they can keep an eye on it
        _chat.SendAdminAlert(user, Loc.GetString("territory-capture-admin-alert", ("character", Name(user)),
            ("faction", FactionName(faction)), ("owner", FactionName(owner)), ("area", areaName)));
    }

    /// <summary>
    /// #Cythisiax Added - true when this construction recipe builds a territory flag.
    /// </summary>
    public bool IsBannerRecipe(ConstructionGraphNode targetNode)
    {
        // #Cythisiax Fixed - this engine has no HasComponent on prototypes so this checks with TryGetComponent instead
        return targetNode.Entity.GetId(null, null, new GraphNodeEntityArgs(EntityManager)) is { } id
            && _prototypeManager.TryIndex<EntityPrototype>(id, out var proto)
            && proto.TryGetComponent<TerritoryBannerComponent>(out _, EntityManager.ComponentFactory);
    }

    /// <summary>
    /// #Cythisiax Added - asks the player before a flag goes up, saying plainly that placing one alone doesn't
    /// allow KOS. True when they press Yes.
    /// </summary>
    public Task<bool> ConfirmBannerPlacement(ICommonSession session)
    {
        var answer = new TaskCompletionSource<bool>();
        _eui.OpenEui(new TerritoryCaptureConfirmEui("territory-place-confirm-title", "territory-place-confirm-text",
            yes => answer.TrySetResult(yes)), session);
        return answer.Task;
    }

    // #Cythisiax Added - true when this area touches a base area, those skip the cooldown
    private bool NextToBase(MapId map, int index)
    {
        if (!TryGetConfig(map, out var config) || index < 0 || index >= config.Regions.Count)
            return false;

        for (var i = 0; i < config.Regions.Count; i++)
        {
            if (i != index && BaseFactionOf(map, i) != null && Touches(config.Regions[index].Bounds, config.Regions[i].Bounds))
                return true;
        }

        return false;
    }

    // a banner that holds an area takes no damage, so guns, fire and bombs can't drop it
    private void OnBannerDamage(Entity<TerritoryBannerComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (IsHeldBanner(ent, out _))
            args.Cancelled = true;
    }

    // and it can't be pried apart with a crowbar either
    private void OnBannerInteractUsing(Entity<TerritoryBannerComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !_tool.HasQuality(args.Used, PryingId) || !IsHeldBanner(ent, out _))
            return;

        args.Handled = true;
        _popup.PopupEntity(Loc.GetString("territory-banner-sturdy", ("needed", MinForce)), ent, args.User, PopupType.MediumCaution);
    }

    private bool IsHeldBanner(EntityUid banner, out Region region)
    {
        region = default!;
        if (!_banners.TryGetValue(banner, out var key) || !_regions.TryGetValue(key, out var found))
            return false;

        region = found;
        return found.Banner == banner
            && found.Owner != null
            && found.State is TerritoryState.Captured or TerritoryState.Contested;
    }

    // runs every second next to the capture check. 3 or more of another faction in a held banner's circle
    // starts the tear down, fewer starts it over, owners matching them pause it
    private void UpdateFreeing()
    {
        foreach (var ((map, index), region) in _regions)
        {
            if (region.Owner is not { } owner
                || region.State is not (TerritoryState.Captured or TerritoryState.Contested)
                || region.Banner == EntityUid.Invalid
                || TerminatingOrDeleted(region.Banner))
            {
                continue;
            }

            if (!TryGetConfig(map, out var config) || index >= config.Regions.Count)
                continue;

            // #Cythisiax Changed - standing near an enemy banner no longer starts anything on its own.
            // Someone has to right click it and pick Capture, see OnBannerCaptureVerb
            // #Cythisiax Fixed - check that before counting everyone around the banner, so quiet banners cost nothing
            if (region.Freer == null)
                continue;

            var areaName = config.Regions[index].Name;
            var center = _transform.GetMapCoordinates(region.Banner, Transform(region.Banner));
            var counts = CountFactionsAround(center);
            var owners = counts.GetValueOrDefault(owner);

            var freer = region.Freer;
            var freers = counts.GetValueOrDefault(freer);

            TerritoryCaptureStatus status;
            if (freers < MinForce)
            {
                region.FreeHeld = TimeSpan.Zero;
                region.FreeShort += HoldStep;
                status = TerritoryCaptureStatus.Short;

                if (region.FreeShort >= FreeGiveUp)
                {
                    StopFreeing(region);
                    TellFaction(owner, Loc.GetString("territory-radio-free-stopped", ("area", areaName)));
                    continue;
                }
            }
            else if (owners >= freers)
            {
                region.FreeShort = TimeSpan.Zero;
                status = TerritoryCaptureStatus.Paused;
            }
            else
            {
                region.FreeShort = TimeSpan.Zero;
                region.FreeHeld += HoldStep;
                status = TerritoryCaptureStatus.Holding;
            }

            if (region.FreeHeld >= FreeTime)
            {
                TellFaction(owner, Loc.GetString("territory-radio-free-lost", ("faction", FactionName(freer)), ("area", areaName)));
                TellFaction(freer, Loc.GetString("territory-radio-free-done", ("owner", FactionName(owner)), ("area", areaName)));

                // deleting the banner runs the normal shutdown, which frees the area
                var banner = region.Banner;
                StopFreeing(region);
                QueueDel(banner);
                continue;
            }

            if (!TryComp<TerritoryCaptureComponent>(region.Banner, out var capture))
                continue;

            capture.Progress = (float) (region.FreeHeld.TotalSeconds / FreeTime.TotalSeconds);
            capture.Count = freers;
            capture.Status = status;
            Dirty(region.Banner, capture);
        }
    }

    private void StartFreeing(Region region, string owner, string freer, string areaName, Color color)
    {
        region.Freer = freer;
        region.FreeHeld = TimeSpan.Zero;
        region.FreeShort = TimeSpan.Zero;

        // same circle and bar as a capture, in the attacking faction's colour
        var capture = EnsureComp<TerritoryCaptureComponent>(region.Banner);
        capture.Radius = CaptureRadius;
        capture.Color = color;
        capture.Needed = MinForce;
        capture.FactionName = FactionName(freer);
        capture.Progress = 0f;
        capture.Count = 0;
        capture.Status = TerritoryCaptureStatus.Short;
        Dirty(region.Banner, capture);

        var minutes = (int) FreeTime.TotalMinutes;
        _popup.PopupEntity(Loc.GetString("territory-free-started", ("needed", MinForce), ("faction", FactionName(freer)),
            ("minutes", minutes)), region.Banner, PopupType.Medium);
        TellFaction(owner, Loc.GetString("territory-radio-free-alert", ("faction", FactionName(freer)),
            ("area", areaName), ("minutes", minutes)));
        TellFaction(freer, Loc.GetString("territory-radio-free-started", ("owner", FactionName(owner)),
            ("area", areaName), ("needed", MinForce), ("minutes", minutes)));
    }

    private void StopFreeing(Region region)
    {
        region.Freer = null;
        region.FreeHeld = TimeSpan.Zero;
        region.FreeShort = TimeSpan.Zero;

        if (region.Banner != EntityUid.Invalid && !TerminatingOrDeleted(region.Banner))
            RemComp<TerritoryCaptureComponent>(region.Banner);
    }

    // how many of each faction stand in a banner circle. Same rules as the capture count, alive, not cuffed
    // and not stealthed
    private Dictionary<string, int> CountFactionsAround(MapCoordinates center)
    {
        var counts = new Dictionary<string, int>();
        const float rangeSquared = CaptureRadius * CaptureRadius;

        var query = EntityQueryEnumerator<ActorComponent, NpcFactionMemberComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out _, out var xform))
        {
            if (xform.MapID != center.MapId || !_mobState.IsAlive(uid))
                continue;

            if (TryComp<CuffableComponent>(uid, out var cuffs) && cuffs.CuffedHandCount > 0)
                continue;

            if (HasComp<StealthBoyActiveComponent>(uid))
                continue;

            if ((_transform.GetMapCoordinates(uid, xform).Position - center.Position).LengthSquared() > rangeSquared)
                continue;

            if (GetFaction(uid) is { } faction)
                counts[faction] = counts.GetValueOrDefault(faction) + 1;
        }

        return counts;
    }
}
