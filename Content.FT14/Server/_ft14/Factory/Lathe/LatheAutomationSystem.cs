// #Cythisiax Added - ported from fork Content.Server/_Misfits/Factory/Lathe/LatheAutomationSystem.cs
// SPDX-License-Identifier: AGPL-3.0-or-later
// Adapted from Goob Station / Trauma Station

using Content.Server.Lathe;
using Content.Shared._ft14.Factory.Lathe;
using Content.Shared.DeviceLinking;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.DeviceLinking.Payloads;
using Content.Shared.DeviceLinking.Systems;
using Content.Shared.Lathe;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Factory.Lathe;

public sealed partial class LatheAutomationSystem : EntitySystem
{
    [Dependency] private LatheSystem _lathe = default!;
    [Dependency] private DeviceLinkSystem _device = default!; // #Cythisiax Edited - Wizden DeviceLinkSystem is shared

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LatheAutomationComponent, LatheStartPrintingEvent>(OnStartPrinting);
        // #Cythisiax Edited - Wizden signals carry typed payloads, one handler per payload type instead of a string dictionary
        SubscribeLocalEvent<LatheAutomationComponent, SignalReceivedEvent>(OnPrintSignal);
        SubscribeLocalEvent<LatheAutomationComponent, SignalReceivedEvent<LogicStatePayload>>(OnLogicSignal);
        SubscribeLocalEvent<LatheAutomationComponent, SignalReceivedEvent<LatheRecipePayload>>(OnRecipeSignal);
        SubscribeLocalEvent<LatheAutomationComponent, SignalReceivedEvent<LatheQuantityPayload>>(OnQuantitySignal);
    }

    private void OnStartPrinting(Entity<LatheAutomationComponent> ent, ref LatheStartPrintingEvent args)
    {
        SetRecipe(ent, args.Recipe);
    }

    private void OnPrintSignal(Entity<LatheAutomationComponent> ent, ref SignalReceivedEvent args)
    {
        if (args.Port == ent.Comp.PrintPort)
            TryPrintLast(ent);
    }

    private void OnLogicSignal(Entity<LatheAutomationComponent> ent, ref SignalReceivedEvent<LogicStatePayload> args)
    {
        // low signals and typed signals on the print port print, plain pulses on it are handled by OnPrintSignal
        if (args.Port == ent.Comp.PrintPort || args.Data.State == SignalState.Low)
            TryPrintLast(ent);
    }

    private void OnRecipeSignal(Entity<LatheAutomationComponent> ent, ref SignalReceivedEvent<LatheRecipePayload> args)
    {
        if (args.Port != ent.Comp.SetRecipePort)
            return;

        // invalid ids will reset it to null
        // lathe system checks if the recipe is allowed on this lathe in CanProduce, don't need to check it here
        LatheRecipePrototype? recipe = null;
        if (args.Data.Recipe is {} id)
            ProtoMan.TryIndex(id, out recipe);

        SetRecipe(ent, recipe);
    }

    private void OnQuantitySignal(Entity<LatheAutomationComponent> ent, ref SignalReceivedEvent<LatheQuantityPayload> args)
    {
        if (args.Port != ent.Comp.QuantityPort)
            return;

        if (args.Data.Quantity >= 1)
            ent.Comp.Quantity = args.Data.Quantity;
    }

    private void SetRecipe(Entity<LatheAutomationComponent> ent, LatheRecipePrototype? recipe)
    {
        if (ent.Comp.LastRecipe == recipe)
            return;

        ent.Comp.LastRecipe = recipe;
        var payload = new LatheRecipePayload { Recipe = recipe?.ID };
        _device.InvokePort(ent.Owner, ent.Comp.CurrentRecipePort, ref payload);
    }

    private void TryPrintLast(Entity<LatheAutomationComponent> ent)
    {
        if (ent.Comp.LastRecipe is not {} recipe)
            return;

        // #Cythisiax Edited - Wizden TryAddToQueue takes a quantity instead of looping
        if (!_lathe.TryAddToQueue(ent.Owner, recipe, Math.Max(1, ent.Comp.Quantity)))
            return;

        _lathe.TryStartProducing(ent.Owner);
    }
}
