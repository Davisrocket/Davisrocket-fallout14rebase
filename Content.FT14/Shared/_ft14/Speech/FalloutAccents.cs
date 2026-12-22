// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Added - the fork's accents (British, Medieval, PigLatin, Characters, Tribal) moved onto Wizden's shared
// accent pattern: components derive BaseAccentComponent and systems RelayAccentSystem<T>, so they also work from
// worn items, status effects and cuffs, and roll predicted randomness. The fork ran them server-side on
// AccentGetEvent; the text rules are unchanged. The fork's GermanAccent is dropped for Wizden's GermanAccent.
// The fork never defined "british" or "medieval" word replacements, so those apply nothing, as before.

using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Content.Shared.Random.Helpers;
using Content.Shared.Speech.Components;
using Content.Shared.Speech.EntitySystems;
using Robust.Shared.GameStates;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared._ft14.Speech;

[RegisterComponent, NetworkedComponent]
public sealed partial class BritishAccentComponent : BaseAccentComponent;

[RegisterComponent, NetworkedComponent]
public sealed partial class MedievalAccentComponent : BaseAccentComponent;

[RegisterComponent, NetworkedComponent]
public sealed partial class PigLatinAccentComponent : BaseAccentComponent;

[RegisterComponent, NetworkedComponent]
public sealed partial class TribalAccentComponent : BaseAccentComponent;

/// <summary>Replaces single characters with one of several strings.</summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CharactersAccentComponent : BaseAccentComponent
{
    [DataField(required: true)]
    public Dictionary<char, List<string>> Chars = new();
}

/// <summary>Base for the fork accents: predicted randomness per speaker and tick.</summary>
public abstract partial class FalloutAccentSystem<T> : RelayAccentSystem<T> where T : BaseAccentComponent
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;

    protected IRobustRandom Random(Entity<T>? ent)
    {
        return ent.HasValue ? SharedRandomExtensions.PredictedRandom(_timing, GetNetEntity(ent.Value)) : _random;
    }

    protected static string Capitalize(string message)
    {
        return message.Length == 0 ? message : string.Concat(char.ToUpper(message[0]).ToString(), message.Substring(1)); // #Cythisiax Fixed - the + operator and range slicing compile to ReadOnlySpan ctors the client sandbox forbids
    }

    protected static string Decapitalize(string message)
    {
        return message.Length == 0 ? message : string.Concat(char.ToLower(message[0]).ToString(), message.Substring(1)); // #Cythisiax Fixed - the + operator and range slicing compile to ReadOnlySpan ctors the client sandbox forbids
    }
}

public sealed partial class BritishAccentSystem : FalloutAccentSystem<BritishAccentComponent>
{
    [Dependency] private ReplacementAccentSystem _replacement = default!;

    public override string Accentuate(string message, Entity<BritishAccentComponent>? ent = null)
    {
        if (message.Length == 0)
            return message;

        var random = Random(ent);
        message = _replacement.ApplyReplacements(message, "british", ent?.Owner);
        if (random.Prob(0.10f))
            message = Loc.GetString($"accent-british-prefix-{random.Next(1, 5)}") + " " + Decapitalize(message);
        message = Capitalize(message);
        if (random.Prob(0.05f))
            message += Loc.GetString($"accent-british-suffix-{random.Next(1, 6)}");
        return message;
    }
}

public sealed partial class MedievalAccentSystem : FalloutAccentSystem<MedievalAccentComponent>
{
    [Dependency] private ReplacementAccentSystem _replacement = default!;

    public override string Accentuate(string message, Entity<MedievalAccentComponent>? ent = null)
    {
        if (message.Length == 0)
            return message;

        var random = Random(ent);
        message = _replacement.ApplyReplacements(message, "medieval", ent?.Owner);
        if (random.Prob(0.40f))
            message = Loc.GetString($"accent-medieval-prefix-{random.Next(1, 42)}") + " " + Decapitalize(message);
        return Capitalize(message);
    }
}

public sealed partial class CharactersAccentSystem : FalloutAccentSystem<CharactersAccentComponent>
{
    public override string Accentuate(string message, Entity<CharactersAccentComponent>? ent = null)
    {
        if (ent is not { } speaker)
            return message;

        var random = Random(ent);
        var builder = new StringBuilder(message.Length);
        foreach (var c in message)
        {
            if (speaker.Comp.Chars.TryGetValue(c, out var replacements) && replacements.Count > 0)
                builder.Append(random.Pick(replacements));
            else
                builder.Append(c);
        }
        return builder.ToString();
    }
}

/// <summary>Pig latin, as tg's text.dm does it.</summary>
public sealed partial class PigLatinAccentSystem : FalloutAccentSystem<PigLatinAccentComponent>
{
    private static readonly char[] Punctuation = { '!', '?', '.', '-' };
    private static readonly char[] Vowels = { 'a', 'e', 'i', 'o', 'u' };
    private static readonly string[] VowelSuffix = { "yay", "way", "hay" };

    public override string Accentuate(string message, Entity<PigLatinAccentComponent>? ent = null)
    {
        var random = Random(ent);
        message = message.ToLower();

        // first separate punctuation characters
        var words = new StringBuilder();
        var punctuation = new StringBuilder();
        foreach (var c in message)
        {
            if (Punctuation.Contains(c))
                punctuation.Append(c);
            else
                words.Append(c);
        }

        var builder = new StringBuilder();
        var split = words.ToString().Split(' ');
        for (var i = 0; i < split.Length; i++)
        {
            AppendWord(builder, split[i], random);
            if (i != split.Length - 1)
                builder.Append(' ');
        }

        if (builder.Length > 0)
            builder[0] = char.ToUpper(builder[0]);
        builder.Append(punctuation);
        return builder.ToString();
    }

