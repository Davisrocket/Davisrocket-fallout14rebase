// #Cythisiax Added - port of the fork's N14RuleSystem onto Wizden's GameRuleSystem (now in Content.Shared).
// The fork's faction kill/steal routing was already disabled there and is not ported.
using Content.Server.Mind;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Rules;

namespace Content.Server._ft14.GameTicking;

public sealed partial class Fallout14RuleSystem : GameRuleSystem<Fallout14RuleComponent>
{
    [Dependency] private MindSystem _mind = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnSpawnComplete);
    }

    private void OnSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        var query = QueryActiveRules();
        if (!query.MoveNext(out _, out var rule, out _, out _))
            return;

        if (!_mind.TryGetMind(args.Player.UserId, out var mindId, out var mind))
            return;

        // A respawned or re-entering player keeps the objectives they already have.
        if (mind.Objectives.Count > 0)
            return;

        // #Cythisiax Fixed - the fork never defined its SurviveObjective, so players had no objectives on live; giving "Survive" to everyone showed traitor-style objectives in the character window
        // _mind.TryAddObjective(mindId.Value, mind, rule.Objective);
    }
}
