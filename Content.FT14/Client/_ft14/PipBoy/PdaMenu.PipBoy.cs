// The fork's Pip-Boy look for Wizden's PDA window: bigger window, RobCo footer, battery readout, tips and a health
// readout on the home screen, green text-only program list. Only entities tagged as Pip-Boys get it.
using System.Linq;
using System.Numerics;
using Content.Client._ft14.PipBoy;
using Content.Client.Message;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Dataset;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.PDA;
using Content.Shared.Tag;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Client.PDA
{
    public sealed partial class PdaMenu
    {
        private static readonly ProtoId<TagPrototype> PipBoyTag = "MisfitsPipBoy";
        private static readonly ProtoId<LocalizedDatasetPrototype> PipBoyTips = "F14PipBoyTips";

        // fork canon: the fusion cell lasts about 100 years
        private const double PipBoyBatteryHours = 876_000;

        private bool _pipBoy;
        private EntityUid _pipBoyUid;
        private string _pipBoyTip = string.Empty;
        private RichTextLabel? _pipBoyNumber;
        private uint? _pipBoyShownNumber;
        private RichTextLabel? _pipBoyHealth;
        private RichTextLabel? _pipBoyConditions;

        /// <summary>Called once when the window is made. Does nothing for an ordinary PDA.</summary>
        public void SetupPipBoy(EntityUid uid)
        {
            var entMan = IoCManager.Resolve<IEntityManager>();
            if (!entMan.System<TagSystem>().HasTag(uid, PipBoyTag))
                return;

            _pipBoy = true;
            _pipBoyUid = uid;
            SetSize = new Vector2(700, 550);
            ContentFooterLabel.Text = Loc.GetString("f14-pipboy-content-footer");
            WindowFooterLabel.Text = Loc.GetString("f14-pipboy-window-footer");

            if (IoCManager.Resolve<IPrototypeManager>().TryIndex(PipBoyTips, out var tips))
                _pipBoyTip = Loc.GetString(IoCManager.Resolve<IRobustRandom>().Pick(tips.Values));

            if (PdaOwnerButton.Parent is { } home)
            {
                _pipBoyHealth = new RichTextLabel { Margin = new Thickness(0, 10, 0, 0) };
                _pipBoyConditions = new RichTextLabel { Margin = new Thickness(0, 2, 0, 0) };
                _pipBoyNumber = new RichTextLabel();
                _pipBoyNumber.SetMarkup(Loc.GetString("comp-pda-ui-pipboy-number-none"));
                home.AddChild(_pipBoyNumber);
                home.AddChild(_pipBoyHealth);
                home.AddChild(_pipBoyConditions);
            }
        }

        private void UpdatePipBoy(PdaUpdateState state)
        {
            if (!_pipBoy)
                return;

            // There are no stations here, the old Pip-Boy always named the town
            _stationName = Loc.GetString("f14-pipboy-location-name");
            StationNameLabel.SetMarkup(Loc.GetString("f14-pipboy-location", ("station", _stationName)));
            StationAlertLevelLabel.SetMarkup(Loc.GetString("f14-pipboy-weather",
                ("color", state.PdaOwnerInfo.StationAlertColor),
                ("level", _alertLevel)));
            _instructions = _pipBoyTip;
            StationAlertLevelInstructions.SetMarkup(Loc.GetString("f14-pipboy-tip", ("tip", _pipBoyTip)));
            UpdatePipBoyBattery();
            UpdatePipBoyHealth();
        }

        private void UpdatePipBoyNumber()
        {
            if (_pipBoyNumber == null)
                return;

            var entMan = IoCManager.Resolve<IEntityManager>();
            uint? number = null;
            if (entMan.System<ItemSlotsSystem>().GetItemOrNull(_pipBoyUid, PdaComponent.PdaIdSlotId) is { } card &&
                entMan.System<PipBoyNetworkSystem>().Numbers.TryGetValue(entMan.GetNetEntity(_pipBoyUid), out var known) &&
                known.Card == entMan.GetNetEntity(card))
            {
                number = known.Number;
            }

            if (number == _pipBoyShownNumber)
                return;

            _pipBoyShownNumber = number;
            _pipBoyNumber.SetMarkup(number is { } shown
                ? Loc.GetString("comp-pda-ui-pipboy-number", ("number", $"{shown:D4}"))
                : Loc.GetString("comp-pda-ui-pipboy-number-none"));
        }

        // Called every frame from PdaMenu.Draw, so the number is kept current here too
        private void UpdatePipBoyBattery()
        {
            UpdatePipBoyNumber();
            var elapsed = _gameTiming.CurTime.Subtract(_gameTicker.RoundStartTimeSpan);
            var left = TimeSpan.FromHours(Math.Max(0, PipBoyBatteryHours - elapsed.TotalHours));
            StationTimeLabel.SetMarkup(Loc.GetString("f14-pipboy-battery",
                ("time", $"{(int) left.TotalHours:N0}h {left.Minutes:D2}m {left.Seconds:D2}s")));
        }

        private void UpdatePipBoyHealth()
        {
            if (_pipBoyHealth == null || _pipBoyConditions == null)
                return;

            var entMan = IoCManager.Resolve<IEntityManager>();

            // the wearer is whatever mob the Pip-Boy sits inside
            EntityUid? holder = null;
            var current = _pipBoyUid;
            for (var i = 0; i < 5; i++)
            {
                if (!entMan.TryGetComponent<TransformComponent>(current, out var xform) || !xform.ParentUid.IsValid())
                    break;

                current = xform.ParentUid;
                if (!entMan.HasComponent<MobStateComponent>(current))
                    continue;

                holder = current;
                break;
            }

            if (holder is not { } mob || !entMan.TryGetComponent<MobStateComponent>(mob, out var mobState))
            {
                _pipBoyHealth.SetMarkup(Loc.GetString("pipboy-health-reattach"));
                _pipBoyConditions.SetMarkup(string.Empty);
                return;
            }

            var stateName = mobState.CurrentState switch
            {
                MobState.Alive => Loc.GetString("pipboy-health-state-alive"),
                MobState.Critical => Loc.GetString("pipboy-health-state-critical"),
                MobState.Dead => Loc.GetString("pipboy-health-state-dead"),
                _ => Loc.GetString("pipboy-health-state-unknown"),
            };
            _pipBoyHealth.SetMarkup(Loc.GetString("pipboy-health-status-line", ("state", stateName)));

            var conditions = new List<string>();
            if (entMan.TryGetComponent<DamageableComponent>(mob, out var damageable))
            {
                foreach (var (group, amount) in entMan.System<DamageableSystem>().GetDamagePerGroup((mob, damageable)))
                {
                    if (amount <= 0)
                        continue;

                    var color = group.Id switch
                    {
                        "Brute" => "orange",
                        "Burn" => "red",
                        "Toxin" => "lime",
                        "Airloss" => "deepskyblue",
                        "Genetic" => "mediumpurple",
                        _ => "white",
                    };
                    conditions.Add($"[color={color}]{group.Id}: {amount}[/color]");
                }
            }

            _pipBoyConditions.SetMarkup(conditions.Count > 0
                ? string.Join(" | ", conditions)
                : Loc.GetString("pipboy-health-no-conditions"));
        }

        private void StylePipBoyPrograms()
        {
            if (!_pipBoy)
                return;

            foreach (var item in ProgramList.Children.OfType<PdaProgramItem>())
            {
                item.SetPipBoy();
            }
        }
    }
}
