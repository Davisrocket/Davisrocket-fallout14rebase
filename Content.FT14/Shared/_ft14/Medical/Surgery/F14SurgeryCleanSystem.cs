// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared._ft14.Special;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Forensics;
using Content.Shared.Forensics.Components;
using Content.Shared.Forensics.Systems;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Utility;

namespace Content.Shared._ft14.Medical.Surgery;

/// <summary>Raised on an item being cleaned for surgery.</summary>
[ByRefEvent]
public record struct F14SurgeryCleanedEvent(FixedPoint2 DirtAmount, int DnaAmount);

/// <summary>
/// Dirt and patient DNA on surgical tools and gloves, and cleaning it off.
/// </summary>
public sealed partial class F14SurgeryCleanSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedSpecialSystem _special = default!;

    public override void Initialize()
    {
        base.Initialize();

        // Before forensics: soap would otherwise wipe prints off a used tool and never get to the germs.
        SubscribeLocalEvent<F14SurgeryCleansDirtComponent, AfterInteractEvent>(OnAfterInteract,
            before: [typeof(ForensicsSystem), typeof(IngestionSystem)]);
        SubscribeLocalEvent<F14SurgeryCleansDirtComponent, F14SurgeryCleanDirtDoAfterEvent>(OnCleanDoAfter);
        SubscribeLocalEvent<F14SurgeryCleansDirtComponent, GetVerbsEvent<UtilityVerb>>(OnUtilityVerb);

        SubscribeLocalEvent<F14SurgeryDirtinessComponent, ExaminedEvent>(OnDirtyExamined);
        SubscribeLocalEvent<F14SurgeryDirtinessComponent, F14SurgeryCleanedEvent>(OnCleanDirt);
        SubscribeLocalEvent<F14SurgeryCrossContaminationComponent, F14SurgeryCleanedEvent>(OnCleanDna);
    }

    private void OnUtilityVerb(Entity<F14SurgeryCleansDirtComponent> ent, ref GetVerbsEvent<UtilityVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        var user = args.User;
        var target = args.Target;

        args.Verbs.Add(new UtilityVerb
        {
            Act = () => TryStartCleaning(ent, user, target),
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/bubbles.svg.192dpi.png")),
            Text = Loc.GetString("sanitization-verb-text"),
            Message = Loc.GetString("sanitization-verb-message"),
            // Chains into forensics cleaning, so it must not leave prints behind.
            DoContactInteraction = false,
        });
    }

    private void OnDirtyExamined(Entity<F14SurgeryDirtinessComponent> ent, ref ExaminedEvent args)
    {
        // 0-100 dirtiness is cleanliness stage 0-5
        var stage = Math.Clamp((int) Math.Ceiling(ent.Comp.Dirtiness.Double() / 20.0), 0, 5);
        args.PushMarkup(Loc.GetString($"surgery-cleanliness-{stage}"));
    }

    private void OnAfterInteract(Entity<F14SurgeryCleansDirtComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        // Soap with nothing surgical to do stays quiet and leaves the click to forensics.
        if (!RequiresCleaning(target) && HasComp<CleansForensicsComponent>(ent))
            return;

        args.Handled = TryStartCleaning(ent, args.User, target);
    }

    public bool TryStartCleaning(Entity<F14SurgeryCleansDirtComponent> ent, EntityUid user, EntityUid target)
    {
        var targetIdentity = Identity.Entity(target, EntityManager);
        if (!RequiresCleaning(target))
        {
            _popup.PopupEntity(Loc.GetString("sanitization-cannot-clean", ("target", targetIdentity)), user, user);
            return false;
        }

        _popup.PopupEntity(Loc.GetString("sanitization-cleaning", ("target", targetIdentity)), user, user);

        var delay = _special.GetIntelligenceMedicalActionDelay(user, TimeSpan.FromSeconds(ent.Comp.CleanDelay));
        var doAfter = new DoAfterArgs(EntityManager, user, delay, new F14SurgeryCleanDirtDoAfterEvent(), ent, target: target)
        {
            BreakOnMove = true,
            NeedHand = true,
        };

        _doAfter.TryStartDoAfter(doAfter);
        return true;
    }

    private void OnCleanDoAfter(Entity<F14SurgeryCleansDirtComponent> ent, ref F14SurgeryCleanDirtDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Args.Target is not { } target)
            return;

        DoClean(ent, target);
        args.Repeat = RequiresCleaning(target);

        // Sterilising also scrubs prints, fibres and DNA. Forensics reads the target from the doafter.
        var forensics = new CleanForensicsDoAfterEvent { DoAfter = args.DoAfter };
        RaiseLocalEvent(target, forensics);
    }

    public void DoClean(Entity<F14SurgeryCleansDirtComponent> cleaner, EntityUid target)
    {
        var ev = new F14SurgeryCleanedEvent(cleaner.Comp.DirtAmount, cleaner.Comp.DnaAmount);
        RaiseLocalEvent(target, ref ev);
    }

    private void OnCleanDirt(Entity<F14SurgeryDirtinessComponent> ent, ref F14SurgeryCleanedEvent args)
    {
        ent.Comp.Dirtiness = FixedPoint2.Max(FixedPoint2.Zero, ent.Comp.Dirtiness - args.DirtAmount);
        Dirty(ent);
    }

    private void OnCleanDna(Entity<F14SurgeryCrossContaminationComponent> ent, ref F14SurgeryCleanedEvent args)
    {
        var i = 0;
        var count = args.DnaAmount;
        ent.Comp.DNAs.RemoveWhere(_ => i++ < count);
        Dirty(ent);
    }

    public bool RequiresCleaning(EntityUid target)
    {
        return TryComp<F14SurgeryDirtinessComponent>(target, out var dirt) && dirt.Dirtiness > 0
               || TryComp<F14SurgeryCrossContaminationComponent>(target, out var germs) && germs.DNAs.Count > 0;
    }

    /// <summary>Soils a tool or glove. Only a tenth of the step's value sticks.</summary>
    public void AddDirt(EntityUid uid, FixedPoint2 amount)
    {
        var comp = EnsureComp<F14SurgeryDirtinessComponent>(uid);
        comp.Dirtiness += amount * 0.1f;
        Dirty(uid, comp);
    }

    /// <summary>Leaves a patient's DNA on a tool or glove.</summary>
    public void AddDna(EntityUid uid, string? dna)
    {
        if (dna == null)
            return;

        var comp = EnsureComp<F14SurgeryCrossContaminationComponent>(uid);
        comp.DNAs.Add(dna);
        Dirty(uid, comp);
    }
}
