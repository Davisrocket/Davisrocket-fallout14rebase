// #Cythisiax Added - Fallout14 height and weight sliders: the lobby's link to the server
using System.Numerics;
using Content.Shared._ft14.BodyScale;

namespace Content.Client._ft14.BodyScale;

public sealed partial class F14BodyScalePreferenceSystem : EntitySystem
{
    /// <summary>The open editor. Set, not added to, so a closed editor is never kept alive by this system.</summary>
    public Action<BodyScaleStateEvent>? Handler;

    /// <summary>The lobby's character preview. Called when a slot's saved size becomes known or changes.</summary>
    public Action? LobbyHandler;

    // last size known per character slot (X width, Y height). A slot with nothing saved isn't in here.
    private readonly Dictionary<int, Vector2> _saved = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<BodyScaleStateEvent>(OnState);
    }

    private void OnState(BodyScaleStateEvent ev)
    {
        if (ev.Saved)
            _saved[ev.Slot] = new Vector2(ev.Width, ev.Height);
        else
            _saved.Remove(ev.Slot);

        Handler?.Invoke(ev);
        LobbyHandler?.Invoke();
    }

    public bool TryGetSaved(int slot, out Vector2 scale) => _saved.TryGetValue(slot, out scale);

    public void Request(int slot) => RaiseNetworkEvent(new RequestBodyScaleEvent(slot));

    public void Save(int slot, string characterName, float height, float width)
    {
        if (string.IsNullOrWhiteSpace(characterName))
            return;

        RaiseNetworkEvent(new SaveBodyScaleEvent(slot, characterName, height, width));

        // show the new size right away, the server confirms it once it's stored
        _saved[slot] = new Vector2(width, height);
        LobbyHandler?.Invoke();
    }
}
