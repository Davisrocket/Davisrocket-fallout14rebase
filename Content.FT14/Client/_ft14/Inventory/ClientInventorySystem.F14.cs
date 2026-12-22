// #Cythisiax Added - dependent inventory slots, moved out of Wizden's ClientInventorySystem.cs unchanged
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;

namespace Content.Client.Inventory
{
    public sealed partial class ClientInventorySystem
    {
        // #Cythisiax Added - taken out of the event handler
        private void HideDependentSlots(InventorySlotsComponent component, DidUnequipEvent args)
        {
            // #Cythisiax Added - dynamically hide any HideOnDepsMissing slots that depended on this slot
            if (!TryGetSlots(args.EquipTarget, out var definitions))
                return;

            foreach (var definition in definitions)
            {
                if (!definition.HideOnDepsMissing || definition.DependsOn != args.Slot)
                    continue;

                if (!component.SlotData.TryGetValue(definition.Name, out var slotData))
                    continue;

                component.SlotData.Remove(definition.Name);
                OnSlotRemoved?.Invoke(slotData);
            }
        }

        // #Cythisiax Added - taken out of the event handler
        private void ShowDependentSlots(InventorySlotsComponent component, DidEquipEvent args)
        {
            // #Cythisiax Added - dynamically show any HideOnDepsMissing slots whose dependencies are now met
            if (!TryGetSlots(args.EquipTarget, out var definitions))
                return;

            foreach (var definition in definitions)
            {
                if (!definition.HideOnDepsMissing || definition.DependsOn != args.Slot)
                    continue;

                if (!AreSlotDepsMet(args.EquipTarget, definition))
                    continue;

                if (component.SlotData.ContainsKey(definition.Name))
                    continue;

                if (!TryGetSlotContainer(args.EquipTarget, definition.Name, out var container, out _))
                    continue;

                var data = new SlotData(definition, container);
                component.SlotData[definition.Name] = data;
                OnSlotAdded?.Invoke(data);
            }
        }

        // #Cythisiax Added - true if the slot's WearerComponents, DependsOn and DependsOnComponents conditions are currently satisfied
        private bool AreSlotDepsMet(EntityUid uid, SlotDefinition definition)
        {
            if (definition.WearerComponents != null)
            {
                foreach (var (_, entry) in definition.WearerComponents)
                {
                    if (!HasComp(uid, entry.Component.GetType()))
                        return false;
                }
            }

            if (definition.DependsOn == null)
                return true;

            if (!TryGetSlotEntity(uid, definition.DependsOn, out var depEntity))
                return false;

            if (definition.DependsOnComponents == null)
                return true;

            foreach (var (_, entry) in definition.DependsOnComponents)
            {
                if (!HasComp(depEntity.Value, entry.Component.GetType()))
                    return false;
            }

            return true;
        }

        // #Cythisiax Added - taken out of the event handler
        private void RefreshDependentSlots(EntityUid uid, InventorySlotsComponent component)
        {
            // #Cythisiax Added - hide slots whose dependencies are missing, and show the ones that are now met
            if (TryGetSlots(uid, out var definitions))
            {
                foreach (var definition in definitions)
                {
                    if (!definition.HideOnDepsMissing)
                        continue;

                    if (!AreSlotDepsMet(uid, definition))
                    {
                        component.SlotData.Remove(definition.Name);
                        continue;
                    }

                    if (component.SlotData.ContainsKey(definition.Name)
                        || !TryGetSlotContainer(uid, definition.Name, out var container, out _))
                        continue;

                    component.SlotData[definition.Name] = new SlotData(definition, container);
                }
            }
        }
    }
}