    private static void AppendWord(StringBuilder builder, string word, IRobustRandom random)
    {
        if (word.Length < 2)
        {
            builder.Append(word);
            return;
        }

        var first = word[0];
        var second = word[1];
        var firstVowel = Vowels.Contains(first);
        var secondVowel = Vowels.Contains(second);

        if (firstVowel && !secondVowel)
        {
            // vowel then consonant: add "way"
            builder.Append(word);
            builder.Append(random.Pick(VowelSuffix));
        }
        else if (!firstVowel && secondVowel)
        {
            // consonant then vowel: move the first letter to the end and add "ay"
            builder.Append(word, 1, word.Length - 1);
            builder.Append(first);
            builder.Append("ay");
        }
        else if (!firstVowel && !secondVowel)
        {
            // two consonants: move both to the end and add "ay"
            builder.Append(word, 2, word.Length - 2);
            builder.Append(first);
            builder.Append(second);
            builder.Append("ay");
        }
        else
        {
            builder.Append(word);
        }
    }
}

public sealed partial class TribalAccentSystem : FalloutAccentSystem<TribalAccentComponent>
{
    private static readonly Regex RegexNg = new(@"(?<=\w(i|e)n)g(?!\w)", RegexOptions.IgnoreCase);
    private static readonly Regex RegexTh = new(@"(?<=\wt)h", RegexOptions.IgnoreCase);
    private static readonly Regex RegexAnd = new(@"(?<=an)d\b", RegexOptions.IgnoreCase);
    private static readonly Regex RegexErLower = new(@"(?<=\w)[eE]r(?=(?i)[^aeiou])");
    private static readonly Regex RegexErUpper = new(@"(?<=\w)[eE]R(?=(?i)[^aeiou])");
    private static readonly Regex RegexNtContractions = new(@"(?<=\wn)(\'t|t)\b", RegexOptions.IgnoreCase);
    private static readonly Regex RegexTsLower = new(@"(?<=\w)([tT]\'|[tT])s\b");
    private static readonly Regex RegexTsUpper = new(@"(?<=\w)([tT]\'|[tT])S\b");
    private static readonly Regex RegexVeContractionsLower = new(@"(?<=\w)\'[vV]e\b");
    private static readonly Regex RegexVeContractionsUpper = new(@"(?<=\w)\'[vV]E\b");
    private static readonly Regex RegexToLower = new(@"(?<=\w)((?i)e(?-i)\W|\W)[tT]o\b");
    private static readonly Regex RegexToUpper = new(@"(?<=\w)((?i)e(?-i)\W|\W)[tT]O\b");
    private static readonly Regex RegexOfLower = new(@"(?<=\w)((?i)e(?-i)\W|\W)[oO]f\b");
    private static readonly Regex RegexOfUpper = new(@"(?<=\w)((?i)e(?-i)\W|\W)[oO]F\b");
    private static readonly Regex RegexIndefiniteArticle = new(@"(?i)(?<= )(a|an) ");
    private static readonly Regex RegexVowelShiftLower = new(@"([oO]u|u)(?=[nN])");
    private static readonly Regex RegexVowelShiftUpper = new(@"([oO]U|U)(?=[nN])");
    private static readonly Regex RegexFirstWord = new(@"^(\S+)");

    private const int TribalPrefixes = 8;
    private const float PrefixChance = 0.05f;

    [Dependency] private ReplacementAccentSystem _replacement = default!;

    public override string Accentuate(string message, Entity<TribalAccentComponent>? ent = null)
    {
        // direct word replacements first, always
        var msg = _replacement.ApplyReplacements(message, "tribal", ent?.Owner);
        msg = RegexNtContractions.Replace(msg, "");          // n't -> n
        msg = RegexVeContractionsLower.Replace(msg, "a");    // X've -> Xa
        msg = RegexVeContractionsUpper.Replace(msg, "A");
        msg = RegexTsLower.Replace(msg, "ss");               // t's -> ss
        msg = RegexTsUpper.Replace(msg, "SS");
        msg = RegexNg.Replace(msg, "");                      // ing -> in, eng -> en
        msg = RegexTh.Replace(msg, "");                      // th -> t
        msg = RegexErLower.Replace(msg, "a");                // Xer -> Xa
        msg = RegexErUpper.Replace(msg, "A");
        msg = RegexIndefiniteArticle.Replace(msg, "");       // no indefinite articles
        msg = RegexAnd.Replace(msg, "");                     // Xand -> Xan
        msg = RegexVowelShiftLower.Replace(msg, "o");        // on -> un, oun -> un
        msg = RegexVowelShiftUpper.Replace(msg, "O");
        msg = RegexToLower.Replace(msg, "ta");               // X to -> Xta
        msg = RegexToUpper.Replace(msg, "TA");
        msg = RegexOfLower.Replace(msg, "a");                // X of -> Xa
        msg = RegexOfUpper.Replace(msg, "A");

        var random = Random(ent);
        if (random.Prob(PrefixChance))
        {
            var firstWord = RegexFirstWord.Match(msg).Value;
            var firstWordAllCaps = firstWord != "I" && !firstWord.Any(char.IsLower);
            var prefix = Loc.GetString($"accent-tribal-prefix-{random.Next(1, TribalPrefixes)}");
            if (firstWordAllCaps)
                prefix = prefix.ToUpper();
            msg = prefix + " " + msg;
        }

        return msg;
    }
}
