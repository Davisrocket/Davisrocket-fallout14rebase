// #Cythisiax Added - Custom loadout kit on the client. Opens the kit builder for a role from the lobby
// or latejoin list with the character's look for the preview, asks the server what's saved and sends
// the player's kit back when they hit save. The character setup Loadout tab listens here too, it asks
// for each role's kit as it's shown and saves them when the character is saved.
// Saving from the kit window also tells the loadout reminder the role has been set up.

using Content.Shared._ft14.LoadoutKit;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client._ft14.LoadoutKit;

public sealed partial class LoadoutKitPreferenceSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototypes = default!;

    private LoadoutKitWindow? _window;

    // #Cythisiax Added - saved picks per character and job, so the lobby preview can show the frame they spawn in
    private readonly Dictionary<(string Character, string Job), List<LoadoutKitPick>> _saved = new();
    private readonly HashSet<(string Character, string Job)> _requested = new();

    public event Action<LoadoutKitStateEvent>? StateReceived;

    // the kit window saved a role, with the character name and job
    public event Action<string?, string>? WindowSaved;

    public override void Initialize()
    {
        SubscribeNetworkEvent<LoadoutKitStateEvent>(OnState);
    }

    public override void Shutdown()
    {
        _window?.Close();
        _window = null;
    }

    private void OnState(LoadoutKitStateEvent ev)
    {
        _saved[(ev.CharacterName, ev.Job)] = ev.Picks; // #Cythisiax Added - before the listeners, they read it
        StateReceived?.Invoke(ev);

        if (_window is { Disposed: false } window
            && window.CharacterName == ev.CharacterName
            && window.Job.ID == ev.Job)
            window.SetPicks(ev.Picks, ev.Saved, ev.Pin);
    }

    public bool HasKit(JobPrototype job)
    {
        // #Cythisiax Fixed - robot, synth and follower jobs get no loadout gear (SpawnLoadout: false), so no Loadout sheet for them
        return job.SpawnLoadout && LoadoutKitPrototype.ForJob(_prototypes, job.ID) != null;
    }

    // #Cythisiax Added - the power armour frame this character spawns inside as this job, null for none. Asks the
    // server for the saved picks the first time; StateReceived fires when they arrive.
    public string? FrameFor(HumanoidCharacterProfile profile, JobPrototype job)
    {
        if (!job.SpawnLoadout || LoadoutKitPrototype.ForJob(_prototypes, job.ID) is not { } kit)
            return null;

        return LoadoutKitFrames.FrameFor(_prototypes, Factory, kit, job.ID, SavedPicks(profile.Name, job.ID), profile);
    }

    // #Cythisiax Added - the saved picks for this character and job, empty until the server answers. Asks once;
    // StateReceived fires when they arrive (issue 192).
    public IReadOnlyList<LoadoutKitPick> SavedPicks(string characterName, string job)
    {
        var key = (characterName, job);
        if (_saved.TryGetValue(key, out var picks))
            return picks;

        if (_requested.Add(key))
            Request(characterName, job);

        return Array.Empty<LoadoutKitPick>();
    }

    // Small Kit button for a role row, null when the role has no kit list
    public Button? BuildButton(Func<HumanoidCharacterProfile?> profile, JobPrototype job)
    {
        if (!HasKit(job))
            return null;

        var button = new Button
        {
            Text = Loc.GetString("loadout-kit-button"),
            ToolTip = Loc.GetString("loadout-kit-button-tooltip"),
            VerticalAlignment = Control.VAlignment.Center,
            Margin = new Thickness(3f, 0f, 3f, 0f),
        };
        button.OnPressed += _ => Open(profile(), job);
        return button;
    }

    public void Open(HumanoidCharacterProfile? profile, JobPrototype job)
    {
        if (LoadoutKitPrototype.ForJob(_prototypes, job.ID) is not { } kit)
            return;

        var characterName = profile?.Name;
        _window?.Close();
        _window = new LoadoutKitWindow(kit, job, profile);
        _window.OnSave += picks =>
        {
            Save(characterName, job.ID, picks);
            WindowSaved?.Invoke(characterName, job.ID);
        };
        _window.OnClose += () => _window = null;
        _window.OpenCentered();

        Request(characterName, job.ID);
    }

    public void Request(string? characterName, string job)
    {
        if (!string.IsNullOrWhiteSpace(characterName))
            RaiseNetworkEvent(new RequestLoadoutKitEvent(characterName, job));
    }

    public void Save(string? characterName, string job, List<LoadoutKitPick> picks)
    {
        if (!string.IsNullOrWhiteSpace(characterName))
            RaiseNetworkEvent(new SaveLoadoutKitEvent(characterName, job, picks));
    }
}
