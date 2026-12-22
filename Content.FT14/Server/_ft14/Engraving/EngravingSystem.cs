// #Misfits Add: Lets players permanently engrave items with sharp objects.
using Content.Server.Administration;
using Content.Shared._ft14.Engraving;
using Content.Shared.Administration;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Popups;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Prototypes;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Server._ft14.Engraving;

public sealed partial class EngravingSystem : EntitySystem
{
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private QuickDialogSystem _quickDialog = default!;

    public override void Initialize()
    {
        base.Initialize();

        // #Misfits Add: engraving is only exposed through the right-click utility menu.
        // #Cythisiax Edited - Wizden has no SharpComponent, a "sharp object" is a melee weapon that deals Slash or Piercing
        SubscribeLocalEvent<MeleeWeaponComponent, GetVerbsEvent<UtilityVerb>>(OnGetEngraveVerb);
        SubscribeLocalEvent<EngravedComponent, ExaminedEvent>(OnExamined);
    }

    private void OnGetEngraveVerb(Entity<MeleeWeaponComponent> ent, ref GetVerbsEvent<UtilityVerb> args)
    {
        var uid = ent.Owner;
        if (!IsSharp(ent.Comp))
            return;

        if (args.Hands == null || args.Using != uid || !args.CanAccess || !args.CanInteract)
            return;

        var target = args.Target;
        var user = args.User; // #Cythisiax Fixed - CS1628, args is a ref parameter and cannot be captured by the lambda

        if (!HasComp<EngravableComponent>(target) || HasComp<EngravedComponent>(target))
            return;

        var verb = new UtilityVerb
        {
            Act = () => OpenEngravingDialog(user, target, uid), // #Cythisiax Fixed - CS1628, use the local copy of args.User
            DoContactInteraction = false,
            Impact = LogImpact.Low,
            Text = Loc.GetString("engraving-verb-text"),
            Message = Loc.GetString("engraving-verb-message"),
        };

        args.Verbs.Add(verb);
    }

    private void OpenEngravingDialog(EntityUid user, EntityUid target, EntityUid sharp)
    {
        if (!TryComp<ActorComponent>(user, out var actor))
            return;

        _quickDialog.OpenDialog<string, LongString>(
            actor.PlayerSession,
            Loc.GetString("engraving-dialog-title"),
            Loc.GetString("engraving-dialog-name"),
            Loc.GetString("engraving-dialog-description"),
            (name, description) =>
            {
                if (!Exists(target) || !Exists(user) || !Exists(sharp) || !TryComp<MeleeWeaponComponent>(sharp, out var sharpMelee) || !IsSharp(sharpMelee))
                    return;

                if (HasComp<EngravedComponent>(target))
                {
                    _popup.PopupEntity(Loc.GetString("engraving-popup-already"), user, user);
                    return;
                }

                if (!TryApplyEngraving(user, target, name, description.String))
                {
                    _popup.PopupEntity(Loc.GetString("engraving-popup-invalid-name"), user, user);
                    return;
                }

                _popup.PopupEntity(Loc.GetString("engraving-popup-success"), user, user);
            });
    }

    public bool TryApplyEngraving(EntityUid user, EntityUid target, string name, string description,
        EngravableComponent? engravable = null)
    {
        if (!Resolve(target, ref engravable, false) || HasComp<EngravedComponent>(target))
            return false;

        var cleanName = Clean(name, engravable.MaxNameLength);
        if (string.IsNullOrWhiteSpace(cleanName))
            return false;

        var cleanDescription = Clean(description, engravable.MaxDescriptionLength);
        var ownerName = Clean(MetaData(user).EntityName, 100);
        var metadata = MetaData(target);

        _meta.SetEntityName(target, cleanName, metadata);
        if (!string.IsNullOrWhiteSpace(cleanDescription))
            _meta.SetEntityDescription(target, cleanDescription, metadata);

        var engraved = EnsureComp<EngravedComponent>(target);
        engraved.OwnerName = ownerName;

        _adminLogger.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(user):user} engraved {ToPrettyString(target):target}");

        return true;
    }

    private void OnExamined(Entity<EngravedComponent> ent, ref ExaminedEvent args)
    {
        if (string.IsNullOrWhiteSpace(ent.Comp.OwnerName))
            return;

        args.PushMarkup(Loc.GetString("engraving-examine-owner",
            ("owner", FormattedMessage.EscapeText(ent.Comp.OwnerName))));
    }

    private static readonly ProtoId<DamageTypePrototype> SlashDamage = "Slash";
    private static readonly ProtoId<DamageTypePrototype> PiercingDamage = "Piercing";

    private static bool IsSharp(MeleeWeaponComponent melee)
    {
        return melee.Damage.DamageDict.GetValueOrDefault(SlashDamage) > FixedPoint2.Zero
               || melee.Damage.DamageDict.GetValueOrDefault(PiercingDamage) > FixedPoint2.Zero;
    }

    private static string Clean(string value, int maxLength)
    {
        var clean = FormattedMessage.RemoveMarkupPermissive(value).Trim();
        return clean[..Math.Min(clean.Length, maxLength)];
    }
}
