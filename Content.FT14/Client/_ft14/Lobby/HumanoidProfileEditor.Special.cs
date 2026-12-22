// #Cythisiax Added - Fallout14 SPECIAL tab of the character editor (fork #Misfits code), as a partial of Wizden's editor.
// The fork's Pip-Boy stylesheet classes are not ported; the tab uses the colours below directly.
using System.Linq;
using System.Numerics;
using Content.Shared._ft14.Special;
using Content.Shared._ft14.Special.Prototypes;
using Robust.Client.Graphics;
using Content.Client.Resources;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Maths;

namespace Content.Client.Lobby.UI
{
    public sealed partial class HumanoidProfileEditor
    {
        private const string SpecialTuningPrototypeId = "MisfitsSpecialTuning";
        private BoxContainer? _specialTab;
        private BoxContainer? _specialRows;
        private Label? _specialPointsLabel;
        // Which SPECIAL stats have their effect details expanded; survives the row rebuild on +/-.
        private readonly HashSet<SpecialStat> _specialExpanded = new();
        private Texture? _specialInfoIcon;

        /// <summary>Builds the SPECIAL tab and adds it to the editor's tab container.</summary>
        private void AddSpecialTab()
        {
            _specialTab = BuildSpecialTab();
            TabContainer.AddChild(_specialTab);
            TabContainer.SetTabTitle(TabContainer.ChildCount - 1, Loc.GetString("humanoid-profile-editor-specials-tab"));
        }

        private static class SpecialUi
        {
            public static readonly Color PipBoyGreen = Color.FromHex("#e0b84a");
            public static readonly Color PipBoyGreenDim = Color.FromHex("#b8943a");
            public static readonly Color PipBoyPanelBg = Color.FromHex("#0d1813");
            public static readonly Color PipBoyBtnDefault = Color.FromHex("#163E1E");
            public static readonly Color PipBoyBtnHovered = Color.FromHex("#205A2C");
            public static readonly Color PipBoyBtnPressed = Color.FromHex("#2E7D3F");
            public static readonly Color PipBoyBtnDisabled = Color.FromHex("#10240F");
        }

        private BoxContainer BuildSpecialTab()
        {
            var root = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                Margin = new Thickness(10),
                HorizontalExpand = true,
                VerticalExpand = true,
            };

            // Pip-Boy style readout header: acronym title over a phosphor-green divider.
            var title = new Label
            {
                Text = "S.P.E.C.I.A.L.",
                HorizontalAlignment = HAlignment.Center,
            };

            var divider = new PanelContainer
            {
                MinSize = new Vector2(0, 2),
                Margin = new Thickness(0, 4, 0, 6),
                PanelOverride = new StyleBoxFlat { BackgroundColor = SpecialUi.PipBoyGreen },
            };

            _specialPointsLabel = new Label
            {
                HorizontalAlignment = HAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8),
                FontColorOverride = SpecialUi.PipBoyGreen,
            };

