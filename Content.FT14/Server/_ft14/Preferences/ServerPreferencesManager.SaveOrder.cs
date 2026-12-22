// #Cythisiax Added - saves each player's characters one at a time. Two quick saves of the same character ran together,
// both tried to add the same jobs, and the database threw one of them away.
using System.Threading;
using System.Threading.Tasks;
using Robust.Shared.Network;

namespace Content.Server.Preferences.Managers;

public sealed partial class ServerPreferencesManager
{
    private readonly Dictionary<NetUserId, SemaphoreSlim> _saveOrder = new();

    private async Task SaveInOrder(NetUserId userId, Func<Task> save)
    {
        if (!_saveOrder.TryGetValue(userId, out var turn))
            _saveOrder[userId] = turn = new SemaphoreSlim(1, 1);

        await turn.WaitAsync();
        try
        {
            await save();
        }
        finally
        {
            turn.Release();
        }
    }
}
