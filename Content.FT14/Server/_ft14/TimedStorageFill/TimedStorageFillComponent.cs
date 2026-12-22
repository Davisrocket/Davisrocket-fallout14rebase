// #Cythisiax Added - ported from fork Content.Server/Spawners/Components/TimedStorageFill.cs
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.Storage;

namespace Content.Server.Spawners.Components
{
    [RegisterComponent]
    public sealed partial class TimedStorageFillComponent : Component
    {
        /// <summary>
        /// Kept under the fork's YAML name (<c>contents</c>) so existing prototypes still load.
        /// Converted into an <see cref="EntityTableSelector"/> on first use, see <see cref="Table"/>.
        /// </summary>
        [ViewVariables(VVAccess.ReadWrite)]
        [DataField("contents")]
        public List<EntitySpawnEntry> Contents = new();

        [ViewVariables(VVAccess.ReadWrite)]
        [DataField("minimumSeconds")]
        public int MinimumSeconds = 300;

        [ViewVariables(VVAccess.ReadWrite)]
        [DataField("maximumSeconds")]
        public int MaximumSeconds = 1200;

        public float NextRefillTime = 0;

        /// <summary>
        /// Cached selector built from <see cref="Contents"/>. Null until the first refill.
        /// </summary>
        [ViewVariables]
        public EntityTableSelector? Table;
    }
}
