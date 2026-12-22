// #Cythisiax Added - ported from fork Content.Shared/_Misfits/Roles/JobPrototype.cs (OverwatchCategory field)
// Wizden's JobPrototype has no OverwatchCategory, so the job -> category link lives here instead.
// The ID is the job prototype ID. Stored as a plain string on purpose: job files may not be loaded yet.

using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Overwatch;

[Prototype]
public sealed partial class F14OverwatchJobCategoryPrototype : IPrototype
{
    /// <summary>The job prototype ID this entry applies to.</summary>
    [IdDataField]
    public string ID { get; private set; } = string.Empty;

    /// <summary>The Overwatch category personnel with this job are listed under.</summary>
    [DataField(required: true)]
    public ProtoId<OverwatchCategoryPrototype> Category { get; private set; }
}
