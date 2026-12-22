// #Cythisiax Added - JobSpecial for EE TraitModifyLanguages: teaches the listed languages on spawn. The EE remove lists
// were already inert in the fork (N14 change to allow multiple language picks), so they are not carried over.
using Content.Shared.Roles;
using Content.Shared._ft14.Language;
using JetBrains.Annotations;

namespace Content.Server.Jobs;

[UsedImplicitly]
public sealed partial class TraitModifyLanguages : JobSpecial
{
    /// <summary>
    /// Languages the character can speak.
    /// </summary>
    [DataField]
    public List<string>? LanguagesSpoken { get; private set; }

    /// <summary>
    /// Languages the character can understand.
    /// </summary>
    [DataField]
    public List<string>? LanguagesUnderstood { get; private set; }

    public override void AfterEquip(EntityUid mob)
    {
        var language = IoCManager.Resolve<IEntityManager>().System<SharedLanguageSystem>();

        if (LanguagesSpoken is not null)
            foreach (var lang in LanguagesSpoken)
                language.AddLanguage(mob, lang, speak: true, understand: false);

        if (LanguagesUnderstood is not null)
            foreach (var lang in LanguagesUnderstood)
                language.AddLanguage(mob, lang, speak: false, understand: true);
    }
}
