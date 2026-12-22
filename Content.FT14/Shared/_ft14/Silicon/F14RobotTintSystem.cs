// #Cythisiax Added - Keeps the colour picked for a robot character (issue 102).
using Content.Shared.Body;

namespace Content.Shared._ft14.Silicon;

public sealed partial class F14RobotTintSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<F14RobotTintComponent, ApplyOrganProfileDataEvent>(OnApplyProfile);
    }

    private void OnApplyProfile(Entity<F14RobotTintComponent> ent, ref ApplyOrganProfileDataEvent args)
    {
        if (args.Base is not { } profile)
            return;

        ent.Comp.SkinColor = profile.SkinColor;
        Dirty(ent);

        var changed = new F14RobotTintChangedEvent();
        RaiseLocalEvent(ent, ref changed);
    }
}
