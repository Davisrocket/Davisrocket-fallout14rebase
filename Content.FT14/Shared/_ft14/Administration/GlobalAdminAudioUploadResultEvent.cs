using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Administration;

[Serializable, NetSerializable]
public sealed class GlobalAdminAudioUploadResultEvent : EntityEventArgs
{
    public bool Success { get; }
    public string Message { get; }

    public GlobalAdminAudioUploadResultEvent(bool success, string message)
    {
        Success = success;
        Message = message;
    }
}
