// #Cythisiax Added - ported from fork Content.Client/JoinQueue/QueueState.cs
using Content.Shared._ft14.JoinQueue;
using Robust.Client.Audio;
using Robust.Client.Console;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Shared.Player;

namespace Content.Client._ft14.JoinQueue;

public sealed partial class QueueState : State
{
    [Dependency] private IUserInterfaceManager _userInterface = default!;
    [Dependency] private IClientConsoleHost _console = default!;
    [Dependency] private IEntityManager _entMan = default!;

    private const string JoinSoundPath = "/Audio/Effects/newplayerping.ogg";

    private QueueGui? _gui;

    protected override void Startup()
    {
        _gui = new QueueGui();
        _userInterface.StateRoot.AddChild(_gui);

        _gui.QuitPressed += OnQuitPressed;
    }

    protected override void Shutdown()
    {
        _gui!.QuitPressed -= OnQuitPressed;
        _gui.Dispose();

        Ding();
    }

    public void OnQueueUpdate(QueueUpdateMessage msg)
    {
        _gui?.UpdateInfo(msg.Total, msg.Position);
    }

    private void OnQuitPressed()
    {
        _console.ExecuteCommand("quit");
    }

    private void Ding()
    {
        if (_entMan.TrySystem<AudioSystem>(out var audio))
            audio.PlayGlobal(JoinSoundPath, Filter.Local(), false);
    }
}