            _specialRows = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                HorizontalExpand = true,
            };

            var scroll = new ScrollContainer
            {
                HorizontalExpand = true,
                VerticalExpand = true,
            };
            scroll.AddChild(_specialRows);

            root.AddChild(title);
            root.AddChild(divider);
            root.AddChild(_specialPointsLabel);
            root.AddChild(scroll);
            return root;
        }

        private void UpdateSpecialControls()
        {
            if (_specialRows == null || _specialPointsLabel == null)
                return;

            _specialRows.RemoveAllChildren();

            if (Profile == null)
            {
                _specialPointsLabel.Text = string.Empty;
                return;
            }

            var special = SpecialProfile.EnsureValid(Profile.Special);
            if (!special.MemberwiseEquals(Profile.Special))
                Profile = Profile.WithSpecial(special);
            _specialPointsLabel.Text = Loc.GetString(
                "humanoid-profile-editor-special-points-label",
                ("points", special.AvailablePoints),
                ("max", SpecialProfile.BonusPoints));

            foreach (var stat in SpecialStats.All)
            {
                _specialRows.AddChild(BuildSpecialRow(stat, special));
            }
        }

        private Control BuildSpecialRow(SpecialStat stat, SpecialProfile special)
        {
            // Bordered green-on-black terminal box per attribute, evoking a Pip-Boy stat readout.
            var panel = new PanelContainer
            {
                Margin = new Thickness(0, 0, 0, 6),
                PanelOverride = new StyleBoxFlat
                {
                    BackgroundColor = SpecialUi.PipBoyPanelBg,
                    BorderColor = SpecialUi.PipBoyBtnDefault,
                    BorderThickness = new Thickness(1),
                    ContentMarginLeftOverride = 10,
                    ContentMarginRightOverride = 10,
                    ContentMarginTopOverride = 8,
                    ContentMarginBottomOverride = 8,
                },
            };

            var root = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                SeparationOverride = 4,
                HorizontalExpand = true,
            };

            var value = special.Get(stat);

            // Top line: attribute name (left) and the value flanked by -/+ terminal buttons (right).
            var topRow = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Horizontal,
                HorizontalExpand = true,
                SeparationOverride = 8,
            };

            var name = new Label
            {
                Text = Loc.GetString(GetSpecialNameLoc(stat)),
                VerticalAlignment = VAlignment.Center,
            };

            // Info toggle: a green circled-"i" sitting next to the attribute name.
            // Clicking it expands/collapses the effect details for this stat.
            _specialInfoIcon ??= IoCManager.Resolve<IResourceCache>()
                .GetTexture("/Textures/Interface/VerbIcons/information.svg.192dpi.png");
            var infoButton = new TextureButton
            {
                TextureNormal = _specialInfoIcon,
                Scale = new Vector2(0.3f, 0.3f),
                Modulate = SpecialUi.PipBoyGreen,
                VerticalAlignment = VAlignment.Center,
                ToolTip = Loc.GetString("humanoid-profile-editor-special-info-tooltip"),
            };

            var minusButton = new Button
            {
                Text = "-",
                MinWidth = 32,
                Disabled = value <= SpecialProfile.Minimum,
            };
            minusButton.OnPressed += _ => SetSpecialValue(stat, value - 1);

            var valueLabel = new Label
            {
                Text = value.ToString(),
                MinWidth = 40,
                Align = Label.AlignMode.Center,
                VerticalAlignment = VAlignment.Center,
            };

            var plusButton = new Button
            {
                Text = "+",
                MinWidth = 32,
                Disabled = value >= SpecialProfile.Maximum || special.AvailablePoints <= 0,
            };
            plusButton.OnPressed += _ => SetSpecialValue(stat, value + 1);

            topRow.AddChild(name);
            topRow.AddChild(infoButton);
            // Spacer pushes the value and -/+ controls to the right edge.
            topRow.AddChild(new Control { HorizontalExpand = true });
            topRow.AddChild(minusButton);
            topRow.AddChild(valueLabel);
            topRow.AddChild(plusButton);

            root.AddChild(topRow);

            // Segmented allocation gauge (Minimum..Maximum), lit up to the current value.
            root.AddChild(BuildSpecialGauge(value));

            // Effect details: hidden by default, revealed by the info button so the
            // list stays glanceable. Built once and toggled via the tracked set.
            var details = BuildSpecialDetails(stat, value);
            details.Visible = _specialExpanded.Contains(stat);
            infoButton.OnPressed += _ =>
            {
                if (!_specialExpanded.Remove(stat))
                    _specialExpanded.Add(stat);
                details.Visible = _specialExpanded.Contains(stat);
            };

            root.AddChild(details);

            panel.AddChild(root);
            return panel;
        }

        /// <summary>
        /// Builds the collapsible effect-details block for a SPECIAL stat: the flavor
        /// description, the current effects (one metric per line), and the lower/raise preview.
        /// </summary>
        private Control BuildSpecialDetails(SpecialStat stat, int value)
        {
            var details = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                SeparationOverride = 2,
                HorizontalExpand = true,
                Margin = new Thickness(0, 4, 0, 0),
            };

            details.AddChild(new Label
            {
                Text = Loc.GetString(GetSpecialDescriptionLoc(stat)),
                FontColorOverride = SpecialUi.PipBoyGreenDim,
                HorizontalExpand = true,
            });

            // Current effects, broken onto one line each for at-a-glance reading.
            details.AddChild(new Label
            {
                Text = Loc.GetString("humanoid-profile-editor-special-current-header"),
                FontColorOverride = SpecialUi.PipBoyGreen,
                Margin = new Thickness(0, 4, 0, 0),
            });
            foreach (var metric in SplitEffectMetrics(GetSpecialEffectDetails(stat, value)))
            {
                details.AddChild(new Label
                {
                    Text = "  " + metric,
                    FontColorOverride = SpecialUi.PipBoyGreen,
                    HorizontalExpand = true,
                });
            }

            return details;
        }

        /// <summary>
        /// Splits a comma-joined effect detail sentence (e.g. "melee damage 0%, carry/pull speed 0%.")
        /// into individual trimmed metrics for line-by-line display. Commas inside parentheses
        /// (e.g. "medical action speed +50% (CPR, healing, surgery, scans)") are not split on.
        /// </summary>
        private static IEnumerable<string> SplitEffectMetrics(string details)
        {
            var trimmed = details.TrimEnd('.', ' ');
            var depth = 0;
            var start = 0;
            for (var i = 0; i < trimmed.Length; i++)
            {
                switch (trimmed[i])
                {
                    case '(':
                        depth++;
                        break;
                    case ')':
                        depth = Math.Max(0, depth - 1);
                        break;
                    case ',' when depth == 0:
                        var part = trimmed[start..i].Trim();
                        if (part.Length > 0)
                            yield return part;
                        start = i + 1;
                        break;
                }
            }

            var last = trimmed[start..].Trim();
            if (last.Length > 0)
                yield return last;
        }

        /// <summary>
        /// Builds the segmented S.P.E.C.I.A.L. gauge: one cell per point in the
        /// <see cref="SpecialProfile.Minimum"/>..<see cref="SpecialProfile.Maximum"/> range,
        /// lit phosphor-green up to <paramref name="value"/> and dark beyond it.
        /// </summary>
        private Control BuildSpecialGauge(int value)
        {
            var gauge = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Horizontal,
                SeparationOverride = 2,
                HorizontalAlignment = HAlignment.Left,
            };

            for (var i = SpecialProfile.Minimum; i <= SpecialProfile.Maximum; i++)
            {
                var filled = i <= value;
                gauge.AddChild(new PanelContainer
                {
                    MinSize = new Vector2(14, 16),
                    PanelOverride = new StyleBoxFlat
                    {
                        BackgroundColor = filled ? SpecialUi.PipBoyGreen : SpecialUi.PipBoyPanelBg,
                        BorderColor = SpecialUi.PipBoyGreenDim,
                        BorderThickness = new Thickness(1),
                    },
                });
            }

            return gauge;
        }

        private string GetSpecialEffectDetails(SpecialStat stat, int value)
        {
            var tuning = GetSpecialTuning();

            return stat switch
            {
                SpecialStat.Strength => GetStrengthEffectDetails(value, tuning),
                SpecialStat.Perception => GetPerceptionEffectDetails(value, tuning),
                SpecialStat.Endurance => GetEnduranceEffectDetails(value, tuning),
                SpecialStat.Charisma => GetCharismaEffectDetails(value, tuning),
                SpecialStat.Intelligence => GetIntelligenceEffectDetails(value, tuning),
                SpecialStat.Agility => GetAgilityEffectDetails(value, tuning),
                SpecialStat.Luck => GetLuckEffectDetails(value, tuning),
                _ => "Neutral baseline.",
            };
        }

        private SpecialTuningPrototype GetSpecialTuning()
        {
            return _prototypeManager.TryIndex<SpecialTuningPrototype>(SpecialTuningPrototypeId, out var tuning)
                ? tuning
                : SpecialTuningPrototype.Fallback;
        }

        private static string GetStrengthEffectDetails(int value, SpecialTuningPrototype tuning)
        {
            var delta = SharedSpecialSystem.GetCurvedEffectDelta(value);
            var melee = delta * tuning.StrengthMeleeDamageMultiplierPerPoint;
            var unarmed = delta * tuning.StrengthUnarmedDamageMultiplierPerPoint;
            var carry = SharedSpecialSystem.GetCurvedEffectModifier(
                delta,
                tuning.StrengthCarryPullSpeedMultiplierPerPoint);
            var throwSpeed = SharedSpecialSystem.GetCurvedEffectModifier(
                delta,
                tuning.StrengthThrowSpeedMultiplierPerPoint);
            var duffel = value >= 7
                ? ", ignores duffel bag slowdown"
                : string.Empty;

            return $"melee damage {FormatSignedPercent(melee)}, unarmed damage {FormatSignedPercent(unarmed)}, carry/pull speed {FormatSignedPercent(carry)}, throw speed {FormatSignedPercent(throwSpeed)}{duffel}.";
        }

        private static string GetPerceptionEffectDetails(int value, SpecialTuningPrototype tuning)
        {
            var delta = SharedSpecialSystem.GetCurvedEffectDelta(value);
            var spread = SharedSpecialSystem.GetCurvedEffectModifier(
                delta,
                -tuning.PerceptionSpreadMultiplierPerPoint);
            var heavyGun = SharedSpecialSystem.GetCurvedEffectModifier(
                delta,
                -tuning.PerceptionHeavyGunMultiplierPerPoint);
            var fireDelay = SharedSpecialSystem.GetCurvedEffectModifier(
                delta,
                -tuning.PerceptionFireDelayMultiplierPerPoint);
            var mineDelay = SharedSpecialSystem.GetCurvedEffectModifier(
                delta,
                -tuning.PerceptionMineDelayMultiplierPerPoint);

            return $"gun spread/recoil {FormatSignedPercent(spread)}, heavy gun spread/recoil {FormatSignedPercent(heavyGun)}, gun fire delay {FormatSignedPercent(fireDelay)}, mine arm/disarm delay {FormatSignedPercent(mineDelay)}.";
        }

        private static string GetEnduranceEffectDetails(int value, SpecialTuningPrototype tuning)
        {
            var delta = SharedSpecialSystem.GetCurvedEffectDelta(value);
            var health = SharedSpecialSystem.GetCurvedEffectModifier(
                delta,
                tuning.EnduranceHealthModifierPerPoint);
            var needs = SharedSpecialSystem.GetCurvedEffectModifier(
                delta,
                -tuning.EnduranceNeedDecayMultiplierPerPoint);
            var stamina = SharedSpecialSystem.GetCurvedEffectModifier(
                delta,
                tuning.EnduranceStaminaRecoveryMultiplierPerPoint);
            var toxin = SharedSpecialSystem.GetCurvedEffectModifier(
                delta,
                -tuning.EnduranceToxinDamageMultiplierPerPoint);

            return $"health thresholds {FormatSignedNumber(health)}, hunger/thirst decay {FormatSignedPercent(needs)}, stamina recovery {FormatSignedPercent(stamina)}, poison/rad damage {FormatSignedPercent(toxin)}.";
        }

        private static string GetCharismaEffectDetails(int value, SpecialTuningPrototype tuning)
        {
            var delta = SharedSpecialSystem.GetCurvedEffectDelta(value);
            var loadout = SharedSpecialSystem.GetCharismaLoadoutPointModifier(value);
            var buyPrices = SharedSpecialSystem.GetCurvedEffectModifier(
                delta,
                -tuning.CharismaTradeMultiplierPerPoint);
            var sellPayouts = SharedSpecialSystem.GetCurvedEffectModifier(
                delta,
                tuning.CharismaTradeMultiplierPerPoint);
            var social = value switch
            {
                <= 2 => "awkward examine text and speech quirks",
                < 5 => "awkward examine text",
                >= 7 => "larger chat font",
                _ => "no social penalty",
            };

            return $"loadout points {FormatSignedInt(loadout)}, buy prices {FormatSignedPercent(buyPrices)}, sell payouts {FormatSignedPercent(sellPayouts)}, {social}.";
        }

        private static string GetIntelligenceEffectDetails(int value, SpecialTuningPrototype tuning)
        {
            var handCraft = value <= SpecialProfile.Minimum
                ? "hand crafting blocked"
                : $"hand crafting delay {FormatSignedPercent(GetIntelligenceConstructionDelayModifier(value))}";
            var lathe = value <= 3
                ? "lathes locked"
                : $"lathe production time {FormatSignedPercent(GetIntelligenceLatheTimeModifier(value, tuning))}";
            var medical = $"medical action speed {FormatSignedPercent(SharedSpecialSystem.GetIntelligenceMedicalActionSpeed(value) - 1f)} (CPR, healing, surgery, scans), topical healing {FormatSignedPercent(SharedSpecialSystem.GetIntelligenceTopicalHealingMultiplier(value) - 1f)}";
            var extra = value switch
            {
                <= 1 => ", low-intelligence accent",
                >= 10 => ", solution examine on all containers, medical HUD",
                >= 8 => ", solution scan verb",
                >= 7 => ", hand craft workbench recipes",
                _ => string.Empty,
            };

            return $"{handCraft}, {lathe}, {medical}{extra}.";
        }

        private static string GetAgilityEffectDetails(int value, SpecialTuningPrototype tuning)
        {
            var delta = SharedSpecialSystem.GetCurvedEffectDelta(value);
            var move = SharedSpecialSystem.GetCurvedEffectModifier(
                delta,
                tuning.AgilityMovementSpeedMultiplierPerPoint);
            var actionDelay = SharedSpecialSystem.GetCurvedEffectModifier(
                delta,
                -tuning.AgilityActionDelayMultiplierPerPoint);

            return $"movement speed {FormatSignedPercent(move)}, melee attack delay {FormatSignedPercent(actionDelay)}.";
        }

        private static string GetLuckEffectDetails(int value, SpecialTuningPrototype tuning)
        {
            var delta = SharedSpecialSystem.GetCurvedEffectDelta(value);
            var shotCrit = Math.Clamp(delta * tuning.LuckSingleShotCriticalChancePerPoint, 0f, 1f);
            var revolverCrit = Math.Clamp(shotCrit * 2f, 0f, 1f);
            var luckyLoot = Math.Clamp(delta * tuning.LuckLootChancePerPoint, 0f, 1f);
            var clumsy = value == 1 ? 0.10f : 0f;
            var unlucky = value switch
            {
                2 => 0.05f,
                3 => 0.03f,
                4 => 0.01f,
                _ => 0f,
            };

            var unluckyDamage = 1f - Math.Clamp(tuning.LuckUnluckyDamageMultiplier, 0f, 1f);

            return $"crit chance per hit {FormatUnsignedPercent(shotCrit)} (revolvers {FormatUnsignedPercent(revolverCrit)}), unlucky hit chance {FormatUnsignedPercent(unlucky)} for {FormatSignedPercent(-unluckyDamage)} damage, lucky loot chance {FormatUnsignedPercent(luckyLoot)}, clumsy chance {FormatUnsignedPercent(clumsy)}.";
        }

        private static float GetIntelligenceConstructionDelayModifier(int value)
        {
            var multiplier = value >= SpecialProfile.DefaultValue
                ? 1f - (value - SpecialProfile.DefaultValue) * 0.1f
                : 1f + (SpecialProfile.DefaultValue - value) * 0.15f;

            return MathF.Max(0.1f, multiplier) - 1f;
        }

        private static float GetIntelligenceLatheTimeModifier(int value, SpecialTuningPrototype tuning)
        {
            var delta = SharedSpecialSystem.GetCurvedEffectDelta(value);
            var modifier = -delta * tuning.IntelligenceLatheTimeMultiplierPerPoint;
            var multiplier = 1f + modifier;

            return MathF.Max(0.1f, multiplier) - 1f;
        }

        private static float GetIntelligenceLatheMaterialCostModifier(int value, SpecialTuningPrototype tuning)
        {
            return SharedSpecialSystem.GetIntelligenceLatheMaterialUseMultiplier(
                value,
                1f,
                tuning.IntelligenceLatheMaterialUseMultiplierPerPoint) - 1f;
        }

        private static string FormatSignedPercent(float value)
        {
            if (MathF.Abs(value) < 0.0005f)
                return "0%";

            return value > 0f
                ? $"+{value * 100f:0.#}%"
                : $"{value * 100f:0.#}%";
        }

        private static string FormatUnsignedPercent(float value)
        {
            return $"{MathF.Max(0f, value) * 100f:0.#}%";
        }

        private static string FormatSignedNumber(float value)
        {
            if (MathF.Abs(value) < 0.05f)
                return "0";

            return value > 0f
                ? $"+{value:0.#}"
                : $"{value:0.#}";
        }

        private static string FormatSignedInt(int value)
        {
            return value > 0
                ? $"+{value}"
                : value.ToString();
        }

        private void SetSpecialValue(SpecialStat stat, int value)
        {
            if (Profile == null)
                return;

            var special = Profile.Special.With(stat, value);
            if (!special.IsValid)
                return;

            Profile = Profile.WithSpecial(special);
            SetDirty();
            UpdateSpecialControls();
            if (stat == SpecialStat.Charisma)
                BuildLoadoutSheet(); // #Cythisiax Fixed - Charisma changes the loadout points
            ApplyBodyScalePreview(); // #Cythisiax Fixed - keep the preview size when SPECIAL changes
        }

        private static string GetSpecialNameLoc(SpecialStat stat)
        {
            return stat switch
            {
                SpecialStat.Strength => "special-character-creation-strength",
                SpecialStat.Perception => "special-character-creation-perception",
                SpecialStat.Endurance => "special-character-creation-endurance",
                SpecialStat.Charisma => "special-character-creation-charisma",
                SpecialStat.Intelligence => "special-character-creation-intelligence",
                SpecialStat.Agility => "special-character-creation-agility",
                SpecialStat.Luck => "special-character-creation-luck",
                _ => "special-character-creation-strength",
            };
        }

        private static string GetSpecialDescriptionLoc(SpecialStat stat)
        {
            return stat switch
            {
                SpecialStat.Strength => "special-character-creation-description-strength",
                SpecialStat.Perception => "special-character-creation-description-perception",
                SpecialStat.Endurance => "special-character-creation-description-endurance",
                SpecialStat.Charisma => "special-character-creation-description-charisma",
                SpecialStat.Intelligence => "special-character-creation-description-intelligence",
                SpecialStat.Agility => "special-character-creation-description-agility",
                SpecialStat.Luck => "special-character-creation-description-luck",
                _ => "special-character-creation-description-strength",
            };
        }

    }
}
