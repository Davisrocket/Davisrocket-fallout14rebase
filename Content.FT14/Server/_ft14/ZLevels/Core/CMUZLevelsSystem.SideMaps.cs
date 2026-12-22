// #Cythisiax Added - lets side maps like the Glowing Sea stack their own sky level, same as Wendover does.
// Carried over from the old fork's MZSystem.TryCreateSideMapNetwork onto the CMU z-level API.
namespace Content.Server._ft14.ZLevels.Core;

public sealed partial class CMUZLevelsSystem
{
    /// <summary>
    /// Stacks a side map and its sky maps into their own z-level network, so flying over them shows the ground below.
    /// Depth 0 is the ground, 1 and up are the skies. The maps go away with everything else at round restart.
    /// Returns false when z-levels are switched off on this server, or the maps could not be joined.
    /// </summary>
    public bool TryCreateSideMapNetwork(string name, Dictionary<EntityUid, int> mapDepths)
    {
        return TryCreateSideMapNetwork(name, mapDepths, out _);
    }

    // #Cythisiax Added - same thing, but hands back the network so it can be thrown away later
    public bool TryCreateSideMapNetwork(string name, Dictionary<EntityUid, int> mapDepths, out EntityUid network)
    {
        network = EntityUid.Invalid;
        if (!_zLevelsEnabled)
            return false;

        var created = CreateZNetwork();
        _meta.SetEntityName(created, $"Side map z-Network: {name}");

        if (TryAddMapsIntoZNetwork(created, mapDepths))
        {
            network = created.Owner;
            return true;
        }

        Del(created);
        return false;
    }

    // #Cythisiax Added - a side map thrown away mid round, like an old random town, lets go of its level network
    /// <summary>
    /// Deletes a side map's z-level network. CMU keeps no separate created-map list, and the network's shutdown
    /// detaches its maps by itself. The maps are deleted by whoever asked.
    /// </summary>
    public void RemoveSideMapNetwork(EntityUid network, IEnumerable<EntityUid> maps)
    {
        if (!TerminatingOrDeleted(network))
            QueueDel(network);
    }
}
