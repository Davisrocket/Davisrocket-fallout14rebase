// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared.Buckle.Components;
using Content.Shared.Examine;

namespace Content.Server._ft14.Medical.Surgery;

/// <summary>Puts patients under while they are strapped to an operating table.</summary>
public sealed partial class F14AnesthesiaOnBuckleSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<F14AnesthesiaOnBuckleComponent, StrappedEvent>(OnStrapped);
        SubscribeLocalEvent<F14AnesthesiaOnBuckleComponent, UnstrappedEvent>(OnUnstrapped);
        SubscribeLocalEvent<F14AnesthesiaOnBuckleComponent, ExaminedEvent>(OnExamined);
    }

    private void OnStrapped(Entity<F14AnesthesiaOnBuckleComponent> ent, ref StrappedEvent args)
    {
        ent.Comp.HadAnesthesia = HasComp<F14AnesthesiaComponent>(args.Buckle.Owner);
        EnsureComp<F14AnesthesiaComponent>(args.Buckle.Owner);
    }

    private void OnUnstrapped(Entity<F14AnesthesiaOnBuckleComponent> ent, ref UnstrappedEvent args)
    {
        if (!ent.Comp.HadAnesthesia)
            RemComp<F14AnesthesiaComponent>(args.Buckle.Owner);

        // The next patient must not inherit this one's state.
        ent.Comp.HadAnesthesia = false;
    }

    private void OnExamined(Entity<F14AnesthesiaOnBuckleComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("anesthesia-on-buckle"));
    }
}
