// #Cythisiax Added - server side of the robot picker popup
using Content.Server.Chat.Managers;
using Content.Server.EUI;
using Content.Shared._ft14.RobotSlots;
using Content.Shared.Eui;
using Content.Shared.Preferences;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.RobotSlots;

/// <summary>
/// The popup a player gets when they join a faction robot slot, before anything spawns.
/// It lists the robot bodies they may pick with a name for each, and spawns them once they hit join.
/// Closing it leaves them in the lobby.
/// </summary>
public sealed partial class RobotSlotPickerEui : BaseEui
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IChatManager _chat = default!;

    private readonly RobotSlotSystem _system;
    private readonly string _slotId;
    private readonly HumanoidCharacterProfile _character;
    private readonly EntityUid _station;
    private readonly string _jobId;
    private readonly bool _lateJoin;
    private readonly bool _silent;

    // The name shown for each body, kept so it doesn't change every time the popup refreshes
    private readonly Dictionary<int, string> _names = new();
    private bool _done;

    public RobotSlotPickerEui(RobotSlotSystem system, string slotId, HumanoidCharacterProfile character,
        EntityUid station, string jobId, bool lateJoin, bool silent)
    {
        IoCManager.InjectDependencies(this);
        _system = system;
        _slotId = slotId;
        _character = character;
        _station = station;
        _jobId = jobId;
        _lateJoin = lateJoin;
        _silent = silent;
    }

    public override void Opened()
    {
        base.Opened();
        StateDirty();
    }

    public override void Closed()
    {
        base.Closed();
        _system.PickerClosed(Player.UserId, this);
    }

    public override EuiStateBase GetNewState()
    {
        var title = Loc.GetString("robot-slot-picker-title");
        if (!_proto.TryIndex<RobotSlotPrototype>(_slotId, out var slot))
            return new RobotSlotPickerEuiState(title, new List<RobotSlotPickerEntry>());

        return new RobotSlotPickerEuiState(title, _system.BuildEntries(slot, Player, _character, _names));
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (_done || !_proto.TryIndex<RobotSlotPrototype>(_slotId, out var slot))
            return;

        switch (msg)
        {
            case RobotSlotRerollNameMessage reroll:
                if (reroll.Index < 0 || reroll.Index >= slot.AllChoices.Count)
                    return;

                _names[reroll.Index] = _system.RandomName(slot.AllChoices[reroll.Index], _character);
                StateDirty();
                break;

            case RobotSlotPickMessage pick:
                var error = _system.ConfirmPick(Player, slot, pick.Index, pick.Name, _character, _station, _jobId, _lateJoin, _silent);
                if (error != null)
                {
                    _chat.DispatchServerMessage(Player, error);
                    return;
                }

                _done = true;
                Close();
                break;
        }
    }
}
