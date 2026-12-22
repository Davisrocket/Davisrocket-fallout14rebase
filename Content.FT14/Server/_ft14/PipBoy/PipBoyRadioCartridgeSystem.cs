// #F14 Add - opens the jukebox window when the Pip-Boy radio cartridge is selected.
// #Cythisiax Edited - promoted from F14Pending: Wizden raises CartridgeActivatedEvent by ref with the loader as an Entity,
// and the loader's own UI key is read from CartridgeLoaderComponent instead of assuming PdaUiKey.
using System.Linq;
using Content.Shared.Audio.Jukebox;
using Content.Shared.CartridgeLoader;

namespace Content.Server._ft14.PipBoy;

public sealed partial class PipBoyRadioCartridgeSystem : EntitySystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        // #Cythisiax Fixed - this used to wait for the "program screen is ready" signal, but that only gets sent for
        // programs with their own screen inside the Pip-Boy. The radio has none, so the jukebox never opened.
        // Now it opens the moment the radio is picked
        SubscribeLocalEvent<JukeboxComponent, CartridgeActivatedEvent>(OnActivated);
    }

    private void OnActivated(Entity<JukeboxComponent> ent, ref CartridgeActivatedEvent args)
    {
        if (!HasComp<CartridgeComponent>(ent.Owner))
            return;

        // #Cythisiax Fixed - open it for whoever has the Pip-Boy screen up, so it works from a bag or a table too
        var loader = args.Loader.Owner;
        var uiKey = args.Loader.Comp.UiKey;
        foreach (var actor in _ui.GetActors(loader, uiKey).ToArray())
            _ui.OpenUi(ent.Owner, JukeboxUiKey.Key, actor);
    }
}
