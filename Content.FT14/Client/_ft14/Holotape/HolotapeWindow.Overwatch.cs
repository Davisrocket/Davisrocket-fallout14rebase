// #Cythisiax Added - the OVERWATCH tab, ported from fork Content.Client/_Misfits/Holotape/HolotapeWindow.xaml.cs
using System;
using System.Collections.Generic;
using System.Linq;
using Content.Shared._ft14.Overwatch;
using Content.Shared.Mobs;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Graphics;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.Client._ft14.Holotape;

public sealed partial class HolotapeWindow
{
    public event Action<OverwatchConsoleMessageType, uint?>? OnOverwatchAction;

    private bool _hasOverwatch;
    private OverwatchConsoleState? _overwatchState;
    private OverwatchWatchingComponent? _overwatchWatch;
    private IEye? _overwatchSourceEye;
    private readonly Dictionary<string, bool> _overwatchGroupExpanded = new();
    private readonly FixedEye _overwatchDefaultEye = new();
    private readonly FixedEye _overwatchFeedEye = new();

    private void InitializeOverwatch()
    {
        SepOverwatch.PanelOverride = HolotapeTheme.Divider();
        OverwatchCameraFallback.PanelOverride = new StyleBoxFlat(Color.FromHex("#050805"));
        OverwatchCameraView.ViewportSize = new Vector2i(640, 360);
        OverwatchCameraView.Eye = _overwatchDefaultEye;
        LayoutContainer.SetAnchorPreset(OverwatchCameraView, LayoutContainer.LayoutPreset.Wide);
        LayoutContainer.SetAnchorPreset(OverwatchCameraFallback, LayoutContainer.LayoutPreset.Wide);
        OverwatchTabButton.OnPressed += _ => SwitchToOverwatchTab();
        OverwatchStopWatchingButton.OnPressed += _ => OnOverwatchAction?.Invoke(OverwatchConsoleMessageType.Unwatch, null);
        OverwatchSearchBar.OnTextChanged += _ => RefreshOverwatchView();
    }

    private void SwitchToOverwatchTab()
    {
        _showingNotes = false;
        CloseTerminalGame();
        DataPanel.Visible = false;
        NotesPanel.Visible = false;
        LinksPanel.Visible = false;
        DatabasePanel.Visible = false;
        OverwatchPanel.Visible = true;
        RefreshOverwatchView();
    }

    public void UpdateOverwatch(OverwatchConsoleState? state, OverwatchWatchingComponent? watch, IEye? eye)
    {
        _overwatchState = state;
        _overwatchWatch = watch;
        _overwatchSourceEye = eye;
        _hasOverwatch = state != null;

        OverwatchTabButton.Visible = _hasOverwatch;
        TabBar.Visible = _hasNotebook || _hasLinkSource || _hasDatabase || _hasOverwatch;

        if (state == null)
        {
            _overwatchSourceEye = null;
            OverwatchViewersLabel.Visible = false;
            UpdateOverwatchCamera(null);
            if (OverwatchPanel.Visible)
                SwitchToDataTab();

            return;
        }

        OverwatchHeaderLabel.Text = state.MonitorTitle;
        UpdateOverwatchViewers(state);
        UpdateOverwatchCamera(eye);
        RefreshOverwatchView();
    }

    private void UpdateOverwatchViewers(OverwatchConsoleState state)
    {
        OverwatchViewersLabel.Visible = state.Viewers.Count > 0;
        if (state.Viewers.Count == 0)
            return;

        var names = string.Join(", ", state.Viewers.Select(FormattedMessage.EscapeText));
        SetTerminalMarkup(OverwatchViewersLabel, $"[color={TermDimGreen}]Viewing: {names}[/color]");
    }

    private void RefreshOverwatchView()
    {
        if (_overwatchState == null)
            return;

        var search = OverwatchSearchBar.Text.Trim();
        var visibleEntries = string.IsNullOrWhiteSpace(search)
            ? _overwatchState.Personnel
            : _overwatchState.Personnel
                .Where(entry =>
                    entry.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(entry.JobTitle) &&
                     entry.JobTitle.Contains(search, StringComparison.OrdinalIgnoreCase)) ||
                    entry.Category.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    entry.Number.ToString("D4").Contains(search, StringComparison.OrdinalIgnoreCase))
                .ToList();

        OverwatchNoPersonnelLabel.Visible = visibleEntries.Count == 0;
        OverwatchStopWatchingButton.Disabled = _overwatchWatch?.WatchedNumber == null;
        SetTerminalMarkup(OverwatchRosterSummaryLabel,
            _overwatchState.Personnel.Count == 0
                ? $"[color={TermDimGreen}]No linked personnel detected.[/color]"
                : $"[color={TermGreen}]{visibleEntries.Count} of {_overwatchState.Personnel.Count} linked personnel visible.[/color]");

