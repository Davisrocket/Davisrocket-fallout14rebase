// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Added - commands for the port's language system.

using System.Linq;
using Content.Server.Administration;
using Content.Shared._ft14.Language;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Language;

[AnyCommand]
public sealed partial class LanguageListCommand : LocalizedEntityCommands
{
    [Dependency] private LanguageSystem _language = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public override string Command => "languagelist";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player?.AttachedEntity is not { } uid)
        {
            shell.WriteError(Loc.GetString("shell-must-be-attached-to-entity"));
            return;
        }

        if (!EntityManager.TryGetComponent<LanguageSpeakerComponent>(uid, out var speaker))
        {
            shell.WriteLine(Loc.GetString("cmd-languagelist-universal"));
            return;
        }

        foreach (var id in speaker.Understood.OrderBy(l => l.Id))
        {
            var name = _proto.TryIndex(id, out var proto) ? proto.Name : id.Id;
            var key = proto?.PrefixKey ?? id.Id.ToLowerInvariant();
            var suffix = speaker.CurrentLanguage == id ? Loc.GetString("cmd-languagelist-speaking")
                : !speaker.Spoken.Contains(id) ? Loc.GetString("cmd-languagelist-understood-only")
                : string.Empty;
            shell.WriteLine(Loc.GetString("cmd-languagelist-entry", ("name", name), ("key", key), ("suffix", suffix)));
        }
    }
}

[AnyCommand]
public sealed partial class LanguageSelectCommand : LocalizedEntityCommands
{
    [Dependency] private LanguageSystem _language = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public override string Command => "languageselect";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player?.AttachedEntity is not { } uid)
        {
            shell.WriteError(Loc.GetString("shell-must-be-attached-to-entity"));
            return;
        }

        if (args.Length != 1)
        {
            shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
            return;
        }

        var match = _proto.EnumeratePrototypes<LanguagePrototype>()
            .FirstOrDefault(l => string.Equals(l.ID, args[0], StringComparison.OrdinalIgnoreCase)
                || l.PrefixKey == args[0].ToLowerInvariant()
                || string.Equals(l.Name, args[0], StringComparison.OrdinalIgnoreCase));

        if (match == null || !_language.CanSpeak(uid, match.ID))
        {
            shell.WriteError(Loc.GetString("cmd-languageselect-unknown", ("language", args[0])));
            return;
        }

        _language.SetLanguage(uid, match.ID);
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length != 1 || shell.Player?.AttachedEntity is not { } uid
            || !EntityManager.TryGetComponent<LanguageSpeakerComponent>(uid, out var speaker))
            return CompletionResult.Empty;

        return CompletionResult.FromHintOptions(speaker.Spoken.Select(l => l.Id), Loc.GetString("cmd-languageselect-hint"));
    }
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class LanguageAddCommand : LocalizedEntityCommands
{
    [Dependency] private LanguageSystem _language = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public override string Command => "languageadd";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (!LanguageAdminArgs.TryParse(shell, args, EntityManager, _proto, out var uid, out var language, out var speak, out var understand))
            return;
        _language.AddLanguage(uid, language, speak, understand);
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args) => LanguageAdminArgs.Completion(args, _proto);
}

[AdminCommand(AdminFlags.Admin)]
public sealed partial class LanguageRemoveCommand : LocalizedEntityCommands
{
    [Dependency] private LanguageSystem _language = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public override string Command => "languageremove";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (!LanguageAdminArgs.TryParse(shell, args, EntityManager, _proto, out var uid, out var language, out var speak, out var understand))
            return;
        _language.RemoveLanguage(uid, language, speak, understand);
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args) => LanguageAdminArgs.Completion(args, _proto);
}

/// <summary>Arguments shared by the admin commands: entity, language, optional speak and understand flags.</summary>
internal static partial class LanguageAdminArgs
{
    public static bool TryParse(IConsoleShell shell, string[] args, IEntityManager entities, IPrototypeManager proto,
        out EntityUid uid, out ProtoId<LanguagePrototype> language, out bool speak, out bool understand)
    {
        uid = default;
        language = default;
        speak = understand = true;

        if (args.Length is < 2 or > 4)
        {
            shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
            return false;
        }

        if (!NetEntity.TryParse(args[0], out var net) || !entities.TryGetEntity(net, out var target))
        {
            shell.WriteError(Loc.GetString("shell-entity-uid-must-be-number"));
            return false;
        }

        if (!proto.HasIndex<LanguagePrototype>(args[1]))
        {
            shell.WriteError(Loc.GetString("cmd-languageselect-unknown", ("language", args[1])));
            return false;
        }

        if (args.Length > 2 && !bool.TryParse(args[2], out speak)
            || args.Length > 3 && !bool.TryParse(args[3], out understand))
        {
            shell.WriteError(Loc.GetString("shell-invalid-bool"));
            return false;
        }

        uid = target.Value;
        language = args[1];
        return true;
    }

    public static CompletionResult Completion(string[] args, IPrototypeManager proto)
    {
        return args.Length switch
        {
            1 => CompletionResult.FromHint(Loc.GetString("shell-argument-uid")),
            2 => CompletionResult.FromHintOptions(proto.EnumeratePrototypes<LanguagePrototype>().Select(l => l.ID).Order(),
                Loc.GetString("cmd-languageselect-hint")),
            3 => CompletionResult.FromHintOptions(["true", "false"], Loc.GetString("cmd-languageadd-speak-hint")),
            4 => CompletionResult.FromHintOptions(["true", "false"], Loc.GetString("cmd-languageadd-understand-hint")),
            _ => CompletionResult.Empty,
        };
    }
}
