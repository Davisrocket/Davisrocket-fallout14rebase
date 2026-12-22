// #Cythisiax Added - Hooks the ATM machine up to its screen.
using Content.Shared._ft14.FactionTerminal;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._ft14.FactionTerminal;

[UsedImplicitly]
public sealed class AtmBoundUserInterface : BoundUserInterface
{
    private AtmWindow? _window;

    public AtmBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<AtmWindow>();
        _window.OnRefresh += () => SendMessage(new AtmRefreshMessage());
        _window.OnDeposit += () => SendMessage(new AtmDepositHeldMessage());
        _window.OnWithdraw += (currency, amount) => SendMessage(new AtmWithdrawMessage(currency, amount));
        _window.OnTransfer += (target, amount) => SendMessage(new AtmTransferMessage(target, amount));
        _window.OnExchange += (from, to, amount) => SendMessage(new AtmExchangeMessage(from, to, amount));

        // ask for the account as soon as the screen opens
        SendMessage(new AtmRefreshMessage());
    }

    // the server sends the account only to the one player, so it arrives as a message and not a state
    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is AtmStateMessage atmState)
            _window?.SetState(atmState);
    }
}
