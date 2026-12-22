// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Added - the port's language system: the language picker.

using System.Numerics;
using Content.Shared._ft14.Language;
using Robust.Client.Player;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._ft14.Language;

public sealed partial class LanguageSystem : SharedLanguageSystem
{
    [Dependency] private IPlayerManager _player = default!;

    private LanguageMenuWindow? _window;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LanguageSpeakerComponent, OpenLanguageMenuActionEvent>(OnOpenMenu);
        SubscribeLocalEvent<LanguageSpeakerComponent, AfterAutoHandleStateEvent>(OnState);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _window?.Close();
    }

    private void OnOpenMenu(Entity<LanguageSpeakerComponent> ent, ref OpenLanguageMenuActionEvent args)
    {
        if (args.Handled || ent.Owner != _player.LocalEntity)
            return;

        args.Handled = true;
        if (_window is { IsOpen: true })
        {
            _window.Close();
            return;
        }

        _window = new LanguageMenuWindow(Proto, id => RaiseNetworkEvent(new LanguageSelectMessage(id)));
        _window.OnClose += () => _window = null;
        _window.Refresh(ent.Comp);
        _window.OpenCentered();
    }

    private void OnState(Entity<LanguageSpeakerComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (ent.Owner == _player.LocalEntity)
            _window?.Refresh(ent.Comp);
    }
}

/// <summary>Lists the languages the player speaks; clicking one speaks in it. Shows those only understood too.</summary>
public sealed partial class LanguageMenuWindow : DefaultWindow
{
    private readonly IPrototypeManager _proto;
    private readonly Action<string> _select;
    private readonly BoxContainer _list;

    public LanguageMenuWindow(IPrototypeManager proto, Action<string> select)
    {
        _proto = proto;
        _select = select;
        Title = Loc.GetString("language-menu-title");
        MinSize = new Vector2(360, 280);

        var hint = new RichTextLabel { Margin = new Thickness(4) };
        hint.SetMessage(FormattedMessage.FromMarkupPermissive(Loc.GetString("language-menu-hint")));

        _list = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
        var scroll = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false };
        scroll.AddChild(_list);

        var root = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        root.AddChild(hint);
        root.AddChild(scroll);
        Contents.AddChild(root);
    }

    public void Refresh(LanguageSpeakerComponent speaker)
    {
        _list.RemoveAllChildren();

        // #Cythisiax Fixed - every language is listed, as in the fork's menu; isVisibleLanguage only ever hid the chat tag,
        // and filtering on it here removed English (and most others) once you had switched away from it.
        foreach (var id in speaker.Spoken)
        {
            _list.AddChild(Row(id, speaker, spoken: true));
        }

        foreach (var id in speaker.Understood)
        {
            if (!speaker.Spoken.Contains(id))
                _list.AddChild(Row(id, speaker, spoken: false));
        }
    }

    private Control Row(ProtoId<LanguagePrototype> id, LanguageSpeakerComponent speaker, bool spoken)
    {
        _proto.TryIndex(id, out var lang);
        var name = lang?.Name ?? id.Id;
        var key = lang?.PrefixKey ?? id.Id.ToLowerInvariant();
        var current = speaker.CurrentLanguage == id;

        var button = new Button
        {
            Text = spoken
                ? Loc.GetString("language-menu-entry", ("name", name), ("key", key))
                : Loc.GetString("language-menu-entry-understood", ("name", name)),
            ToggleMode = true,
            Pressed = current,
            Disabled = !spoken || current,
            HorizontalExpand = true,
        };
        // #Cythisiax Fixed - the white-to-speech-colour tint turned buttons light with white text on top (unreadable); the default button look stays.
        button.OnPressed += _ => _select(id.Id);

        var box = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        box.AddChild(button);
        if (lang is { Description.Length: > 0 })
        {
            var desc = new RichTextLabel { Margin = new Thickness(8, 0, 4, 4) };
            desc.SetMessage(FormattedMessage.FromMarkupPermissive($"[color=gray]{FormattedMessage.EscapeText(lang.Description)}[/color]"));
            box.AddChild(desc);
        }
        return box;
    }
}
