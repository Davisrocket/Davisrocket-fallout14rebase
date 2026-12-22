// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Added - the port's language system. The YAML shape follows the
// fork's EE languages so its prototypes load unchanged; `prefix` and `intelligibility` are new.

using System.Text;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Language;

[Prototype]
public sealed partial class LanguagePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>Kept for the fork's YAML; EE used it to hide a language from examine.</summary>
    [DataField]
    public bool IsVisibleLanguage = true;

    /// <summary>How the language looks to someone who does not understand it.</summary>
    [DataField]
    public ObfuscationMethod Obfuscation = ObfuscationMethod.Default;

    [DataField("speech")]
    public LanguageSpeech Speech = new();

    /// <summary>Key for the per-message prefix (<c>%key message</c>); overrides the locale's <c>language-ID-prefix</c>.</summary>
    [DataField]
    public string? Prefix;

    /// <summary>
    ///     Listeners who understand a key language understand this share (0-1) of this language's words.
    ///     Words are picked by a stable hash, so the same words always come through.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<LanguagePrototype>, float> Intelligibility = new();

    public string Name => Loc.TryGetString($"language-{ID}-name", out var name) ? name : ID;

    public string Description => Loc.TryGetString($"language-{ID}-description", out var desc) ? desc : string.Empty;

    /// <summary>The <c>%key</c>: <see cref="Prefix"/>, else locale <c>language-ID-prefix</c>, else the id lowercased.</summary>
    public string PrefixKey => (Prefix ?? (Loc.TryGetString($"language-{ID}-prefix", out var key) ? key : ID)).ToLowerInvariant();
}

[DataDefinition]
public sealed partial class LanguageSpeech
{
    /// <summary>Colour of the spoken text.</summary>
    [DataField]
    public Color? Color;

    [DataField]
    public string? FontId;

    [DataField]
    public int? FontSize;

    /// <summary>False: the language cannot go over radio (sign language, scents...).</summary>
    [DataField]
    public bool AllowRadio = true;

    /// <summary>Speech verbs used instead of the speaker's own ("barks").</summary>
    [DataField]
    public List<LocId>? SpeechVerbOverrides;

    /// <summary>
    ///     Read for the fork's YAML (EE sign language). Not acted on yet: Wizden's speech checks (muted, dead)
    ///     run before the language is known.
    /// </summary>
    [DataField]
    public bool RequireSpeech = true;

    /// <summary>Chat layout per chat type ("Speak", "Whisper"), replacing the normal one (sign language).</summary>
    [DataField]
    public Dictionary<string, LocId> MessageWrapOverrides = new();

    /// <summary>Read for the fork's YAML (EE telepathic speech); not acted on.</summary>
    [DataField]
    public bool EmpathySpeech;
}

/// <summary>Turns a message into what someone who does not know the language hears.</summary>
[ImplicitDataDefinitionForInheritors]
public abstract partial class ObfuscationMethod
{
    // A non-empty list collection expression compiles to CollectionsMarshal.SetCount, which the client sandbox forbids.
    public static readonly ObfuscationMethod Default = new ReplacementObfuscation { Replacement = new List<string> { "<?>" } };

    /// <summary>Appends the obfuscated form of <paramref name="message"/>; the same seed gives the same output.</summary>
    public abstract void Obfuscate(StringBuilder builder, string message, int seed);

    /// <summary>Deterministic pseudo-random number in [min, max] (an LCG step: cheap enough to call per syllable).</summary>
    protected static int Pick(int seed, int min, int max)
    {
        if (max <= min)
            return min;
        var random = unchecked(seed * 1103515245 + 12345);
        return min + (int) ((uint) random % (uint) (max - min + 1));
    }

    /// <summary>Case-insensitive hash that is stable across processes (string.GetHashCode is not).</summary>
    public static int Hash(string text, int seed)
    {
        var hash = seed;
        foreach (var ch in text)
            hash = unchecked(hash * 31 + char.ToLowerInvariant(ch));
        return hash;
    }

    public static bool IsPunctuation(char ch) => ch is '.' or '!' or '?' or ',' or ':' or ';';
}

/// <summary>The whole message becomes one of a few fixed replacements ("*growl*").</summary>
[Virtual] // #Cythisiax Edited - RA0003: subclassed and used directly
public partial class ReplacementObfuscation : ObfuscationMethod
{
    [DataField(required: true)]
    public List<string> Replacement = [];

    public override void Obfuscate(StringBuilder builder, string message, int seed)
    {
        if (Replacement.Count == 0)
            return;
        builder.Append(Replacement[Pick(Hash(message, seed), 0, Replacement.Count - 1)]);
    }
}

/// <summary>Each word becomes a few syllables; punctuation and spacing stay.</summary>
public sealed partial class SyllableObfuscation : ReplacementObfuscation
{
    [DataField]
    public int MinSyllables = 1;

    [DataField]
    public int MaxSyllables = 4;

    public override void Obfuscate(StringBuilder builder, string message, int seed)
    {
        if (Replacement.Count == 0)
            return;

        var start = 0;
        for (var i = 0; i <= message.Length; i++)
        {
            var end = i == message.Length;
            var ch = end ? '\0' : message[i];
            if (!end && !char.IsWhiteSpace(ch) && !IsPunctuation(ch))
                continue;

            if (i > start)
                AppendWord(builder, message.AsSpan(start, i - start).ToString(), seed);
            if (!end)
                builder.Append(ch);
            start = i + 1;
        }
    }

    private void AppendWord(StringBuilder builder, string word, int seed)
    {
        var hash = Hash(word, seed);
        var count = Pick(hash, MinSyllables, MaxSyllables);
        for (var j = 0; j < count; j++)
            builder.Append(Replacement[Pick(unchecked(hash + j * 7919), 0, Replacement.Count - 1)]);
    }
}

/// <summary>Each sentence becomes a few phrases; long sentences get more of them.</summary>
public sealed partial class PhraseObfuscation : ReplacementObfuscation
{
    [DataField]
    public int MinPhrases = 1;

    [DataField]
    public int MaxPhrases = 4;

    [DataField]
    public string Separator = " ";

    /// <summary>Phrase count grows with sentence length to this power.</summary>
    [DataField]
    public float Proportion = 1f / 3;

    public override void Obfuscate(StringBuilder builder, string message, int seed)
    {
        if (Replacement.Count == 0)
            return;

        var start = 0;
        for (var i = 0; i < message.Length; i++)
        {
            var last = i == message.Length - 1;
            if (!IsPunctuation(message[i]) && !last)
                continue;

            var sentence = message.Substring(start, i - start + (last && !IsPunctuation(message[i]) ? 1 : 0));
            if (sentence.Trim().Length > 0)
            {
                var hash = Hash(sentence, seed);
                var count = (int) Math.Clamp(Math.Pow(sentence.Length, Proportion) - 1, MinPhrases, MaxPhrases);
                for (var j = 0; j < count; j++)
                {
                    if (j > 0)
                        builder.Append(Separator);
                    builder.Append(Replacement[Pick(unchecked(hash + j * 7919), 0, Replacement.Count - 1)]);
                }
            }

            if (IsPunctuation(message[i]))
                builder.Append(message[i]).Append(' ');
            start = i + 1;
        }

        // StringBuilder.Length's setter is not allowed in the client sandbox; Remove is.
        var trailing = 0;
        while (trailing < builder.Length && builder[builder.Length - 1 - trailing] == ' ')
            trailing++;
        builder.Remove(builder.Length - trailing, trailing);
    }
}
