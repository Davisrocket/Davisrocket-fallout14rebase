// #Cythisiax Added - the fork's Perks and Pets tabs, as a partial of Wizden's editor. They replace Wizden's single Traits
// list; both still read and write the character's own trait preferences. Also keeps the tabs in the fork's order.
using System.Linq;
using System.Text;
using Content.Client._ft14.Lobby;
using Content.Shared._ft14.Roles;
using Content.Shared._ft14.Traits;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Content.Shared.Traits;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.Lobby.UI;

public sealed partial class HumanoidProfileEditor
{
    private static readonly Color OverBudgetColor = Color.FromHex("#ff7f73");

    private PerkTabControls? _perksTab;
    private PerkTabControls? _petsTab;

    // The traits the trees were last built from, so a click only updates the buttons and the scroll position stays put.
    private List<string>? _builtPerks;

    private sealed record PerkTabControls(BoxContainer Tab, Label Points, ProgressBar Bar, Label Caps, PerkTreeView Tree, Label Empty);

    private void AddPerkTabs()
    {
        _perksTab = BuildPerkTab("humanoid-profile-editor-traits-tab");
        _petsTab = BuildPerkTab("humanoid-profile-editor-pets-tab");
        _perksTab.Caps.Visible = false;
    }

    private PerkTabControls BuildPerkTab(string title)
    {
        var points = new Label { HorizontalAlignment = HAlignment.Center };
        var bar = new ProgressBar { MaxHeight = 8, MinHeight = 8, Margin = new Thickness(0, 5) };
        var caps = new Label { HorizontalAlignment = HAlignment.Center, FontColorOverride = Color.Gray, Margin = new Thickness(0, 0, 0, 5) };
        var empty = new Label { Text = Loc.GetString("humanoid-profile-editor-no-traits"), FontColorOverride = Color.Gray, Visible = false };
        var tree = new PerkTreeView { Margin = new Thickness(0, 0, 12, 0) };
        tree.PerkToggled += OnPerkToggled;

        var tab = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(10),
            Children =
            {
                points,
                bar,
                caps,
                empty,
                new ScrollContainer { HScrollEnabled = true, VerticalExpand = true, Children = { tree } },
            },
        };
        TabContainer.AddChild(tab);
        TabContainer.SetTabTitle(tab, Loc.GetString(title));

        // Jobs, SPECIAL and species picked in other tabs change what qualifies.
        tab.OnVisibilityChanged += args =>
        {
            if (args.Visible)
                RefreshPerkTabs();
        };

