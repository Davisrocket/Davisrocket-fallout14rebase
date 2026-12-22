// #Misfits Change /Add/ - Private do-style hunger and thirst ambience for player characters.
using Content.Server.Chat.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Nutrition.Prototypes;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Content.Shared.Stunnable;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Nutrition;

/// <summary>
/// Sends first-person, private do-style flavor text to player-controlled entities
/// when hunger and thirst cross into specific thresholds.
/// </summary>
public sealed partial class NeedFlavorTextSystem : EntitySystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SatiationSystem _satiation = default!;

    private readonly Dictionary<EntityUid, NeedLevel> _lastHungerThresholds = new();
    private readonly Dictionary<EntityUid, NeedLevel> _lastThirstThresholds = new();
    private readonly Dictionary<EntityUid, TimeSpan> _nextCollapseAttemptAt = new();

    // Misfits Tweak - Cooldown per entity to reduce flavortext spam when hovering near a threshold boundary.
    private readonly Dictionary<EntityUid, TimeSpan> _nextHungerFlavorAt = new();
    private readonly Dictionary<EntityUid, TimeSpan> _nextThirstFlavorAt = new();
    private static readonly TimeSpan FlavorTextCooldown = TimeSpan.FromMinutes(5);

    // #Misfits Fix: At 70+ players two EntityQueryEnumerator passes every tick add up to ~2800
    // component lookups/s. Gate the scan to 2 s — hunger/thirst thresholds change on a many-second
    // cadence so we will never miss a transition at this resolution.
    private float _scanTimer;
    private const float ScanInterval = 2f;

    private static readonly string[] HungerPeckishMessages =
    {
        "need-flavor-hunger-peckish-1",
        "need-flavor-hunger-peckish-2",
        "need-flavor-hunger-peckish-3",
        "need-flavor-hunger-peckish-4",
    };

    private static readonly string[] HungerStarvingMessages =
    {
        "need-flavor-hunger-starving-1",
        "need-flavor-hunger-starving-2",
        "need-flavor-hunger-starving-3",
        "need-flavor-hunger-starving-4",
    };

    private static readonly string[] ThirstThirstyMessages =
    {
        "need-flavor-thirst-thirsty-1",
        "need-flavor-thirst-thirsty-2",
        "need-flavor-thirst-thirsty-3",
        "need-flavor-thirst-thirsty-4",
    };

    private static readonly string[] ThirstParchedMessages =
    {
        "need-flavor-thirst-parched-1",
        "need-flavor-thirst-parched-2",
        "need-flavor-thirst-parched-3",
        "need-flavor-thirst-parched-4",
    };

    private static readonly string[] HungerDeadMessages =
    {
        "need-flavor-hunger-dead-1",
        "need-flavor-hunger-dead-2",
        "need-flavor-hunger-dead-3",
        "need-flavor-hunger-dead-4",
    };

    private static readonly string[] ThirstDeadMessages =
    {
        "need-flavor-thirst-dead-1",
        "need-flavor-thirst-dead-2",
        "need-flavor-thirst-dead-3",
        "need-flavor-thirst-dead-4",
    };

    // #Cythisiax Edited - Wizden replaced Hunger/ThirstComponent with SatiationComponent. The named thresholds of the
    // satiation prototypes map to three levels, anything above the first named threshold is not interesting.
    private enum NeedLevel : byte
    {
        None,
        Mild,
        Severe,
        Dead,
    }

    private static readonly Dictionary<SatiationValue, NeedLevel> HungerLevels = new()
    {
        ["Peckish"] = NeedLevel.Mild,
        ["Starving"] = NeedLevel.Severe,
        ["Dead"] = NeedLevel.Dead,
    };

    private static readonly Dictionary<SatiationValue, NeedLevel> ThirstLevels = new()
    {
        ["Thirsty"] = NeedLevel.Mild,
        ["Parched"] = NeedLevel.Severe,
        ["Dead"] = NeedLevel.Dead,
    };

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _scanTimer += frameTime;
        if (_scanTimer < ScanInterval)
            return;

        _scanTimer -= ScanInterval;

        var query = EntityQueryEnumerator<ActorComponent, SatiationComponent>();
        while (query.MoveNext(out var uid, out var actor, out var satiation))
        {
            if (ShouldSkip(uid, actor.PlayerSession))
                continue;

            var ent = new Entity<SatiationComponent>(uid, satiation);
            ProcessNeed(ent, actor.PlayerSession, SatiationSystem.Hunger, HungerLevels, _lastHungerThresholds,
                _nextHungerFlavorAt, GetHungerMessages);
            ProcessNeed(ent, actor.PlayerSession, SatiationSystem.Thirst, ThirstLevels, _lastThirstThresholds,
                _nextThirstFlavorAt, GetThirstMessages);
        }

        PruneGone();
    }

    /// <summary>
    /// The old subscriptions that cleaned the dictionaries were disabled in the fork, so forget entities that no longer exist here.
    /// </summary>
    private void PruneGone()
    {
        PruneGone(_lastHungerThresholds);
        PruneGone(_lastThirstThresholds);
        PruneGone(_nextCollapseAttemptAt);
        PruneGone(_nextHungerFlavorAt);
        PruneGone(_nextThirstFlavorAt);
    }

    private void PruneGone<T>(Dictionary<EntityUid, T> map)
    {
        if (map.Count == 0)
            return;

        List<EntityUid>? gone = null;
        foreach (var uid in map.Keys)
        {
            if (!Exists(uid) || TerminatingOrDeleted(uid))
                (gone ??= new()).Add(uid);
        }

        if (gone == null)
            return;

        foreach (var uid in gone)
            map.Remove(uid);
    }

    private bool ShouldSkip(EntityUid uid, ICommonSession session)
    {
        if (session.AttachedEntity != uid)
            return true;

        return TryComp<MobStateComponent>(uid, out var mobState) && _mobState.IsDead(uid, mobState);
    }

    private void ProcessNeed(
        Entity<SatiationComponent> ent,
        ICommonSession session,
        ProtoId<SatiationTypePrototype> type,
        Dictionary<SatiationValue, NeedLevel> levels,
        Dictionary<EntityUid, NeedLevel> lastLevels,
        Dictionary<EntityUid, TimeSpan> nextFlavorAt,
        Func<NeedLevel, string[]> getMessages)
    {
        // an entity without this satiation, or above every named threshold, is at no level
        var level = NeedLevel.None;
        if (_satiation.GetValueOrNull(ent, type) != null
            && _satiation.TryGetValueByThreshold(ent, type, levels, out var found, out _, out _))
        {
            level = found;
        }

        var uid = ent.Owner;
        if (lastLevels.TryAdd(uid, level))
        {
            if (level == NeedLevel.Dead)
                TryCauseCollapse(uid);

            return;
        }

        var previous = lastLevels[uid];
        if (previous != level)
        {
            lastLevels[uid] = level;

            if (level == NeedLevel.Dead)
            {
                TryCauseCollapse(uid);
                // Misfits Add - Fixed near-death self-emote fires once when the need enters the Dead threshold.
                SendNearDeathMessage(session);
            }

            if (level != NeedLevel.None)
                TrySendAmbientNeedMessage(uid, session, getMessages(level), nextFlavorAt);

            return;
        }

        if (level == NeedLevel.Dead)
            TryCauseCollapse(uid);
    }

    private void TryCauseCollapse(EntityUid uid)
    {
        if (_nextCollapseAttemptAt.TryGetValue(uid, out var nextAt) && _timing.CurTime < nextAt)
            return;

        _nextCollapseAttemptAt[uid] = _timing.CurTime + TimeSpan.FromSeconds(18);

        if (_random.Prob(0.18f))
            _stun.TryKnockdown(uid, TimeSpan.FromSeconds(2.5f), true);
    }

    // Misfits Tweak - Only send if the per-entity cooldown has elapsed; update the cooldown on success.
    private void TrySendAmbientNeedMessage(EntityUid uid, ICommonSession session, string[] messageKeys, Dictionary<EntityUid, TimeSpan> cooldownMap)
    {
        if (messageKeys.Length == 0)
            return;

        if (cooldownMap.TryGetValue(uid, out var nextAt) && _timing.CurTime < nextAt)
            return;

        cooldownMap[uid] = _timing.CurTime + FlavorTextCooldown;
        var text = Loc.GetString(_random.Pick(messageKeys));
        _chat.SendPrivateDoMessage(session, text);
    }

    /// <summary>
    /// Misfits Add - Sends the fixed near-death self-emote to the player only.
    /// Fires once when hunger or thirst first crosses into the Dead threshold.
    /// </summary>
    private void SendNearDeathMessage(ICommonSession session)
    {
        var text = Loc.GetString("need-flavor-near-death");
        _chat.SendPrivateDoMessage(session, text);
    }

    private static string[] GetHungerMessages(NeedLevel level)
    {
        return level switch
        {
            NeedLevel.Dead => HungerDeadMessages,
            NeedLevel.Severe => HungerStarvingMessages,
            NeedLevel.Mild => HungerPeckishMessages,
            _ => Array.Empty<string>(),
        };
    }

    private static string[] GetThirstMessages(NeedLevel level)
    {
        return level switch
        {
            NeedLevel.Dead => ThirstDeadMessages,
            NeedLevel.Severe => ThirstParchedMessages,
            NeedLevel.Mild => ThirstThirstyMessages,
            _ => Array.Empty<string>(),
        };
    }
}
