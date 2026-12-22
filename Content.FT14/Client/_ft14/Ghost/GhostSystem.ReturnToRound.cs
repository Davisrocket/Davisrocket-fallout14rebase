using Content.Shared._ft14.Ghost;

namespace Content.Client.Ghost
{
    public sealed partial class GhostSystem
    {
        public void ReturnToRound()
        {
            RaiseNetworkEvent(new GhostReturnToRoundRequest());
        }
    }
}
