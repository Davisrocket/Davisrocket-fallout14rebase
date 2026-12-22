// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates; // #Cythisiax Added - Wizden has no global using for this

namespace Content.Shared._ft14.Speech;

[RegisterComponent, NetworkedComponent]
public sealed partial class SpeechFontOverrideComponent : Component
{
    [DataField]
    public string? Font;

    // Added to the chat font size of whatever this entity says.
    [DataField]
    public int FontSizeBonus;

    [DataField]
    public bool SourceOnly = true;
}
