// #Cythisiax Added - ported from fork Content.Server/Lathe/LatheSystem.cs: too low INT keeps you off workbenches and lathes
using Content.Shared.Lathe;
using Content.Shared.Popups;
using Content.Shared.UserInterface;

namespace Content.Shared._ft14.Special;

/// <summary>
/// Stops characters with very low Intelligence from opening lathes and workbenches.
/// Anyone without SPECIAL stats, like ghosts, counts as average and gets in.
/// </summary>
public sealed partial class LatheIntelligenceSystem : EntitySystem
{
    /// <summary>
    /// Intelligence has to be above this to use a lathe, same as the fork.
    /// </summary>
    private const int TooLow = 3;

    [Dependency] private SharedSpecialSystem _special = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LatheComponent, ActivatableUIOpenAttemptEvent>(OnOpenAttempt);
    }

    private void OnOpenAttempt(Entity<LatheComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (args.Cancelled || _special.GetEffective(args.User, SpecialStat.Intelligence) > TooLow)
            return;

        args.Cancel();

        if (!args.Silent)
            _popup.PopupClient(Loc.GetString("construction-system-construct-too-low-intelligence"), ent, args.User);
    }
}
