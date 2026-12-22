// #Cythisiax Added - Fallout14 SPECIAL stats on the character profile (fork #Misfits Add), as a partial of Wizden's profile
using Content.Shared._ft14.Special;

namespace Content.Shared.Preferences;

public sealed partial class HumanoidCharacterProfile
{
    /// <summary>The character's SPECIAL point allocation; always valid (see <see cref="SpecialProfile.EnsureValid"/>).</summary>
    [DataField]
    public SpecialProfile Special { get; private set; } = SpecialProfile.Default();

    public HumanoidCharacterProfile WithSpecial(SpecialProfile special) =>
        new(this) { Special = SpecialProfile.EnsureValid(special) };

    private bool SpecialEquals(HumanoidCharacterProfile other) =>
        SpecialProfile.EnsureValid(Special).MemberwiseEquals(SpecialProfile.EnsureValid(other.Special));

    private void EnsureSpecialValid()
    {
        Special = SpecialProfile.EnsureValid(Special);
    }
}