        var hasCurrent = false;
        if (_overwatchWatch?.WatchedNumber != null)
        {
            foreach (var entry in _overwatchState.Personnel)
            {
                if (entry.Number != _overwatchWatch.WatchedNumber.Value)
                    continue;

                hasCurrent = true;
                break;
            }
        }

        if (hasCurrent)
        {
            SetTerminalMarkup(OverwatchStatusLabel,
                $"[color={TermGreen}]SOUND[/color] live   [color={TermGreen}]CAMERA[/color] live");
        }
        else if (_overwatchWatch?.WatchedNumber != null && HasLastKnownOverwatchPosition())
        {
            SetTerminalMarkup(OverwatchStatusLabel,
                $"[color={TermGreen}]SOUND[/color] lost   [color={TermGreen}]CAMERA[/color] lost   [color={TermDimGreen}]Last known:[/color] {FormattedMessage.EscapeText(GetLastKnownOverwatchText())}");
        }
        else
        {
            SetTerminalMarkup(OverwatchStatusLabel,
                $"[color={TermGreen}]SOUND[/color] idle   [color={TermGreen}]CAMERA[/color] idle");
        }

        OverwatchPersonnelList.RemoveAllChildren();
        foreach (var group in visibleEntries
                     .OrderBy(entry => entry.CategorySortOrder)
                     .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                     .GroupBy(entry => entry.Category))
        {
            var groupName = group.Key;
            var bodyContents = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                SeparationOverride = 6,
                Margin = new Thickness(8, 4, 8, 8),
                HorizontalExpand = true,
            };

            foreach (var entry in group)
            {
                bodyContents.AddChild(MakeOverwatchRow(entry));
            }

            var heading = new CollapsibleHeading($"{groupName} [{group.Count()}]")
            {
                MinHeight = 28,
                HorizontalExpand = true,
            };
            heading.AddStyleClass(ContainerButton.StyleClassButton);
            heading.Label.HorizontalExpand = true;
            heading.Label.HorizontalAlignment = HAlignment.Left;

            var body = new CollapsibleBody
            {
                HorizontalExpand = true,
                Children =
                {
                    bodyContents
                }
            };

            var collapsible = new Collapsible(heading, body)
            {
                HorizontalExpand = true,
                BodyVisible = !_overwatchGroupExpanded.TryGetValue(groupName, out var expanded)
                    ? string.IsNullOrWhiteSpace(search) || group.Any(entry => entry.Number == _overwatchWatch?.WatchedNumber)
                    : expanded,
            };

