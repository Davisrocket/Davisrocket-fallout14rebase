// #Cythisiax Added - ported from the fork's LatheSystem blueprint scan, on Wizden's BlueprintComponent.
using Content.Server.Lathe;
using Content.Server.Materials;
using Content.Shared.Lathe;
using Content.Shared.Materials;
using Content.Shared.Research.Components;
using Content.Shared.Storage;
using Robust.Shared.Containers;

namespace Content.Server._ft14.Lathe;

public sealed partial class BlueprintStorageLatheSystem : EntitySystem
{
    [Dependency] private LatheSystem _lathe = default!;
    [Dependency] private MaterialStorageSystem _materialStorage = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BlueprintStorageLatheComponent, LatheGetRecipesEvent>(OnGetRecipes);
        SubscribeLocalEvent<BlueprintStorageLatheComponent, GetMaterialWhitelistEvent>(OnGetWhitelist);
        SubscribeLocalEvent<BlueprintStorageLatheComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<BlueprintStorageLatheComponent, EntRemovedFromContainerMessage>(OnRemoved);
    }

    private void OnGetRecipes(Entity<BlueprintStorageLatheComponent> ent, ref LatheGetRecipesEvent args)
    {
        if (!TryComp<StorageComponent>(ent, out var storage))
            return;

        foreach (var item in storage.Container.ContainedEntities)
        {
            if (!TryComp<BlueprintComponent>(item, out var blueprint))
                continue;

            foreach (var recipe in blueprint.ProvidedRecipes)
            {
                if (ProtoMan.HasIndex(recipe))
                    args.Recipes.Add(recipe);
            }
        }
    }

    /// <summary>
    /// Materials already in the bench stay allowed after their blueprint is taken out, so they can still be ejected.
    /// </summary>
    private void OnGetWhitelist(Entity<BlueprintStorageLatheComponent> ent, ref GetMaterialWhitelistEvent args)
    {
        if (args.Storage != ent.Owner || !TryComp<MaterialStorageComponent>(ent, out var materials))
            return;

        foreach (var material in materials.Storage.Keys)
        {
            if (!args.Whitelist.Contains(material))
                args.Whitelist.Add(material);
        }
    }

    private void OnInserted(Entity<BlueprintStorageLatheComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        Refresh(ent, args.Container, args.Entity);
    }

    private void OnRemoved(Entity<BlueprintStorageLatheComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        Refresh(ent, args.Container, args.Entity);
    }

    private void Refresh(EntityUid bench, BaseContainer container, EntityUid item)
    {
        if (container.ID != StorageComponent.ContainerId || !HasComp<BlueprintComponent>(item) || TerminatingOrDeleted(bench))
            return;

        _materialStorage.UpdateMaterialWhitelist(bench);
        _lathe.UpdateUserInterfaceState(bench);
    }
}
