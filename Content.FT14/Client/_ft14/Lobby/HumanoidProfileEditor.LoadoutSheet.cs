// #Cythisiax Added - The Loadout tab of the character editor is the Loadout sheet (ported from the fork's
// Content.Client/Lobby/UI/HumanoidProfileEditor.LoadoutSheet.cs onto Wizden's editor, as a partial like the SPECIAL tab).
// A dropdown on top lists the roles this character has turned on in the Jobs tab; picking one shows that role's sheet
// with its faction gear and the normal loadout list together, and every role keeps its own picks and points (Wizden's
// per-role RoleLoadout). Loadout picks go straight onto the character. Faction gear picks wait here until the character
// is saved, then go to the server with it; the server also says which rank pin they wear in the role. Next to the role
// dropdown a red Loadout Not Saved button shows while the role was never saved; clicking it saves the character with
// that role set up, then it turns into a green Saved. The Loadout button on each row of the Jobs tab opens this tab on
// that role, it replaces Wizden's per-job loadout window.

using System.Linq;
using Content.Client._ft14.LoadoutKit;
using Content.Client.Stylesheets;
using Content.Shared._ft14.LoadoutKit;
using Content.Shared.Preferences;
using Content.Shared._ft14.Loadouts; // #Cythisiax Added
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Lobby.UI
{
    public sealed partial class HumanoidProfileEditor
    {
        private BoxContainer? _sheetTab;
        private OptionButton? _sheetRoleButton;
        private BoxContainer? _sheetHost;
        private LoadoutSheet? _sheet;
        private readonly List<string> _sheetRoles = new();
        private string? _sheetRole;
        private Button? _sheetSaveState;

        // a role asked for from outside, listed even when it's not turned on in the Jobs tab
        private string? _sheetForcedRole;

        // faction gear edits per role, sent when the character is saved
        private readonly Dictionary<string, List<LoadoutKitPick>> _pendingKits = new();

        private LoadoutKitPreferenceSystem KitSystem => _entManager.System<LoadoutKitPreferenceSystem>();

        /// <summary>Builds the Loadout tab and adds it to the editor's tab container.</summary>
        private void AddLoadoutSheetTab()
        {
            var roleButton = new OptionButton { MinWidth = 260 };
            _sheetRoleButton = roleButton;
            roleButton.OnItemSelected += args =>
            {
                roleButton.SelectId(args.Id);
                if (args.Id < 0 || args.Id >= _sheetRoles.Count)
                    return;

                _sheetRole = _sheetRoles[args.Id];
                BuildLoadoutSheet();
            };

            _sheetHost = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                VerticalExpand = true,
                HorizontalExpand = true,
            };

            _sheetTab = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                Margin = new Thickness(10),
                HorizontalExpand = true,
                VerticalExpand = true,
            };
            _sheetTab.AddChild(new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Horizontal,
                SeparationOverride = 8,
                Margin = new Thickness(0f, 0f, 0f, 8f),
                Children =
                {
                    new Label { Text = Loc.GetString("loadout-sheet-role") },
                    roleButton,
                    BuildSheetSaveState(),
                },
            });
            _sheetTab.AddChild(_sheetHost);

            TabContainer.AddChild(_sheetTab);
            TabContainer.SetTabTitle(TabContainer.ChildCount - 1, Loc.GetString("f14-profile-editor-loadout-tab"));

            // rebuilt every time the tab is opened so job and stat changes made in other tabs show up;
            // the sheet has its own character, so the big preview on the right hides while this tab is open
            _sheetTab.OnVisibilityChanged += tab =>
            {
                SpriteView.Visible = !tab.Visible;
                if (tab.Visible)
                    RefreshLoadoutSheet();
            };

            KitSystem.StateReceived += OnSheetKitState;
        }

        private Button BuildSheetSaveState()
        {
            _sheetSaveState = new Button { MinWidth = 150 };
            _sheetSaveState.OnPressed += _ =>
            {
                if (Profile == null || _sheetRole == null || SheetRoleSaved())
                    return;

                if (!Profile.HasRoleLoadout(_sheetRole))
                    Profile = Profile.WithRolePicks(_sheetRole, _sheet?.LoadoutPicks() ?? Profile.RolePicks(_sheetRole), _prototypeManager);

                SaveLoadoutSheetKits();
                Save?.Invoke();
                UpdateSheetSaveState();
            };
            return _sheetSaveState;
        }

        // saved means the stored character has this role set up and nothing is waiting to be saved
        private bool SheetRoleSaved()
        {
            if (_sheetRole == null || IsDirty || CharacterSlot is not { } slot
                || _preferencesManager.Preferences?.Characters.GetValueOrDefault(slot) is not HumanoidCharacterProfile stored)
                return false;

            return stored.HasRoleLoadout(_sheetRole);
        }

        private void UpdateSheetSaveState()
        {
            if (_sheetSaveState == null)
                return;

            var saved = SheetRoleSaved();
            _sheetSaveState.Text = Loc.GetString(saved ? "loadout-sheet-saved" : "loadout-sheet-not-saved");
            _sheetSaveState.StyleClasses.Remove(StyleClass.Negative);
            _sheetSaveState.StyleClasses.Remove(StyleClass.Positive);
            _sheetSaveState.StyleClasses.Add(saved ? StyleClass.Positive : StyleClass.Negative);
            _sheetSaveState.Visible = Profile != null && _sheetRole != null;
        }

        /// <summary>Opens the Loadout tab on one role, for the Jobs tab's Loadout buttons and the join reminder's Customize.</summary>
        public void OpenLoadoutFor(string job)
        {
            if (_sheetTab == null)
                return;

            _sheetForcedRole = job;
            _sheetRole = job;
            TabContainer.CurrentTab = _sheetTab.GetPositionInParent();
            RefreshLoadoutSheet();
        }

        // a different character or a reset throws away faction gear edits that weren't saved
        private void ResetLoadoutSheet()
        {
            _pendingKits.Clear();
            if (_sheetTab is { Visible: true })
                RefreshLoadoutSheet();
        }

        private void RefreshLoadoutSheet()
        {
            if (_sheetRoleButton == null)
                return;

            _sheetRoles.Clear();
            _sheetRoleButton.Clear();

            if (Profile != null)
            {
                foreach (var (job, _) in Profile.JobPriorities
                    .Where(p => p.Value != JobPriority.Never && _prototypeManager.HasIndex<JobPrototype>(p.Key))
                    .OrderByDescending(p => p.Value))
                {
                    _sheetRoles.Add(job.Id);
                }

                if (_sheetForcedRole != null && !_sheetRoles.Contains(_sheetForcedRole)
                    && _prototypeManager.HasIndex<JobPrototype>(_sheetForcedRole))
                    _sheetRoles.Add(_sheetForcedRole);
            }

            for (var i = 0; i < _sheetRoles.Count; i++)
                _sheetRoleButton.AddItem(_prototypeManager.Index<JobPrototype>(_sheetRoles[i]).LocalizedName, i);

            if (_sheetRole == null || !_sheetRoles.Contains(_sheetRole))
                _sheetRole = _sheetRoles.FirstOrDefault();

            if (_sheetRole != null)
                _sheetRoleButton.SelectId(_sheetRoles.IndexOf(_sheetRole));

            BuildLoadoutSheet();
        }

        private void BuildLoadoutSheet()
        {
            _sheet?.Orphan();
            _sheet = null;
            UpdateSheetSaveState();
            if (_sheetHost == null)
                return;

            _sheetHost.RemoveAllChildren();

            if (Profile == null || _sheetRole == null
                || !_prototypeManager.TryIndex<JobPrototype>(_sheetRole, out var job)
                || LoadoutKitPrototype.LayoutFor(_prototypeManager, job.ID) is not { } layout)
            {
                _sheetHost.AddChild(new Label { Text = Loc.GetString("loadout-sheet-no-roles") });
                return;
            }

            var kit = LoadoutKitPrototype.ForJob(_prototypeManager, job.ID);
            var role = job.ID;
            var budget = _prototypeManager.TryIndex<RoleLoadoutPrototype>(F14RoleLoadoutExtensions.RoleIdFor(role), out var roleProto)
                ? roleProto.PointsFor(Profile) ?? 0 // #Cythisiax Fixed - Charisma counts
                : 0;

            _sheet = new LoadoutSheet(job, Profile, layout, kit, true, budget);
            _sheet.SetLoadoutPicks(Profile.RolePicks(role));

            _sheet.LoadoutChanged += () =>
            {
                if (Profile == null || _sheet == null)
                    return;

                Profile = Profile.WithRolePicks(role, _sheet.LoadoutPicks(), _prototypeManager);
                SetDirty();
                if (_pendingKits.Count > 0)
                    IsDirty = true;
                ReloadPreview();
            };

            // a renamed or tinted pick goes on the character too, without redrawing the big preview for every key press
            _sheet.CustomChanged += () =>
            {
                if (Profile == null || _sheet == null)
                    return;

                Profile = Profile.WithRolePicks(role, _sheet.LoadoutPicks(), _prototypeManager);
                SetDirty();
                if (_pendingKits.Count > 0)
                    IsDirty = true;
                UpdateSheetSaveState();
            };

            _sheet.KitChanged += () =>
            {
                if (_sheet == null)
                    return;

                _pendingKits[role] = _sheet.KitPicks();

                // the role's own set, so the reminder at join knows this role was set up
                if (Profile != null && !Profile.HasRoleLoadout(role))
                    Profile = Profile.WithRolePicks(role, _sheet.LoadoutPicks(), _prototypeManager);

                IsDirty = true;
            };

            _sheetHost.AddChild(_sheet);

            if (kit == null)
                return;

            // asked every time even with unsaved picks, the answer carries the rank pin they wear
            if (_pendingKits.TryGetValue(role, out var pending))
                _sheet.SetKitPicks(pending);

            KitSystem.Request(Profile.Name, role);
        }

        private void OnSheetKitState(LoadoutKitStateEvent ev)
        {
            // the editor was closed: stop listening
            if (Disposed)
            {
                KitSystem.StateReceived -= OnSheetKitState;
                return;
            }

            if (_sheet == null || Profile?.Name != ev.CharacterName || _sheet.Job.ID != ev.Job)
                return;

            _sheet.Pin = ev.Pin;
            if (!_pendingKits.ContainsKey(ev.Job))
                _sheet.SetKitPicks(ev.Picks);
        }

        private void SaveLoadoutSheetKits()
        {
            if (Profile == null)
                return;

            foreach (var (job, picks) in _pendingKits)
                KitSystem.Save(Profile.Name, job, picks);

            _pendingKits.Clear();
        }
    }
}