        return new PerkTabControls(tab, points, bar, caps, tree, empty);
    }

    /// <summary>Puts the tabs in the fork's order; anything not listed (Description) stays after them.</summary>
    private void OrderTabs()
    {
        var position = 0;
        foreach (var tab in new Control?[] { AppearanceTab, _specialTab, _perksTab?.Tab, _petsTab?.Tab, JobsTab, _sheetTab, MarkingsTab })
        {
            tab?.SetPositionInParent(position++);
        }
    }

    private void RefreshPerkTabs()
    {
        if (_perksTab == null || _petsTab == null)
            return;

        _prototypeManager.TryIndex(Profile?.Species, out SpeciesPrototype? species);
        var traits = _prototypeManager.EnumeratePrototypes<TraitPrototype>()
            .Where(t => species == null || species.AllowsTrait(t, _prototypeManager))
            .OrderBy(t => t.Tier)
            .ThenByDescending(t => t.Cost)
            .ThenBy(t => Loc.GetString(t.Name))
            .ToList();

        var ids = traits.Select(t => t.ID).ToList();
        if (_builtPerks == null || !_builtPerks.SequenceEqual(ids))
        {
            _builtPerks = ids;
            _perksTab.Tree.SetBranches(BuildBranches(traits.Where(t => !TraitBudget.IsPet(t))));
            _petsTab.Tree.SetBranches(BuildBranches(traits.Where(TraitBudget.IsPet)));

            var hasPets = traits.Any(TraitBudget.IsPet);
            _perksTab.Empty.Visible = traits.All(TraitBudget.IsPet);
            _petsTab.Empty.Visible = !hasPets;
        }

        // Fallout14's restricted species (robots, creatures) only show the tabs they can use.
        var restricted = species is { RestrictedCustomization: true };
        TabContainer.SetTabVisible(_perksTab.Tab, !restricted || !_perksTab.Empty.Visible);
        TabContainer.SetTabVisible(_petsTab.Tab, !restricted || !_petsTab.Empty.Visible);
        TabContainer.SetTabVisible(MarkingsTab, !restricted);
        // Hiding a tab does not close it if it is the open one.
        if (!TabContainer.GetTabVisible(TabContainer.CurrentTab))
            TabContainer.CurrentTab = 0;

        UpdatePerkPoints(_perksTab, _petsTab);
        _perksTab.Tree.UpdateStates(GetPerkState);
        _petsTab.Tree.UpdateStates(GetPerkState);
    }

    private List<PerkBranch> BuildBranches(IEnumerable<TraitPrototype> traits)
    {
        return traits
            .GroupBy(t => t.Category is { } id && _prototypeManager.TryIndex(id, out var category)
                ? Loc.GetString(category.Name)
                : Loc.GetString("humanoid-profile-editor-perks-other"))
            // Pets go small, medium, large; everything else is alphabetical.
            .OrderBy(g => PetSizeOrder(g.First()))
            .ThenBy(g => g.Key)
            .Select(g => new PerkBranch(g.Key, g
                .Select(t => new PerkEntry(t.ID, Loc.GetString(t.Name), t.Cost, t.Tier, GetNeededPerk(t)))
                .ToList()))
            .ToList();
    }

    private static int PetSizeOrder(TraitPrototype trait)
    {
        return trait.Category?.Id switch
        {
            TraitBudget.PetsMedium => 1,
            TraitBudget.PetsLarge => 2,
            _ => 0,
        };
    }

    private static string? GetNeededPerk(TraitPrototype trait)
    {
        var needed = trait.Requirements.OfType<CharacterTraitRequirement>().FirstOrDefault(r => !r.Inverted && r.Traits.Count > 0);
        return needed?.Traits[0].Id;
    }

    private void UpdatePerkPoints(PerkTabControls perks, PerkTabControls pets)
    {
        var picked = Profile?.TraitPreferences.Where(_prototypeManager.HasIndex).Select(_prototypeManager.Index).ToList()
                     ?? new List<TraitPrototype>();
        var (perkLeft, petLeft) = TraitBudget.PointsLeft(picked, _cfgManager);
        var perkCount = picked.Count(t => !TraitBudget.IsPet(t));

        SetPoints(perks, perkLeft, _cfgManager.GetCVar(TraitBudgetCVars.TraitsDefaultPoints));
        perks.Points.Text = Loc.GetString("humanoid-profile-editor-perks-header",
            ("points", perkLeft), ("perks", perkCount), ("max", _cfgManager.GetCVar(TraitBudgetCVars.TraitsMax)));

        var petMax = _cfgManager.GetCVar(TraitBudgetCVars.PetsDefaultPoints);
        SetPoints(pets, petLeft, petMax);
        pets.Points.Text = Loc.GetString("humanoid-profile-editor-pets-points-label", ("points", petLeft), ("max", petMax));
        pets.Caps.Text = Loc.GetString("humanoid-profile-editor-pets-caps-label",
            ("large", _cfgManager.GetCVar(TraitBudgetCVars.PetsMaxLarge)),
            ("medium", _cfgManager.GetCVar(TraitBudgetCVars.PetsMaxMedium)),
            ("small", _cfgManager.GetCVar(TraitBudgetCVars.PetsMaxSmall)),
            ("total", _cfgManager.GetCVar(TraitBudgetCVars.PetsMaxTotal)));
    }

    private static void SetPoints(PerkTabControls tab, int left, int max)
    {
        tab.Bar.MaxValue = Math.Max(max, 1);
        tab.Bar.Value = Math.Clamp(left, 0, Math.Max(max, 1));
        // Dropping a drawback can leave the perks it paid for over budget; saving would trim them, so make it visible.
        tab.Points.FontColorOverride = left < 0 ? OverBudgetColor : null;
    }

    private PerkState GetPerkState(string id)
    {
        var trait = _prototypeManager.Index<TraitPrototype>(id);
        var owned = Profile?.TraitPreferences.Contains(id) == true;
        var usable = PerkRequirementsMet(trait, out var reason);

        var tooltip = new StringBuilder();
        tooltip.Append(trait.Description is { } description ? Loc.GetString(description) : Loc.GetString(trait.Name));
        if (!usable && reason != null)
            tooltip.Append('\n').Append(reason.ToMarkup());

        return new PerkState(owned, !usable, tooltip.ToString());
    }

    /// <summary>
    /// Whether the character qualifies for a perk with their top priority job (the fallback job if none is enabled).
    /// The played job and playtime are only known at spawn, where the final check runs.
    /// </summary>
    private bool PerkRequirementsMet(TraitPrototype trait, out FormattedMessage? reason)
    {
        reason = null;
        if (Profile is not { } profile || trait.Requirements.Count == 0)
            return true;

        // judging by any enabled job let a character pick another faction's pets
        var enabled = profile.JobPriorities.Where(kv => kv.Value != JobPriority.Never).ToList();
        var top = enabled.Count == 0 ? JobPriority.Never : enabled.Max(kv => kv.Value);
        var jobs = enabled
            .Where(kv => kv.Value == top)
            .Select(kv => kv.Key.Id)
            .DefaultIfEmpty(GameTicker.FallbackOverflowJob.Id);
        foreach (var job in jobs)
        {
            if (TraitRequirementGate.TryMet(trait, TraitRequirementGate.ForProfile(job, profile, null), _entManager, _prototypeManager, out reason))
                return true;
        }

        return false;
    }

    private void OnPerkToggled(string id, bool pick)
    {
        // Picking over the budget or a pet cap leaves the profile as it was, and the refresh below unpresses the button.
        Profile = pick
            ? Profile?.WithTraitPreference(id, _prototypeManager)
            : WithoutPerk(Profile, id);

        SetDirty();
        RefreshPerkTabs();
    }

    /// <summary>Takes a perk off along with every picked perk further down its tree.</summary>
    private HumanoidCharacterProfile? WithoutPerk(HumanoidCharacterProfile? profile, string id)
    {
        if (profile == null)
            return null;

        var result = profile.WithoutTraitPreference(id, _prototypeManager);
        while (true)
        {
            var orphan = result.TraitPreferences.FirstOrNull(p => _prototypeManager.TryIndex(p, out var trait)
                && trait.Requirements.OfType<CharacterTraitRequirement>().Any(r => !r.Inverted
                    && r.Traits.Count > 0
                    && !r.Traits.Any(needed => result.TraitPreferences.Contains(needed))));
            if (orphan is not { } remove)
                return result;

            result = result.WithoutTraitPreference(remove, _prototypeManager);
        }
    }
}
