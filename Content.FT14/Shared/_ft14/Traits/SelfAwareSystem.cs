// #Cythisiax Added - ported from the fork's HealthExaminableSystem self-aware branch. Wizden's examine health verb has no
// examiner-aware hook, so the Self-Aware trait adds its own examine verb on the entity itself instead of replacing the
// normal one. Not carried over: the self-aware lines the fork's bloodstream added to the same text (Wizden's
// HealthBeingExaminedEvent does not say who is looking).
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Verbs;
using Robust.Shared.Utility;

namespace Content.Shared._ft14.Traits;

public sealed partial class SelfAwareSystem : EntitySystem
{
    private static readonly FixedPoint2 FallbackCritThreshold = 100;

    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private MobThresholdSystem _threshold = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SelfAwareComponent, GetVerbsEvent<ExamineVerb>>(OnGetExamineVerbs);
    }

    private void OnGetExamineVerbs(EntityUid uid, SelfAwareComponent component, GetVerbsEvent<ExamineVerb> args)
    {
        // Only the character itself feels its own wounds.
        if (args.User != uid || !TryComp<DamageableComponent>(uid, out var damageable))
            return;

        var verb = new ExamineVerb()
        {
            Act = () =>
            {
                var markup = CreateMarkup(uid, component, damageable);
                _examine.SendExamineTooltip(args.User, uid, markup, false, false);
            },
            Text = Loc.GetString("self-aware-examine-verb"),
            Category = VerbCategory.Examine,
            Icon = new SpriteSpecifier.Texture(new ("/Textures/Interface/VerbIcons/rejuvenate.svg.192dpi.png"))
        };

        args.Verbs.Add(verb);
    }

    private FormattedMessage CreateMarkup(EntityUid uid, SelfAwareComponent component, DamageableComponent damageable)
    {
        var msg = new FormattedMessage();
        var first = true;
        var damage = _damageable.GetAllDamage((uid, damageable));

        foreach (var type in component.AnalyzableTypes)
        {
            if (!damage.DamageDict.TryGetValue(type, out var typeDamage))
                continue;

            var amount = (int) MathF.Round(typeDamage.Float());
            if (amount <= 0)
                continue;

            if (!first)
                msg.PushNewline();
            first = false;

            msg.AddMarkupOrThrow(Loc.GetString("health-examinable-selfaware-type-text",
                ("damageType", Loc.GetString($"health-examinable-selfaware-type-{type.Id}")),
                ("amount", amount)));
        }

        var crit = _threshold.GetThresholdForState(uid, MobState.Critical);
        if (crit == FixedPoint2.Zero)
            crit = FallbackCritThreshold;

        var groupDamage = damage.GetDamagePerGroup(ProtoMan);
        foreach (var group in component.DetectableGroups)
        {
            if (!groupDamage.TryGetValue(group, out var total) || total == FixedPoint2.Zero)
                continue;

            var closest = FixedPoint2.Zero;
            var chosen = string.Empty;
            foreach (var fraction in component.Thresholds)
            {
                var threshold = crit * fraction;
                var key = $"health-examinable-selfaware-group-{group.Id}-{(int) MathF.Round(fraction * 100f)}";
                var text = Loc.GetString(key);

                // No text for this level means the key is missing.
                if (text == key)
                    continue;

                if (total > threshold && threshold > closest)
                {
                    chosen = text;
                    closest = threshold;
                }
            }

            if (closest == FixedPoint2.Zero)
                continue;

            if (!first)
                msg.PushNewline();
            first = false;

            msg.AddMarkupOrThrow(chosen);
        }

        if (msg.IsEmpty)
            msg.AddMarkupOrThrow(Loc.GetString("health-examinable-selfaware-none"));

        return msg;
    }
}
