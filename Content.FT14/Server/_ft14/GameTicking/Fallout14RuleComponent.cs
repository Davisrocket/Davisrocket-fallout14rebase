// #Cythisiax Added - port of the fork's N14RuleComponent (Content.Server/GameTicking/Rules/Components), renamed for the Fallout14 preset.
namespace Content.Server._ft14.GameTicking;

/// <summary>
/// Marks the Fallout14 round rule: every player who spawns gets the Survive objective.
/// </summary>
[RegisterComponent, Access(typeof(Fallout14RuleSystem))]
public sealed partial class Fallout14RuleComponent : Component
{
    /// <summary>
    /// Objective given to every player on spawn. The fork named a SurviveObjective it never defined,
    /// so its players got nothing; this one is defined in _ft14/GameRules/fallout14.yml.
    /// </summary>
    [DataField]
    public EntProtoId Objective = "F14SurviveObjective";
}
