// #Cythisiax Added - ported from fork Content.Shared/Showers/ShowerComponent.cs
// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Shower;

/// <summary>
/// showers that can be enabled
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ShowerComponent : Component
{
    /// <summary>
    /// Toggles shower.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool ToggleShower;

    [DataField("enableShowerSound")]
    public SoundSpecifier EnableShowerSound = new SoundPathSpecifier("/Audio/_ft14/Ambience/Objects/shower_enable.ogg");

    public EntityUid? PlayingStream;

    [DataField("loopingSound")]
    public SoundSpecifier LoopingSound = new SoundPathSpecifier("/Audio/_ft14/Ambience/Objects/shower_running.ogg");
}

[Serializable, NetSerializable]
public enum ShowerVisuals : byte
{
    ShowerVisualState,
}

[Serializable, NetSerializable]
public enum ShowerVisualState : byte
{
    Off,
    On
}
