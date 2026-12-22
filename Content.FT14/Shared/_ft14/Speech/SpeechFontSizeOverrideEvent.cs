// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Speech;
using Robust.Shared.Prototypes; // #Cythisiax Added - Wizden has no global using for this

namespace Content.Shared._ft14.Common.Speech;

/// <summary>
/// Event raised on a speech source to allow replacing the font used.
/// </summary>
[ByRefEvent]
public record struct SpeechFontSizeOverrideEvent(int FontSize, bool IsActive = false, bool AffectRadio = false, bool AffectChat = false, ProtoId<SpeechSoundsPrototype>? SpeechSounds = null);
