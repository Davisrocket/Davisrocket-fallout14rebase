// #Cythisiax Added - ported from fork SharedScopeSystem perception gate (_special.HasRequirement on Perception).
using Content.Shared._ft14.Special;

namespace Content.Shared._ft14.Scope;

/// <summary>
/// Answers <see cref="ScopePerceptionCheckEvent"/>: cancels scoping when the user's SPECIAL Perception
/// is below the scope's required Perception. Users that do not use SPECIAL stats (ghosts and the like) are not gated.
/// </summary>
public sealed partial class ScopePerceptionSystem : EntitySystem
{
    [Dependency] private SharedSpecialSystem _special = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ScopePerceptionCheckEvent>(OnPerceptionCheck);
    }

    private void OnPerceptionCheck(ref ScopePerceptionCheckEvent args)
    {
        if (!_special.UsesSpecialStats(args.User))
            return;

        if (!_special.HasRequirement(args.User, SpecialStat.Perception, args.Required))
            args.Cancelled = true;
    }
}
