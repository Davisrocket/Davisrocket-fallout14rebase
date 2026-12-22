// #Cythisiax Added - ported from fork Content.Shared/_Misfits/Administration/MisfitsAdminActivityMsg.cs
// Net message for opening the admin activity log from the Staff Panel
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Administration;

/// <summary>
/// Client → Server: request to open AdminLogsEui with its type filter preset to significant admin actions.
/// </summary>
[Serializable, NetSerializable]
public sealed class OpenAdminActivityLogMsg : EntityEventArgs
{
    // No fields — the server presets the hardcoded admin-action type filter.
}
