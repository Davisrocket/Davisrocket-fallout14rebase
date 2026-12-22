// #Cythisiax Added - ported from fork Content.Shared/_Misfits/Administration/WhitelistViewEuiState.cs
// Shared state and messages for the Whitelist Viewer EUI. Each entry is "ckey: job, job".
using Content.Shared.Eui;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Administration;

[Serializable, NetSerializable]
public sealed class WhitelistViewEuiState : EuiStateBase
{
    public List<string> WhitelistedCkeys;

    public WhitelistViewEuiState(List<string> whitelistedCkeys)
    {
        WhitelistedCkeys = whitelistedCkeys;
    }
}

[Serializable, NetSerializable]
public sealed class RequestWhitelistViewMessage : EuiMessageBase
{
}
