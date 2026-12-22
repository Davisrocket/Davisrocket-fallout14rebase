// #Cythisiax Added - limb damage values on the health analyzer
using Content.Shared._ft14.Medical.Targeting;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client._ft14.Medical.Targeting;

/// <summary>The damage on each hurt limb of the scanned patient, listed under the limb doll on the health analyzer.</summary>
public sealed class F14LimbAnalyzerValues : BoxContainer
{
    // Under the vitals and the doll.
    private const int ChildIndex = 3;

    private NetEntity? _target;

    private F14LimbAnalyzerValues()
    {
        Orientation = LayoutOrientation.Vertical;
    }

    /// <summary>Adds the list to the analyzer the first time, then keeps it on the scanned patient.</summary>
    public static void Show(
        Control analyzer,
        NetEntity? target,
        bool scanMode,
        Dictionary<F14TargetZone, Dictionary<ProtoId<DamageTypePrototype>, FixedPoint2>>? limbs)
    {
        F14LimbAnalyzerValues? list = null;
        foreach (var child in analyzer.Children)
        {
            if (child is F14LimbAnalyzerValues found)
            {
                list = found;
                break;
            }
        }

        if (list == null)
        {
            list = new F14LimbAnalyzerValues();
            analyzer.AddChild(list);
            list.SetPositionInParent(Math.Min(ChildIndex, analyzer.ChildCount - 1));
        }

        list.Visible = scanMode;

        // Predicted states carry no limbs: keep the server's last list for the same patient.
        if (limbs == null && list._target == target)
            return;

        list._target = target;
        list.RemoveAllChildren();

        if (limbs == null)
            return;

        var prototypes = IoCManager.Resolve<IPrototypeManager>();
        for (var zone = F14TargetZone.Head; zone <= F14TargetZone.FootRight; zone++)
        {
            if (!limbs.TryGetValue(zone, out var damage))
                continue;

            var total = FixedPoint2.Zero;
            var types = new List<string>();
            foreach (var (type, value) in damage)
            {
                total += value;
                types.Add(Loc.GetString("health-analyzer-window-damage-type-text",
                    ("damageType", prototypes.Index(type).LocalizedName),
                    ("amount", value)));
            }

            list.AddChild(new RichTextLabel
            {
                Text = Loc.GetString("f14-health-analyzer-limb",
                    ("limb", Loc.GetString(ZoneName(zone))),
                    ("amount", total),
                    ("types", string.Join(", ", types))),
                MaxWidth = 300,
            });
        }
    }

    private static string ZoneName(F14TargetZone zone)
    {
        return zone switch
        {
            F14TargetZone.Head => "f14-health-analyzer-zone-head",
            F14TargetZone.ArmLeft => "f14-health-analyzer-zone-left-arm",
            F14TargetZone.HandLeft => "f14-health-analyzer-zone-left-hand",
            F14TargetZone.ArmRight => "f14-health-analyzer-zone-right-arm",
            F14TargetZone.HandRight => "f14-health-analyzer-zone-right-hand",
            F14TargetZone.LegLeft => "f14-health-analyzer-zone-left-leg",
            F14TargetZone.FootLeft => "f14-health-analyzer-zone-left-foot",
            F14TargetZone.LegRight => "f14-health-analyzer-zone-right-leg",
            F14TargetZone.FootRight => "f14-health-analyzer-zone-right-foot",
            _ => "f14-health-analyzer-zone-torso",
        };
    }
}
