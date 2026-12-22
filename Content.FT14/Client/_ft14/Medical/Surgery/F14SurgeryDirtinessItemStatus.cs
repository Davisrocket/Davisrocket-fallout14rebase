// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Client.UserInterface.Controls;
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared.FixedPoint;
using Content.Shared.Inventory;
using Robust.Client.UserInterface;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Client._ft14.Medical.Surgery;

/// <summary>
/// Cleanliness bar for a held item used in surgery, with a second part for the holder's gloves.
/// </summary>
public sealed class F14SurgeryDirtinessItemStatus : Control
{
    private static readonly Color SelfCleanColor = new(0xD1, 0xD5, 0xD9);
    private static readonly Color SelfDirtyColor = new(0xE9, 0x3D, 0x58);
    private static readonly Color GloveCleanColor = new(0xAB, 0xE9, 0xFB);
    private static readonly Color GloveDirtyColor = new(0xE9, 0x64, 0x3A);

    private readonly IEntityManager _entMan;
    private readonly EntityUid _uid;
    private readonly InventorySystem _inventory;
    private readonly SharedContainerSystem _container;
    private readonly SegmentedBarChart _bar;
    private FixedPoint2? _dirtiness;
    private FixedPoint2? _gloveDirtiness;

    public F14SurgeryDirtinessItemStatus(
        EntityUid uid,
        IEntityManager entMan,
        InventorySystem inventory,
        SharedContainerSystem container)
    {
        _uid = uid;
        _entMan = entMan;
        _inventory = inventory;
        _container = container;
        _bar = new SegmentedBarChart
        {
            HorizontalExpand = true,
            MinSize = new(10, 16),
            MaxHeight = 16,
            Margin = new Thickness(4),
        };
        AddChild(_bar);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (!_entMan.TryGetComponent<F14SurgeryDirtinessComponent>(_uid, out var comp))
            return;

        FixedPoint2? gloveDirtiness = null;
        if (_container.TryGetContainingContainer((_uid, null, null), out var container)
            && _inventory.TryGetSlotEntity(container.Owner, "gloves", out var gloves)
            && gloves != _uid)
        {
            gloveDirtiness = _entMan.TryGetComponent<F14SurgeryDirtinessComponent>(gloves.Value, out var gloveComp)
                ? gloveComp.Dirtiness
                : FixedPoint2.Zero;
        }

        if (_dirtiness == comp.Dirtiness && _gloveDirtiness == gloveDirtiness)
            return;

        _dirtiness = comp.Dirtiness;
        _gloveDirtiness = gloveDirtiness;

        _bar.Clear();

        var dirty = Math.Clamp(comp.Dirtiness.Float() / 100f, 0f, 1f);
        _bar.SetEntry("clean", 1f - dirty, SelfCleanColor);
        _bar.SetEntry("dirty", dirty, SelfDirtyColor);

        // Zero amounts drop the glove part again when the gloves come off.
        var gloveDirty = Math.Clamp((gloveDirtiness?.Float() ?? 0f) / 100f, 0f, 1f);
        _bar.SetEntry("gloves-clean", gloveDirtiness == null ? 0f : 1f - gloveDirty, GloveCleanColor);
        _bar.SetEntry("gloves-dirty", gloveDirty, GloveDirtyColor);
    }
}
