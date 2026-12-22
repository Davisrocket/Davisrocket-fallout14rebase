using Robust.Shared.Serialization;

namespace Content.Shared._ft14.TribalHunt;

/// <summary>
/// Full tribal hunt UI state snapshot sent from the server.
/// </summary>
[Serializable, NetSerializable]
public sealed class TribalHuntUiState
{
    public bool Active;
    public int Offered;
    public int Required;
    // #Cythisiax Changed - when the current stage ends, the client counts down by itself
    public TimeSpan EndsAt;
    public string StatusText = string.Empty;
    public string CoordinatesText = string.Empty;
    public bool CoordinatesKnown;
    public bool JoinWindowOpen;
    public bool CanJoin;
    public bool IsJoined;
    public int JoinedHunters;

    // #Cythisiax Added - what the hunt is after and what it pays
    public string PreyName = string.Empty;
    public int RewardPercent;
    public int RewardSeconds;

    // war party weight so far, and the weight that brings the legendary beast (0 means do not show it)
    public int PartyWeight;
    public int BeastWeight;
}

/// <summary>
/// Server -> client tribal hunt UI update event.
/// </summary>
[Serializable, NetSerializable]
public sealed class TribalHuntUiUpdateEvent : EntityEventArgs
{
    public TribalHuntUiState State = new();
}

/// <summary>
/// Client -> server request to join the currently gathering tribal hunt.
/// </summary>
[Serializable, NetSerializable]
public sealed class TribalHuntJoinRequestEvent : EntityEventArgs;

/// <summary>
/// Server -> client request to toggle the hunt tracker GUI.
/// </summary>
[Serializable, NetSerializable]
public sealed class TribalHuntToggleWindowEvent : EntityEventArgs;