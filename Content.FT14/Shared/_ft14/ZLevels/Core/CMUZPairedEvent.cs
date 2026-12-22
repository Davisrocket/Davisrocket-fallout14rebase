// #Cythisiax Added - ported from ColonialMarines14 (CMU) Content.CMU/Shared/ZLevels/Core/CMUZPairedEvent.cs @ 6b9050983c; see ATTRIBUTION.md
namespace Content.Shared._ft14.ZLevels.Core;

[ByRefEvent]
public readonly record struct CMUZPairedEvent(EntityUid Twin);

[ByRefEvent]
public readonly record struct CMUZUnpairedEvent(EntityUid FormerTwin);
