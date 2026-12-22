using Content.Client.UserInterface.Controls;
using Content.Shared._ft14.TreeOfLife;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._ft14.TreeOfLife;

[UsedImplicitly]
public sealed class TreeOfLifeRitesBoundUserInterface : BoundUserInterface
{
    private TreeOfLifeRitesWindow? _window;

    public TreeOfLifeRitesBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<TreeOfLifeRitesWindow>();
        _window.SelectRite += rite => SendMessage(new TreeOfLifeSelectRiteMessage(rite));
        // #Cythisiax Added - offerings and laws
        _window.AskOffering += () => SendMessage(new TreeOfLifeAskOfferingMessage());
        _window.AddLaw += text => SendMessage(new TreeOfLifeAddLawMessage(text));
        _window.RemoveLaw += index => SendMessage(new TreeOfLifeRemoveLawMessage(index));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is TreeOfLifeRitesState ritesState)
            _window?.SetState(ritesState);
    }
}
