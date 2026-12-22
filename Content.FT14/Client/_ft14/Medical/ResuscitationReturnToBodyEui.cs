// #Cythisiax Added - client half of the server's ResuscitationReturnToBodyEui. The server opens EUIs by class name, and with
// no client class of this name the "return to your body?" prompt never showed, so ghosted players could never be revived by smelling salts.
using Content.Client.Eui;
using Content.Client.Ghost.UI;
using Content.Shared.Ghost;
using JetBrains.Annotations;
using Robust.Client.Graphics;

namespace Content.Client._ft14.Medical;

[UsedImplicitly]
public sealed class ResuscitationReturnToBodyEui : BaseEui
{
    private readonly ReturnToBodyMenu _menu;

    public ResuscitationReturnToBodyEui()
    {
        _menu = new ReturnToBodyMenu();

        _menu.DenyButton.OnPressed += _ =>
        {
            SendMessage(new ReturnToBodyMessage(false));
            _menu.Close();
        };

        _menu.AcceptButton.OnPressed += _ =>
        {
            SendMessage(new ReturnToBodyMessage(true));
            _menu.Close();
        };
    }

    public override void Opened()
    {
        IoCManager.Resolve<IClyde>().RequestWindowAttention();
        _menu.OpenCentered();
    }

    public override void Closed()
    {
        base.Closed();

        SendMessage(new ReturnToBodyMessage(false));
        _menu.Close();
    }
}
