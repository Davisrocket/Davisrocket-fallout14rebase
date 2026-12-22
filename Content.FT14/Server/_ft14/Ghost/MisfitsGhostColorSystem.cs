// #Cythisiax Added - ghost color presets from ghost_colors.yml on top of Wizden's GhostComponent.Color.
// The fork patched Wizden's GhostSystem and the aghost command; here a player attaching to a ghost picks up
// their preset, and admin ghosts without a preset default to red.

using System.Linq;
using Content.Shared._ft14.Ghost;
using Content.Shared.Ghost.Components;
using Content.Shared.Ghost.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Ghost;

public sealed partial class MisfitsGhostColorSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedGhostSystem _ghost = default!;

    private const string AdminObserver = "AdminObserver";
    private static readonly Color AdminGhostColor = Color.FromHex("#ff3333cc");

    public override void Initialize()
    {
        base.Initialize();
        // broadcast: Wizden's NewPlayerSystem already holds the directed GhostComponent subscription
        SubscribeLocalEvent<PlayerAttachedEvent>(OnPlayerAttached);
    }

    private void OnPlayerAttached(PlayerAttachedEvent args)
    {
        if (!TryComp<GhostComponent>(args.Entity, out var ghost))
            return;

        var ent = new Entity<GhostComponent>(args.Entity, ghost);
        // only touch the color for a preset user or an admin ghost, so ghosts keep whatever color they spawned with
        Color? color = MetaData(ent).EntityPrototype?.ID == AdminObserver ? AdminGhostColor : null;

        var name = args.Player.Name;
        foreach (var preset in _proto.EnumeratePrototypes<MisfitsGhostColorPrototype>())
        {
            if (preset.Users.Any(u => string.Equals(u, name, StringComparison.OrdinalIgnoreCase)))
            {
                color = preset.Color;
                break;
            }
        }

        if (color is { } newColor)
            _ghost.SetColor(ent, newColor);
    }
}
