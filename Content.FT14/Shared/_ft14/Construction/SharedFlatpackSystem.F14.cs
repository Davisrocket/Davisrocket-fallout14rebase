using Content.Shared.Construction.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared.Construction.Components
{
    public sealed partial class FlatpackComponent
    {
        /// <summary>
        /// Loose items that come out of the pack along with the machine.
        /// </summary>
        [DataField]
        public List<EntProtoId> ExtraEntities = new();
    }
}

namespace Content.Shared.Construction
{
    public abstract partial class SharedFlatpackSystem
    {
        private void SpawnExtraEntities(Entity<FlatpackComponent> pack, EntityUid unpacked)
        {
            foreach (var extra in pack.Comp.ExtraEntities)
            {
                SpawnNextToOrDrop(extra, unpacked);
            }
        }
    }
}
