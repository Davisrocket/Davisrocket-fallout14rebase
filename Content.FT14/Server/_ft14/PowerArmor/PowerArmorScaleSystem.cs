using System.Numerics;
using Content.Shared._ft14.PowerArmor;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Sprite;

namespace Content.Server._ft14.PowerArmor;

/// <summary>
/// While power armour is worn, the wearer is its owner's body scale no longer: they are drawn at the
/// same size as the pilotable power armour mechs, so every suit looks the same size.
/// Holds the wearer's own scale and puts it back when the suit comes off.
/// </summary>
[RegisterComponent]
public sealed partial class PowerArmorScaleComponent : Component
{
    /// <summary>The wearer's own scale before the suit went on.</summary>
    [ViewVariables]
    public Vector2 Original = Vector2.One;

    /// <summary>The suit that set the scale.</summary>
    [ViewVariables]
    public EntityUid Suit;
}

public sealed partial class PowerArmorScaleSystem : EntitySystem
{
    [Dependency] private SharedScaleVisualsSystem _scale = default!;

    /// <summary>Matches the Sprite scale of the power armour mechs (powerarmor_mechs.yml).</summary>
    public static readonly Vector2 PowerArmorScale = new(1.2f, 1.2f);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<N14PowerArmorComponent, GotEquippedEvent>(OnEquipped);
        SubscribeLocalEvent<N14PowerArmorComponent, GotUnequippedEvent>(OnUnequipped);
    }

    private void OnEquipped(Entity<N14PowerArmorComponent> suit, ref GotEquippedEvent args)
    {
        if ((args.SlotFlags & SlotFlags.OUTERCLOTHING) == 0)
            return;

        var wearer = args.EquipTarget;
        if (TerminatingOrDeleted(wearer))
            return;

        if (!TryComp<PowerArmorScaleComponent>(wearer, out var held))
        {
            held = AddComp<PowerArmorScaleComponent>(wearer);
            held.Original = _scale.GetSpriteScale(wearer);
        }

        held.Suit = suit.Owner;
        _scale.SetSpriteScale(wearer, PowerArmorScale);
    }

    private void OnUnequipped(Entity<N14PowerArmorComponent> suit, ref GotUnequippedEvent args)
    {
        var wearer = args.EquipTarget;
        if (!TryComp<PowerArmorScaleComponent>(wearer, out var held) || held.Suit != suit.Owner)
            return;

        var original = held.Original;
        RemComp<PowerArmorScaleComponent>(wearer);

        if (TerminatingOrDeleted(wearer))
            return;

        _scale.SetSpriteScale(wearer, original);
    }

    /// <summary>
    /// Body scale arrives late (after a database read). When the wearer is already in power armour,
    /// keep it for when the suit comes off instead of shrinking the suit.
    /// </summary>
    public bool TryHoldBodyScale(EntityUid wearer, Vector2 scale)
    {
        if (!TryComp<PowerArmorScaleComponent>(wearer, out var held))
            return false;

        held.Original = scale;
        return true;
    }
}
