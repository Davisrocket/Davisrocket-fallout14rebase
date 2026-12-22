// #Cythisiax Added - The lobby character preview shows the power armour frame when the character spawns inside one.
// A frame can't be worn, so it takes the character's place in the preview, the same way it hides them in the round.
// #Cythisiax Added - the saved faction kit picks are put on the preview here too (issue 192).
using System.Linq;
using Content.Client._ft14.LoadoutKit;
using Content.Shared._ft14.LoadoutKit;
using Content.Shared.Clothing;
using Content.Shared.Preferences;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Robust.Shared.Map;

namespace Content.Client.Lobby.UI.ProfileEditorControls;

public sealed partial class ProfilePreviewSpriteView
{
    /// <summary>Off for the Loadout sheet, which shows the frame of its own unsaved picks through ShowFrame.</summary>
    public bool AutoFrame = true;

    private EntityUid? _frame;
    private HumanoidCharacterProfile? _frameProfile;
    private JobPrototype? _frameJob;
    private LoadoutKitPreferenceSystem? _kits;
    private List<LoadoutKitPick> _appliedPicks = new(); // #Cythisiax Added - kit picks the dummy is wearing (issue 192)

    protected override void EnteredTree()
    {
        base.EnteredTree();

        if (EntMan.TrySystem(out _kits))
            _kits.StateReceived += OnKitState;
    }

    private void StopFrameUpdates()
    {
        if (_kits != null)
            _kits.StateReceived -= OnKitState;
        _kits = null;
    }

    private void OnKitState(LoadoutKitStateEvent ev)
    {
        if (AutoFrame && EntMan.EntityExists(PreviewDummy)
            && _frameProfile?.Name == ev.CharacterName && _frameJob?.ID == ev.Job)
        {
            RedressKit(); // #Cythisiax Added - (issue 192)
            RefreshFrame();
        }
    }

    // #Cythisiax Added - the saved kit picks that change what the previewed job wears. Nothing keeps the role's
    // piece at spawn, so it is left out here too (issue 192).
    private List<LoadoutKitPick> PreviewPicks(out LoadoutKitPrototype? kit)
    {
        kit = null;
        if (_frameProfile == null || _frameJob is not { SpawnLoadout: true } job)
            return new List<LoadoutKitPick>();

        kit = LoadoutKitPrototype.ForJob(_prototypeManager, job.ID);
        if (kit == null)
            return new List<LoadoutKitPick>();

        return EntMan.System<LoadoutKitPreferenceSystem>()
            .SavedPicks(_frameProfile.Name, job.ID)
            .Where(p => p.Item != LoadoutKitPick.Empty)
            .ToList();
    }

    private void DressKit()
    {
        _appliedPicks = PreviewPicks(out var kit);
        if (kit != null && _appliedPicks.Count > 0)
            LoadoutKitPreviewDresser.Dress(EntMan, _prototypeManager, PreviewDummy, kit, _appliedPicks);
    }

    // #Cythisiax Added - the picks arrived or changed after the dummy was built. Redresses the same dummy, so its
    // look and body size stay as they are (issue 192).
    private void RedressKit()
    {
        if (_frameProfile == null || _frameJob == null || PreviewPicks(out _).SequenceEqual(_appliedPicks))
            return;

        GiveDummyJobClothes(_frameProfile, _frameJob);

        var roleId = LoadoutSystem.GetJobPrototype(_frameJob.ID);
        if (_prototypeManager.HasIndex<RoleLoadoutPrototype>(roleId))
        {
            GiveDummyLoadout(_frameProfile.GetLoadoutOrDefault(roleId, _playerManager.LocalSession,
                _frameProfile.Species, EntMan, _prototypeManager));
        }

        DressKit();
    }

    private void UpdateFrame(HumanoidCharacterProfile profile, JobPrototype? job, bool showClothes)
    {
        if (!AutoFrame)
            return;

        _frameProfile = showClothes ? profile : null;
        _frameJob = showClothes ? job ?? GetPreferredJob(profile) : null;
        DressKit(); // #Cythisiax Added - (issue 192)
        RefreshFrame();
    }

    private void RefreshFrame()
    {
        ShowFrame(_frameProfile != null && _frameJob != null
            ? EntMan.System<LoadoutKitPreferenceSystem>().FrameFor(_frameProfile, _frameJob)
            : null);
    }

    /// <summary>Shows this frame in place of the character, or the character again when null.</summary>
    public void ShowFrame(string? frame)
    {
        DeleteFrame();
        if (frame == null)
        {
            SetEntity(PreviewDummy);
            return;
        }

        _frame = EntMan.SpawnEntity(frame, MapCoordinates.Nullspace);
        SetEntity(_frame);
    }

    private void DeleteFrame()
    {
        if (_frame is { } old)
            EntMan.DeleteEntity(old);
        _frame = null;
    }
}
