// #Cythisiax Added - the fork edited Wizden's client StationAiSystem to end the "move selected NPCs" targeting mode when the
// server reports that every selected unit has a destination (StationAiNpcMoveTargetingFinishedEvent). Here it is its own
// client system. Promoted: it calls ActionUIController.StopTargetingIfEvent, which is now added to Wizden's ActionUIController
// (annotated, needs-16b #2).
using Content.Client.UserInterface.Systems.Actions;
using Content.Shared._ft14.Silicon;
using Robust.Client.UserInterface;

namespace Content.Client._ft14.Silicon;

public sealed partial class StationAiNpcMoveTargetingClientSystem : EntitySystem
{
    [Dependency] private IUserInterfaceManager _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<StationAiNpcMoveTargetingFinishedEvent>(OnMoveTargetingFinished);
    }

    private void OnMoveTargetingFinished(StationAiNpcMoveTargetingFinishedEvent ev)
    {
        _ui.GetUIController<ActionUIController>()
            .StopTargetingIfEvent<StationAiMoveSelectedNpcsActionEvent>();
    }
}