            heading.OnToggled += args => _overwatchGroupExpanded[groupName] = args.Pressed;
            OverwatchPersonnelList.AddChild(collapsible);
        }
    }

    private Control MakeOverwatchRow(OverwatchConsoleEntry entry)
    {
        var active = entry.Number == _overwatchWatch?.WatchedNumber;
        var rowStyle = new StyleBoxFlat
        {
            BackgroundColor = Color.FromHex(active ? "#0a130a" : "#050805"),
            BorderColor = Color.FromHex(active ? TermGreen : "#0f3d0f"),
            BorderThickness = active ? new Thickness(4, 1, 1, 1) : new Thickness(1),
        };

        var row = new ContainerButton
        {
            HorizontalExpand = true,
            StyleBoxOverride = rowStyle,
        };
        row.OnPressed += _ => OnOverwatchAction?.Invoke(
            active ? OverwatchConsoleMessageType.Unwatch : OverwatchConsoleMessageType.Watch,
            entry.Number);

        var contents = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 6,
            Margin = new Thickness(6, 4, 6, 4),
        };
        row.AddChild(contents);

        var entryName = entry.Name ?? "UNKNOWN";
        var job = string.IsNullOrWhiteSpace(entry.JobTitle) ? "Unknown role" : entry.JobTitle!;

        var header = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 8,
            HorizontalExpand = true,
        };
        contents.AddChild(header);

        var title = new RichTextLabel { HorizontalExpand = true };
        SetTerminalMarkup(title,
            $"[color={TermGreen}][bold]> {FormattedMessage.EscapeText(entryName)}[/bold][/color] [color={TermDimGreen}]#{entry.Number:D4}[/color]");
        header.AddChild(title);

        var detail = new RichTextLabel
        {
            HorizontalExpand = true,
        };
        SetTerminalMarkup(detail,
            $"[color={TermDimGreen}]{FormattedMessage.EscapeText(job)}[/color]");
        contents.AddChild(detail);

        var bottom = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 6,
            HorizontalExpand = true,
        };
        contents.AddChild(bottom);

        var healthBar = new ProgressBar
        {
            MinValue = 0f,
            MaxValue = 1f,
            Value = entry.Health,
            MinHeight = 12,
            HorizontalExpand = true,
        };
        UpdateHealthBarStyle(healthBar, entry.Health, entry.State);
        bottom.AddChild(healthBar);

        var state = new Label
        {
            Text = GetOverwatchStateLabel(entry.State),
            StyleClasses = { "monospace" },
            FontColorOverride = GetOverwatchStateColor(entry.State),
            MinWidth = 88,
            HorizontalAlignment = HAlignment.Right,
        };
        bottom.AddChild(state);

        return row;
    }

    private void UpdateOverwatchCamera(IEye? eye)
    {
        var hasFeed = eye != null;
        OverwatchCameraView.Eye = hasFeed ? _overwatchFeedEye : _overwatchDefaultEye;
        OverwatchCameraView.Visible = hasFeed;
        OverwatchCameraFallback.Visible = !hasFeed;

        var hasCurrent = TryGetCurrentOverwatchEntry(out _);
        var hasLastKnown = _overwatchWatch?.WatchedNumber != null && HasLastKnownOverwatchPosition();
        OverwatchCameraFallbackLabel.Text = hasCurrent
            ? "CAMERA FEED UNAVAILABLE"
            : hasLastKnown
                ? $"FEED LOST\nLAST KNOWN {GetLastKnownOverwatchText()}"
                : "NO ACTIVE CAMERA FEED";
        OverwatchSignalLabel.Text = hasCurrent
            ? "SECURE LINK ACTIVE"
            : hasLastKnown
                ? "LAST KNOWN LOCK"
                : "SECURE LINK STANDBY";
        OverwatchSignalLabel.FontColorOverride = Color.FromHex(hasCurrent || hasLastKnown ? TermGreen : TermDimGreen);
        SyncOverwatchFeedEye();
    }

    private void SyncOverwatchFeedEye()
    {
        if (_overwatchSourceEye == null)
            return;

        _overwatchFeedEye.Position = _overwatchSourceEye.Position;
        _overwatchFeedEye.Offset = _overwatchSourceEye.Offset;
        _overwatchFeedEye.Rotation = _overwatchSourceEye.Rotation;
        _overwatchFeedEye.Zoom = _overwatchSourceEye.Zoom;
        _overwatchFeedEye.DrawFov = _overwatchSourceEye.DrawFov;
        _overwatchFeedEye.DrawLight = _overwatchSourceEye.DrawLight;
    }

    private bool TryGetCurrentOverwatchEntry(out OverwatchConsoleEntry entry)
    {
        entry = default;

        if (_overwatchState == null || _overwatchWatch?.WatchedNumber == null)
            return false;

        foreach (var personnel in _overwatchState.Personnel)
        {
            if (personnel.Number != _overwatchWatch.WatchedNumber.Value)
                continue;

            entry = personnel;
            return true;
        }

        return false;
    }

    private bool HasLastKnownOverwatchPosition()
    {
        return _overwatchWatch?.LastKnownX != null &&
               _overwatchWatch.LastKnownY != null &&
               !string.IsNullOrWhiteSpace(_overwatchWatch.LastKnownTimestamp);
    }

    private string GetLastKnownOverwatchText()
    {
        if (_overwatchWatch?.LastKnownX == null ||
            _overwatchWatch.LastKnownY == null ||
            string.IsNullOrWhiteSpace(_overwatchWatch.LastKnownTimestamp))
        {
            return "UNAVAILABLE";
        }

        return $"{_overwatchWatch.LastKnownX.Value:0.0}, {_overwatchWatch.LastKnownY.Value:0.0} @ {_overwatchWatch.LastKnownTimestamp}";
    }

    private void UpdateHealthBarStyle(ProgressBar bar, float health, MobState state)
    {
        bar.BackgroundStyleBoxOverride ??= new StyleBoxFlat(Color.FromHex("#081108"));
        bar.ForegroundStyleBoxOverride ??= new StyleBoxFlat(Color.FromHex(TermGreen));

        var foreground = (StyleBoxFlat) bar.ForegroundStyleBoxOverride;
        foreground.BackgroundColor = state switch
        {
            MobState.Dead => Color.FromHex("#7a1010"),
            MobState.Critical => Color.FromHex("#c88412"),
            _ when health <= 0.35f => Color.FromHex("#c8c812"),
            _ => Color.FromHex("#33FF33"),
        };
    }

    private string GetOverwatchStateLabel(MobState state)
    {
        return state switch
        {
            MobState.Alive => "STABLE",
            MobState.Critical => "CRITICAL",
            MobState.Dead => "DECEASED",
            _ => "STANDBY",
        };
    }

    private Color GetOverwatchStateColor(MobState state)
    {
        return state switch
        {
            MobState.Alive => Color.FromHex(TermGreen),
            MobState.Critical => Color.FromHex("#ffb347"),
            MobState.Dead => Color.FromHex("#d94b4b"),
            _ => Color.FromHex(TermDimGreen),
        };
    }
}
