// #Cythisiax Added - ported from fork (no fork counterpart; staged copy kept)
// #Cythisiax Added - the Yes or No window shown before a Capture goes through, so it's always a clear act of war.
// Also used before a flag gets placed, to say plainly that placing one alone doesn't allow KOS
using System;
using Content.Server.EUI;
using Content.Shared._ft14.Territory;
using Content.Shared.Eui;

namespace Content.Server._ft14.Territory;

public sealed class TerritoryCaptureConfirmEui : BaseEui
{
    private readonly string _title;
    private readonly string _text;
    private readonly Action<bool> _answer;
    private bool _answered;

    public TerritoryCaptureConfirmEui(string title, string text, Action<bool> answer)
    {
        _title = title;
        _text = text;
        _answer = answer;
    }

    public override void Opened()
    {
        base.Opened();
        StateDirty();
    }

    public override EuiStateBase GetNewState()
    {
        return new TerritoryCaptureConfirmState(_title, _text);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (msg is TerritoryCaptureConfirmMessage choice)
            Answer(choice.Accept);

        Close();
    }

    // closing the window any other way, or leaving the game, counts as No
    public override void Closed()
    {
        base.Closed();
        Answer(false);
    }

    private void Answer(bool accept)
    {
        if (_answered)
            return;

        _answered = true;
        _answer(accept);
    }
}
