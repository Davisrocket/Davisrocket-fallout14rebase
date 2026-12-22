// #Cythisiax Added - workbenches that offer the recipes of the blueprints lying in their storage.
namespace Content.Server._ft14.Lathe;

/// <summary>
/// A lathe with storage that offers the recipes of every blueprint in that storage.
/// Taking a blueprint out takes its recipes away again.
/// </summary>
[RegisterComponent]
public sealed partial class BlueprintStorageLatheComponent : Component;
