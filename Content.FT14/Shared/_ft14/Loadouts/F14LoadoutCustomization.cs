// #Cythisiax Added - Rules for the custom name, description and tint a player gives a loadout item (issue 89).
// The server runs EnsureValid on everything a client sends.
using System.Linq;
using Content.Shared.CCVar;
using Content.Shared.Preferences.Loadouts;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._ft14.Loadouts;

public static class F14LoadoutCustomization
{
    public const int MaxNameLength = 64;

    /// <summary>Cleans a pick's custom fields and clears the ones its item doesn't allow.</summary>
    public static void EnsureValid(Loadout loadout, IPrototypeManager prototypes, IConfigurationManager config)
    {
        if (!prototypes.TryIndex<F14LoadoutGearPrototype>(loadout.Prototype.Id, out var gear))
        {
            loadout.CustomName = null;
            loadout.CustomDescription = null;
            loadout.CustomColorTint = null;
            return;
        }

        loadout.CustomName = gear.CustomName ? Clean(loadout.CustomName, MaxNameLength) : null;
        loadout.CustomDescription = gear.CustomDescription
            ? Clean(loadout.CustomDescription, config.GetCVar(CCVars.MaxFlavorTextLength))
            : null;
        loadout.CustomColorTint = TryGetTint(gear, loadout, out var color) ? color.ToHex() : null;
    }

    /// <summary>The pick's tint, when it has a readable one and the item allows it. Always fully opaque.</summary>
    public static bool TryGetTint(F14LoadoutGearPrototype gear, Loadout loadout, out Color color)
    {
        color = Color.White;
        if (!gear.CustomColorTint
            || string.IsNullOrEmpty(loadout.CustomColorTint)
            || !Color.TryFromHex(loadout.CustomColorTint, out var parsed))
            return false;

        color = parsed.WithAlpha(1f);
        return true;
    }

    // no markup, brackets or control characters, trimmed to length, null when nothing is left
    private static string? Clean(string? text, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        // cut huge input down before parsing it
        if (text.Length > maxLength * 4)
            text = text[..(maxLength * 4)];

        text = FormattedMessage.RemoveMarkupPermissive(text);
        text = new string(text.Where(c => !char.IsControl(c) && c != '\\').ToArray())
            .Replace('[', '(')
            .Replace(']', ')')
            .Trim();

        if (text.Length > maxLength)
            text = text[..maxLength];

        // never leave half of a two part character at the end, the database can't store it
        if (text.Length > 0 && char.IsHighSurrogate(text[^1]))
            text = text[..^1];

        return text.Length == 0 ? null : text;
    }
}
