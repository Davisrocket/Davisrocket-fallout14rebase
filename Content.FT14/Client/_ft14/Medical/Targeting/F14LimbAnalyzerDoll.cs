// #Cythisiax Added - limb targeting and limb damage on Wizden nubody, reworked from the fork's Shitmed targeting
// (Content.*/_Shitmed/Targeting, SharedBodySystem.Targeting/Parts). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared._ft14.Medical.Targeting;
using Robust.Client.UserInterface;

namespace Content.Client._ft14.Medical.Targeting;

/// <summary>The scanned patient's limbs on the health analyzer.</summary>
public sealed class F14LimbAnalyzerDoll : F14LimbDoll
{
    // Right under the patient's vitals.
    private const int ChildIndex = 2;

    private F14LimbAnalyzerDoll() : base(96)
    {
        HorizontalAlignment = HAlignment.Center;
    }

    /// <summary>Adds the doll to the analyzer the first time, then keeps it on the scanned patient.</summary>
    public static void Show(Control analyzer, NetEntity? target, bool scanMode)
    {
        F14LimbAnalyzerDoll? doll = null;
        foreach (var child in analyzer.Children)
        {
            if (child is F14LimbAnalyzerDoll found)
            {
                doll = found;
                break;
            }
        }

        if (doll == null)
        {
            doll = new F14LimbAnalyzerDoll();
            analyzer.AddChild(doll);
            doll.SetPositionInParent(Math.Min(ChildIndex, analyzer.ChildCount - 1));
        }

        var entities = IoCManager.Resolve<IEntityManager>();
        if (!scanMode
            || !entities.System<F14TargetingClientSystem>().Enabled
            || !entities.TryGetEntity(target, out var patient)
            || !entities.TryGetComponent<F14TargetingComponent>(patient, out var targeting))
        {
            doll.Visible = false;
            return;
        }

        doll.Visible = true;
        doll.SetStatus(targeting.Status);
    }
}
