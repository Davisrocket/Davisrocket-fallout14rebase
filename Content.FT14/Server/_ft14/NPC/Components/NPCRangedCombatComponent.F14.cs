// #Cythisiax Added - live fork ranged values and the lost target blackboard key
namespace Content.Server.NPC.Components
{
    public sealed partial class NPCRangedCombatComponent
    {
        /// <summary>
        /// Degrees of aim spread added for every tile between us and the target. Set from the mob's blackboard.
        /// </summary>
        [ViewVariables(VVAccess.ReadWrite)]
        public float AimSpreadPerTile = 0.4f;

        /// <summary>
        /// How long we've gone without seeing the target.
        /// </summary>
        [ViewVariables]
        public float OutOfSightTime;

        /// <summary>
        /// How many seconds without seeing the target before we give up on it.
        /// </summary>
        [ViewVariables(VVAccess.ReadWrite)]
        public float LoseTargetDelay = 4f;
    }
}

namespace Content.Server.NPC
{
    public sealed partial class NPCBlackboard
    {
        /// <summary>
        /// The target a shooter gave up on after not seeing it for a few seconds.
        /// </summary>
        public const string LostTarget = "LostTarget";
    }
}
