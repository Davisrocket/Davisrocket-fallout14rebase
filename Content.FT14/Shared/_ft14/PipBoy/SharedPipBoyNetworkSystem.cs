// #Misfits Add - Shared PipBoy Network System base.
// #Cythisiax Edited - NanoChatCardComponent is not ported. The server system (Content.Server._ft14.PipBoy.PipBoyNetworkSystem) attaches
// PipBoyNetworkComponent to every ID card on startup instead, and it can also be placed directly on map entities.
using Content.Shared.Examine;

namespace Content.Shared._ft14.PipBoy;

public abstract class SharedPipBoyNetworkSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PipBoyNetworkComponent, ExaminedEvent>(OnExamined);
    }

    private void OnExamined(Entity<PipBoyNetworkComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (ent.Comp.IsLocked)
            args.PushMarkup(Loc.GetString("pipboy-hub-examine-locked"));
    }
}
