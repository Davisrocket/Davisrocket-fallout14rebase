// #Cythisiax Added - ported from fork Content.Shared/Medical/PenLightComponent.cs
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.PenLight;

/// <summary>
///     This for penlights; a tool used to check for eye damage.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class PenLightComponent : Component
{
    /// <summary>
    ///     Cooldown Time, exams take a bit
    /// </summary>
    [AutoPausedField]
    public TimeSpan? NextExamTime;

    /// <summary>
    ///     The min time between exams
    /// </summary>
    [DataField]
    public TimeSpan ExamDelay = TimeSpan.FromSeconds(3);

    /// <summary>
    ///     How long the doafter for the exam takes
    /// </summary>
    [DataField(required: true)]
    public float ExamSpeed { get; set; }
}

[Serializable, NetSerializable]
public sealed partial class PenLightDoAfterEvent : SimpleDoAfterEvent { }
