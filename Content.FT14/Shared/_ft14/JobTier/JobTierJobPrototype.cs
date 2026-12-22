// #Cythisiax Added - the job's tier row for the job lists. Live job yaml already names a tier with `tier:`,
// so the field lives on the job as a partial of Wizden's JobPrototype (no Wizden edit needed).
using Content.Shared._ft14.JobTier;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared.Roles;

public sealed partial class JobPrototype
{
    // #Cythisiax Added - the jobTier row this job sits in, null when it sits in its department's plain list
    [DataField]
    public ProtoId<JobTierPrototype>? Tier;

    // #Cythisiax Added - the rank ladder this job shares with the others that name the same line, one rank dropdown for them
    [DataField]
    public string? RankLine;

    // #Cythisiax Added - list order inside a department, DisplayWeight wins over Weight when it is set
    [DataField]
    public int? DisplayWeight;

    [DataField]
    public int Weight;

    public int RealDisplayWeight => DisplayWeight ?? Weight;
}
