namespace Content.Shared._ft14.Access;

/// <summary>
/// Raised on an ID card after its full name changes (the fork's EE event; Wizden has none).
/// Pet collars use it to rename the pet wearing the card.
/// </summary>
public sealed class IdCardFullNameChangedEvent(string? fullName) : EntityEventArgs
{
    public readonly string? FullName = fullName;
}
