// #Cythisiax Added - The conductor's console on the train opens the same train panel admins get in the Staff tab.
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Maths;

namespace Content.Client._ft14.Train;

/// <summary>
/// Opens a window with the train panel in it, tied to this console so the server knows it's the conductor pressing.
/// </summary>
[UsedImplicitly]
public sealed partial class TrainConsoleBoundUserInterface : BoundUserInterface
{
    private DefaultWindow? _window;

    public TrainConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<DefaultWindow>();
        _window.Title = Loc.GetString("train-console-title");
        _window.MinSize = new System.Numerics.Vector2(560, 300);

        var panel = new TrainPanel
        {
            Console = EntMan.GetNetEntity(Owner),
            Margin = new Thickness(8),
        };
        _window.Contents.AddChild(panel);
    }
}
