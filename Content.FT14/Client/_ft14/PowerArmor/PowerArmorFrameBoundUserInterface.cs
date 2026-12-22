// #Cythisiax Added - Opens the power armour frame parts window and passes its clicks on.
using Content.Shared._ft14.PowerArmor.Frame;
using Content.Shared.Hands.EntitySystems;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._ft14.PowerArmor;

[UsedImplicitly]
public sealed class PowerArmorFrameBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private PowerArmorFrameWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<PowerArmorFrameWindow>();
        _window.SetFrame(Owner);
        _window.SlotPressed += slot => SendPredictedMessage(new PowerArmorSlotMessage(slot));
        _window.CorePressed += () => SendPredictedMessage(new PowerArmorCoreMessage());
        _window.DockPressed += () => SendPredictedMessage(new PowerArmorDockMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is PowerArmorFrameUiState frameState)
            _window?.ShowState(frameState, EntMan, HeldSlots(), IsPilot());
    }

    private bool IsPilot()
    {
        return PlayerManager.LocalEntity is { } player
               && EntMan.TryGetComponent<PowerArmorPilotComponent>(player, out var pilot)
               && pilot.Frame == Owner;
    }

    // The slots the parts in the player's hands would fit, so the window can point them out.
    private HashSet<PowerArmorPartSlot> HeldSlots()
    {
        var result = new HashSet<PowerArmorPartSlot>();
        if (PlayerManager.LocalEntity is not { } player)
            return result;

        foreach (var held in EntMan.System<SharedHandsSystem>().EnumerateHeld(player))
        {
            if (EntMan.TryGetComponent<PowerArmorPartComponent>(held, out var part))
                result.Add(part.Slot);
        }

        return result;
    }
}
