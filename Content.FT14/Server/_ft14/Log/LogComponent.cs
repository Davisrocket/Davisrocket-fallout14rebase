// #Cythisiax Added - ported from fork Content.Server/Botany/Components/LogComponent.cs
// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Log;

// TODO: This should probably be merged with SliceableFood somehow or made into a more generic Choppable.
// Yeah this is pretty trash. also consolidating this type of behavior will avoid future transform parenting bugs (see #6090).

[RegisterComponent]
[Access(typeof(LogSystem))]
public sealed partial class LogComponent : Component
{
    [DataField("spawnedPrototype")]
    public EntProtoId SpawnedPrototype = "MaterialWoodPlank1";

    [DataField("spawnCount")] public int SpawnCount = 2;

    /// Misfits
    [DataField]
    public bool GrinderChoppable;
}
