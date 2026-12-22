using Robust.Shared.Prototypes;
// Handles the missile launch WorldTargetAction for player-controlled Sentry Bot chassis.
// When activated, the system enters a targeting phase: an area-wide emote announces
// "TARGETING", then after a configurable delay the missile fires and a "MISSILE LAUNCHED"
// emote broadcasts. Nearby entities see a "MISSILE LOCK DETECTED" warning popup.

using System.Numerics; // #Cythisiax Added - needed for the missile sway math
using Content.Server.Chat.Systems;
using Content.Server.Explosion.EntitySystems; // #Cythisiax Added - detonate at the aimed spot
using Content.Server._ft14.Robot.SentryBot.Fuel; // #Cythisiax Added - missiles burn fusion core charge
using Content.Shared.Mobs.Systems; // #Cythisiax Added - dead or downed bots cannot fire
using Content.Shared.Standing; // #Cythisiax Added
using Content.Shared._ft14.Robot;
using Content.Shared._ft14.Robot.SentryBot.Fuel; // #Cythisiax Added - no missiles on an empty fusion core
using Content.Shared.Actions;
using Content.Shared.Actions.Components; // #Cythisiax Added - ActionComponent.UseDelay for the cooldown
using Content.Shared.CombatMode; // #Cythisiax Added - missiles need combat mode on
using Content.Shared.Chat;
using Content.Shared.Popups;
using Content.Shared.Projectiles; // #Cythisiax Added - read the missile sprite angle
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Random; // #Cythisiax Added - random sway phase per missile
using Robust.Shared.Timing;

namespace Content.Server._ft14.Robot;

public sealed partial class SentryBotMissileLauncherSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedMapSystem _mapManager = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ChatSystem _chat = default!;
    // #Cythisiax Added - for the aimed spot blast and the dead or downed checks
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private SentryBotFuelSystem _fuel = default!;
    [Dependency] private SharedCombatModeSystem _combatMode = default!; // #Cythisiax Added - missiles need combat mode on
    [Dependency] private IRobustRandom _random = default!; // #Cythisiax Added - for the sway phase

    private const string MissilePrototype = "MisfitsProjectileSentryMicroMissile"; // #Cythisiax Edited - its own small micro missile so rocket launchers keep their big one
    private const float WarningRange = 6f;
    // #Cythisiax Edited - was 12, halved so the micro missile is slow to land
    private const float MissileSpeed = 6f;
    // #Cythisiax Added - how far the missile swings side to side in radians, and how fast it swings
    private const float MissileSwayAngle = 0.35f;
    private const float MissileSwayRate = 4f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SentryBotChassisComponent, MapInitEvent>(OnChassisMapInit); // #Cythisiax Fixed - actions on MapInit (engine 299 logs an error otherwise)
        SubscribeLocalEvent<SentryBotChassisComponent, SentryBotMissileLaunchEvent>(OnMissileLaunch);
    }

    private static readonly EntProtoId MissileLaunchAction = "ActionSentryBotMissileLaunch"; // Wizden analyzer RA0033: no literal action ids

    private void OnChassisMapInit(EntityUid uid, SentryBotChassisComponent comp, MapInitEvent args)
    {
        _actions.AddAction(uid, ref comp.MissileLaunchActionEntity, MissileLaunchAction);
    }

    private void OnMissileLaunch(EntityUid uid, SentryBotChassisComponent comp, SentryBotMissileLaunchEvent args)
    {
        if (args.Handled)
            return;

        // #Cythisiax Edited - a wrecked or knocked down bot cannot lock on, and the click does not use up the cooldown
        if (!CanFire(uid))
            return;

        // #Cythisiax Added - missiles stay locked unless combat mode is on, same as the guns
        if (!_combatMode.IsInCombatMode(uid))
        {
            _popup.PopupEntity(Loc.GetString("sentrybot-combat-lock-popup"), uid, uid, PopupType.Small);
            return;
        }

        // #Cythisiax Edited - pressing the action again during the lock on cancels the pending shot
        if (comp.IsTargeting)
        {
            CancelPendingLaunch(uid, comp);
            return;
        }

        // #Cythisiax Edited - Handled is no longer set here, so the cooldown does not start until the missile flies.
        // If it were set, the cooldown would block the cancel press.

        // Enter targeting phase — store the target and start the delay.
        comp.IsTargeting = true;
        comp.TargetCoords = args.Target;
        comp.MissileLaunchTime = _timing.CurTime + TimeSpan.FromSeconds(comp.TargetingDelay);

        // Area-wide emote: announce targeting lock-on.
        _chat.TrySendInGameICMessage(
            uid,
            Loc.GetString("sentrybot-targeting-emote"),
            InGameICChatType.Emote,
            ChatTransmitRange.Normal,
            ignoreActionBlocker: true);

        // Warn entities near the target location.
        var nearbyEntities = _lookup.GetEntitiesInRange(args.Target, WarningRange);
        foreach (var nearby in nearbyEntities)
        {
            if (nearby == uid)
                continue;

            _popup.PopupEntity(
                Loc.GetString("sentrybot-missile-lock-warning"),
                nearby,
                nearby,
                PopupType.LargeCaution);
        }
    }

    // #Misfits Tweak - Gate missile launch polling to 0.5 Hz; the targeting delay is
    // seconds-scale and uses IGameTiming.CurTime so no drift occurs.
    private float _missileAccumulator;
    private const float MissileUpdateInterval = 0.5f;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // #Cythisiax Added - checked every tick, a missile moves 12 tiles a second
        UpdateGuidedMissiles();

        _missileAccumulator += frameTime;
        if (_missileAccumulator < MissileUpdateInterval)
            return;
        _missileAccumulator -= MissileUpdateInterval;

        var query = EntityQueryEnumerator<SentryBotChassisComponent>();

        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.IsTargeting)
                continue;

            if (_timing.CurTime < comp.MissileLaunchTime)
                continue;

            // Targeting delay has elapsed — fire the missile.
            comp.IsTargeting = false;

            // #Cythisiax Added - the bot died or got knocked down during the lock on, so nothing fires
            if (!CanFire(uid))
                continue;

            var xform = Transform(uid);
            var fromCoords = xform.Coordinates;

            // Area-wide emote: announce missile launch.
            _chat.TrySendInGameICMessage(
                uid,
                Loc.GetString("sentrybot-missile-launched-emote"),
                InGameICChatType.Emote,
                ChatTransmitRange.Normal,
                ignoreActionBlocker: true);

            // Spawn the missile projectile and fire toward the stored target.
            var fromMap = fromCoords.ToMap(EntityManager, _transform);
            var spawnCoords = _mapManager.TryFindGridAt(fromMap, out var gridUid, out _)
                ? fromCoords.WithEntityId(gridUid, EntityManager)
                : new EntityCoordinates(_mapManager.GetMap(fromMap.MapId), fromMap.Position);

            var missile = Spawn(MissilePrototype, spawnCoords);
            var userVelocity = _physics.GetMapLinearVelocity(uid);
            var direction = comp.TargetCoords.ToMapPos(EntityManager, _transform)
                          - spawnCoords.ToMapPos(EntityManager, _transform);

            _gun.ShootProjectile(missile, direction, userVelocity, uid, uid, MissileSpeed);
            _fuel.SpendMissile(uid); // #Cythisiax Added

            // #Cythisiax Added - the action cooldown starts now that the missile really flies
            StartMissileCooldown(comp);

            // #Cythisiax Added - remember how far away the aimed spot was so the missile goes off right there
            var guided = EnsureComp<SentryBotGuidedMissileComponent>(missile);
            guided.Map = fromMap.MapId;
            guided.Start = _transform.GetMapCoordinates(missile).Position;
            guided.Distance = MathF.Max(1f, direction.Length());
            // #Cythisiax Added - the aim line and speed the sway is built on, plus a random start point for the sway
            guided.Heading = direction / MathF.Max(0.001f, direction.Length());
            guided.Speed = MissileSpeed;
            guided.SwayPhase = _random.NextFloat() * MathF.Tau;
        }
    }

    // #Cythisiax Added - stops a pending shot, a cancel does not use up the cooldown
    private void CancelPendingLaunch(EntityUid uid, SentryBotChassisComponent comp)
    {
        comp.IsTargeting = false;

        _popup.PopupEntity(Loc.GetString("sentrybot-missile-cancelled"), uid, uid, PopupType.Small);
    }

    // #Cythisiax Added - puts the launch action on cooldown for its full use delay
    private void StartMissileCooldown(SentryBotChassisComponent comp)
    {
        if (comp.MissileLaunchActionEntity is not { } action ||
            !TryComp<ActionComponent>(action, out var actionComp) ||
            actionComp.UseDelay is not { } delay)
        {
            return;
        }

        _actions.SetCooldown(action, delay);
    }

    // #Cythisiax Added - true while the bot is alive and standing
    private bool CanFire(EntityUid uid)
    {
        if (_fuel.IsOffline(uid)) // #Cythisiax Edited - also locked when the fusion core is pulled out
            return false;

        return _mobState.IsAlive(uid) && !_standing.IsDown(uid);
    }

    // #Cythisiax Added - any missile that has flown as far as its aimed spot blows up where it is
    private void UpdateGuidedMissiles()
    {
        var query = EntityQueryEnumerator<SentryBotGuidedMissileComponent, TransformComponent>();
        while (query.MoveNext(out var missile, out var guided, out var xform))
        {
            if (TerminatingOrDeleted(missile))
                continue;

            var pos = _transform.GetMapCoordinates(missile, xform);
            if (pos.MapId != guided.Map)
                continue;

            // #Cythisiax Added - sway the flight path side to side around the aim line, speed stays the same
            var sway = MathF.Sin((float) _timing.CurTime.TotalSeconds * MissileSwayRate + guided.SwayPhase) * MissileSwayAngle;
            var swayCos = MathF.Cos(sway);
            var swaySin = MathF.Sin(sway);
            var heading = guided.Heading;
            var swayed = new Vector2(heading.X * swayCos - heading.Y * swaySin, heading.X * swaySin + heading.Y * swayCos);
            _physics.SetLinearVelocity(missile, swayed * guided.Speed);
            // #Cythisiax Added - turn the missile sprite to follow its wobble
            var spriteOffset = TryComp<ProjectileComponent>(missile, out var proj) ? proj.Angle : Angle.Zero;
            _transform.SetWorldRotationNoLerp(missile, swayed.ToWorldAngle() + spriteOffset);

            if ((pos.Position - guided.Start).Length() < guided.Distance)
                continue;

            RemComp<SentryBotGuidedMissileComponent>(missile);
            _explosion.TriggerExplosive(missile);
        }
    }
}
