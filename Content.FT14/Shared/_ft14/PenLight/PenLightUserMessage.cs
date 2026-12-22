// #Cythisiax Added - ported from fork Content.Shared/Medical/PenLightUserMessage.cs
// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Serialization;

namespace Content.Shared._ft14.PenLight;

[Serializable, NetSerializable]
public sealed class PenLightUserMessage : BoundUserInterfaceMessage
{
    public readonly NetEntity? TargetEntity;
    public bool? Blind;
    public bool? Drunk;
    public bool? EyeDamage;
    public bool? Healthy;
    public bool? SeeingRainbows;

    public PenLightUserMessage(NetEntity? targetEntity, bool? blind, bool? drunk, bool? eyeDamage, bool? healthy, bool? seeingRainbows)
    {
        TargetEntity = targetEntity;
        Blind = blind;
        Drunk = drunk;
        EyeDamage = eyeDamage;
        Healthy = healthy;
        SeeingRainbows = seeingRainbows;
    }
}
