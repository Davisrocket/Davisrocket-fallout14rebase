// #Cythisiax Added - the lobby's character preview shows the saved height and weight, not only the character editor
using Content.Client._ft14.BodyScale;
using Content.Shared._ft14.BodyScale;
using Content.Shared.Preferences;
using Robust.Client.GameObjects;

namespace Content.Client.Lobby;

public sealed partial class LobbyUIController
{
    /// <summary>
    /// Sizes the lobby preview for the selected character. The editor asks the server for the selected slot whenever
    /// the character setup reloads, so this runs again through the handler once the answer (or a save) arrives.
    /// </summary>
    private void ApplyLobbyBodyScale()
    {
        var bodyScale = EntityManager.System<F14BodyScalePreferenceSystem>();
        bodyScale.LobbyHandler = ApplyLobbyBodyScale;

        if (PreviewPanel is not { } panel
            || _preferencesManager.Preferences is not { SelectedCharacter: HumanoidCharacterProfile profile } prefs)
            return;

        var view = panel.ProfilePreviewSpriteView;
        if (!EntityManager.TryGetComponent<SpriteComponent>(view.PreviewDummy, out var sprite))
            return;

        var range = F14BodyScalePrototype.For(_prototypeManager, profile.Species);
        var scale = range.Default;
        if (!range.Fixed && bodyScale.TryGetSaved(prefs.SelectedCharacterIndex, out var saved))
            scale = range.Clamp(saved.Y, saved.X);

        EntityManager.System<SpriteSystem>().SetScale((view.PreviewDummy, sprite), scale);
        view.InvalidateMeasure();
    }
}
