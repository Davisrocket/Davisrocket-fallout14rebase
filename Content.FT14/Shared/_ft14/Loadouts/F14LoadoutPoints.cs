// #Cythisiax Added - Charisma gives or takes loadout points, like the fork. The server check and the lobby sheet both use this.
using Content.Shared._ft14.Special;
using Content.Shared.Preferences;
using Content.Shared.Preferences.Loadouts;

namespace Content.Shared._ft14.Loadouts;

public static class F14LoadoutPoints
{
    /// <summary>The points this character has for the role, or null when the role doesn't use points.</summary>
    public static int? PointsFor(this RoleLoadoutPrototype role, HumanoidCharacterProfile? profile)
    {
        if (role.Points is not { } points)
            return null;

        var charisma = SpecialProfile.EnsureValid(profile?.Special).Charisma;
        return Math.Max(0, points + SharedSpecialSystem.GetCharismaLoadoutPointModifier(charisma));
    }
}
