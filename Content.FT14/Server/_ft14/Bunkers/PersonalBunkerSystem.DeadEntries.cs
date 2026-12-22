// #Cythisiax Added - this whole file. Banned stuff like ammo and magazines is left out of a bunker save, but the
// crate, gun or belt it sat in still listed it, so the save wrote "invalid" in its place. Loading that back gave
// the crate an empty broken slot. Crates with one wouldn't open and the bunker couldn't save again after.
// This strips those dead entries from the save text, both when saving and when loading older saves
namespace Content.Server._ft14.Bunkers;

public sealed partial class PersonalBunkerSystem
{
    /// <summary>
    /// Takes every leftover "invalid" thing out of container and window lists in a bunker save, and empties
    /// single item slots that pointed at one. A list left with nothing in it becomes an empty list
    /// </summary>
    internal static string DropDeadEntries(string yaml)
    {
        if (!yaml.Contains("invalid"))
            return yaml;

        var lines = yaml.Split('\n');
        var kept = new List<string>(lines.Length);
        var slotIndent = -1;

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var (indent, body) = Split(line);

            // leaving a single item slot once we're back out at its depth
            if (slotIndent >= 0 && body.Length > 0 && indent <= slotIndent)
                slotIndent = -1;
            if (body.EndsWith("!type:ContainerSlot"))
                slotIndent = indent;

            if (slotIndent >= 0 && indent > slotIndent && body == "ent: invalid")
            {
                kept.Add(line.Replace("ent: invalid", "ent: null"));
                continue;
            }

            if (body != "- invalid")
            {
                kept.Add(line);
                continue;
            }

            // dropping this one. If it was the last thing in its list, the key above gets an empty list
            // so the list doesn't load as nothing at all
            var next = i + 1;
            while (next < lines.Length && Split(lines[next]) is var (ni, nb) && ni == indent && nb == "- invalid")
                next++;
            var (nextIndent, nextBody) = next < lines.Length ? Split(lines[next]) : (0, string.Empty);
            var moreInList = nextIndent == indent && nextBody.StartsWith("- ");

            if (!moreInList && kept.Count > 0)
            {
                var parent = kept[^1];
                var (parentIndent, parentBody) = Split(parent);
                if (parentIndent <= indent && parentBody.EndsWith(':'))
                    kept[^1] = parent.EndsWith('\r') ? parent[..^1] + " []\r" : parent + " []";
            }
        }

        return string.Join('\n', kept);
    }

    // how far in a line starts and what's on it, ignoring the windows line ending
    private static (int Indent, string Body) Split(string line)
    {
        var trimmed = line.TrimEnd('\r');
        var body = trimmed.TrimStart(' ');
        return (trimmed.Length - body.Length, body.TrimEnd());
    }
}
