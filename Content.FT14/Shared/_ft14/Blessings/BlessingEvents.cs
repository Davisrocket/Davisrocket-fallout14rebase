using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Blessings;

/// <summary>Pray over everyone around the priest.</summary>
public sealed partial class BlessingActionEvent : InstantActionEvent
{
    [DataField(required: true)]
    public ProtoId<BlessingPrototype> Blessing;
}

/// <summary>Pray over one person next to the priest.</summary>
public sealed partial class BlessingTargetActionEvent : EntityTargetActionEvent
{
    [DataField(required: true)]
    public ProtoId<BlessingPrototype> Blessing;
}

[Serializable, NetSerializable]
public sealed partial class BlessingDoAfterEvent : DoAfterEvent
{
    [DataField]
    public string Blessing = string.Empty;

    /// <summary>The action used, so an interrupted prayer can refund its cooldown.</summary>
    [DataField]
    public NetEntity Action;

    private BlessingDoAfterEvent() { }

    public BlessingDoAfterEvent(string blessing, NetEntity action)
    {
        Blessing = blessing;
        Action = action;
    }

    public override DoAfterEvent Clone() => this;
}
