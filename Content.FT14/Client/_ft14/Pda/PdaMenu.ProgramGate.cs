// The fork's two gates on a Pip-Boy's program list: nothing without an ID or holotag in the slot, and only the settings
// program (where the password goes) while that ID has the Pip-Boy locked.
using System.Linq;
using Content.Shared._ft14.PipBoy;
using Content.Shared.CartridgeLoader;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.PDA;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client.PDA
{
    public sealed partial class PdaMenu
    {
        private static readonly EntProtoId PipBoySettingsProgram = "PipBoySettingsCartridge";

        /// <summary>False if the list is already filled in and there is nothing left to show.</summary>
        private bool GatePipBoyPrograms(ref List<(EntityUid, CartridgeComponent)> programs)
        {
            if (!_pipBoy)
                return true;

            var entMan = IoCManager.Resolve<IEntityManager>();
            if (entMan.System<ItemSlotsSystem>().GetItemOrNull(_pipBoyUid, PdaComponent.PdaIdSlotId) is not { } card)
            {
                ProgramList.RemoveAllChildren();
                ProgramList.AddChild(new Label()
                {
                    Text = Loc.GetString("comp-pda-ui-insert-id-card"),
                    HorizontalAlignment = HAlignment.Center,
                    VerticalAlignment = VAlignment.Center,
                    VerticalExpand = true
                });

                return false;
            }

            if (entMan.TryGetComponent<PipBoyNetworkComponent>(card, out var network) && network.IsLocked)
            {
                programs = programs.Where(p =>
                        entMan.TryGetComponent<MetaDataComponent>(p.Item1, out var meta)
                        && meta.EntityPrototype?.ID == PipBoySettingsProgram.Id)
                    .ToList();
            }

            return true;
        }
    }
}
