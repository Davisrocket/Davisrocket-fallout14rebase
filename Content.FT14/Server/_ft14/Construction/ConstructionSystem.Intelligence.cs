// #Cythisiax Added - ported from fork Content.Server/Construction/ConstructionSystem.cs: INT decides if and how fast you build
using Content.Shared._ft14.Special;

namespace Content.Server.Construction;

public sealed partial class ConstructionSystem
{
    [Dependency] private SharedSpecialSystem _special = default!;

    /// <summary>
    /// How long a building step takes this user. Smarter is faster, down to a tenth of the time.
    /// </summary>
    private float GetIntelligenceConstructionDelay(EntityUid user, float baseDelay)
    {
        if (baseDelay <= 0f)
            return baseDelay;

        var fromAverage = _special.GetEffective(user, SpecialStat.Intelligence) - SpecialProfile.DefaultValue;
        var multiplier = 1f - fromAverage * (fromAverage >= 0 ? 0.1f : 0.15f);
        return baseDelay * MathF.Max(0.1f, multiplier);
    }

    /// <summary>
    /// False, with a popup, if the user has the lowest possible Intelligence. Machines and ghosts have no SPECIAL
    /// stats and count as average.
    /// </summary>
    private bool CanCraftWithIntelligence(EntityUid user)
    {
        if (_special.GetEffective(user, SpecialStat.Intelligence) > SpecialProfile.Minimum)
            return true;

        _popup.PopupEntity(Loc.GetString("construction-system-construct-too-low-intelligence"), user, user);
        return false;
    }
}
