// #Misfits Add — Ug-Qualtoth tribal worship and gradual transformation system.
//
// Mechanic overview:
//   • When a tribal player walks within ProximityRange of the idol they receive a private ambient
//     message ("You feel an ominous presence...") — once per ProximityCooldown.
//   • Right-clicking the idol within that same range reveals "Pray to Ug-Qualtoth".
//   • Praying starts a 20-second DoAfter ritual. Three private flavor messages are delivered at
//     ~5 s / ~10 s / ~15 s so only the praying player sees the idol's "voice".
//   • Moving or taking damage cancels the ritual.
//   • Each completed prayer + kills near the idol build devotion, advancing stages 0→4:
//       Stage 1 — left arm transformed; +10% speed, +5 slash
//       Stage 2 — arm + both legs; +20% speed, more damage, minor resistance
//       Stage 3 — both arms + legs + chest (full body); +30% speed, heavy resistance
//       Stage 4 — full body polymorph into UgQualtothAbomination

using Content.Server.Chat.Systems;
using Content.Server.Chat.Managers;
using Content.Shared._ft14.UgQualtoth;
using Content.Shared.Chat;
using Content.Shared.Body;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Audio.Systems;
using Content.Shared.Damage.Prototypes;
using Content.Shared.DoAfter;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.NPC.Prototypes; // #Cythisiax Fixed - missing using
using Content.Shared.Popups;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Verbs;
using System.Linq;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using Content.Server.Polymorph.Systems;
using Content.Shared.Polymorph;

namespace Content.Server._ft14.UgQualtoth;

/// <summary>
/// Drives the Ug-Qualtoth proximity detection, worship ritual, and body-horror transformation.
/// </summary>
public sealed partial class UgQualtothSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private SharedHideableHumanoidLayersSystem _hideLayers = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private MovementSpeedModifierSystem _speedMod = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    // Marking prototype IDs — one overlay per stage, each replaces the previous.
    private static readonly ProtoId<MarkingPrototype> MarkingStage1 = "UgQualtothStage1";
    private static readonly ProtoId<MarkingPrototype> MarkingStage2 = "UgQualtothStage2";
    private static readonly ProtoId<MarkingPrototype> MarkingStage3 = "UgQualtothStage3";

    // Damage modifier set IDs.
    private const string Stage2DamageModifier = "UgQualtothStage2";
    private const string Stage3DamageModifier = "UgQualtothStage3";
    private const string AbominationDamageModifier = "UgQualtothAbomination";

    private static readonly ProtoId<NpcFactionPrototype> TribalFaction = "Tribal";
    private static readonly ProtoId<PolymorphPrototype> AbominationPolymorph = "UgQualtothAbomination";
    private static readonly ProtoId<DamageTypePrototype> SlashDamage = "Slash";
    private static readonly ProtoId<DamageTypePrototype> BluntDamage = "Blunt";

    // DoAfter ritual duration in seconds.
    private const float PrayDoAfterTime = 20f;

    // How many timed flavor texts to send during a prayer and at what intervals.
    private static readonly TimeSpan[] FlavourTextTimings =
    {
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(15),
    };

    // Update throttle — proximity + flavour checks run once per second.
    private float _updateAccum;
    private const float UpdateInterval = 1f;

    // Reusable buffer for proximity lookups (avoids per-frame allocation).
    private readonly HashSet<Entity<TransformComponent>> _proximityBuffer = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<UgQualtothArtifactComponent, GetVerbsEvent<ActivationVerb>>(OnGetPrayVerb);
        SubscribeLocalEvent<UgQualtothArtifactComponent, UgQualtothPrayDoAfterEvent>(OnPrayDoAfter);

        SubscribeLocalEvent<UgQualtothWorshipperComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<UgQualtothWorshipperComponent, IsEquippingTargetAttemptEvent>(OnEquipAttempt);

        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateDeath);
    }

    // ──────────────────────────────────────────────────────────────────────────
    //  Update: proximity ambient messages + in-prayer flavor text
    // ──────────────────────────────────────────────────────────────────────────

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _updateAccum += frameTime;
        if (_updateAccum < UpdateInterval)
            return;
        _updateAccum = 0f;

        var curTime = _timing.CurTime;

        // ── Proximity: add component + ambient message ───────────────────────────
        // Any tribal who walks within ProximityRange of the idol is drawn into the
        // system (component added). Stage 0 has no mechanical effects — the component
        // just means they can accumulate devotion from blood sacrifices and receive
        // the eerie flavor messages. Actual transformation only starts once devotion
        // thresholds are crossed through prayer or sacrifice.
        var idolQuery = EntityQueryEnumerator<UgQualtothArtifactComponent, TransformComponent>();
        while (idolQuery.MoveNext(out _, out var idolComp, out var idolXform))
        {
            var idolCoords = _transform.GetMapCoordinates(idolXform);

            _proximityBuffer.Clear();
            _lookup.GetEntitiesInRange<TransformComponent>(idolCoords, idolComp.ProximityRange, _proximityBuffer);

            foreach (var nearby in _proximityBuffer)
            {
                if (!IsTribalHumanoid(nearby.Owner))
                    continue;

                var worshipperComp = EnsureComp<UgQualtothWorshipperComponent>(nearby.Owner);

                if (!worshipperComp.NextProximityMessageAt.HasValue ||
                    curTime >= worshipperComp.NextProximityMessageAt.Value)
                {
                    SendProximityMessage(nearby.Owner, worshipperComp, curTime);
                }
            }
        }

        // ── In-prayer flavor text ─────────────────────────────────────────────────
        var worshipperQuery = EntityQueryEnumerator<UgQualtothWorshipperComponent>();
        while (worshipperQuery.MoveNext(out var worshipperUid, out var worshipper))
        {
            if (!worshipper.PrayingStartedAt.HasValue ||
                worshipper.PrayFlavoursSent >= FlavourTextTimings.Length)
                continue;

            var elapsed = curTime - worshipper.PrayingStartedAt.Value;
            var nextIndex = worshipper.PrayFlavoursSent;

            if (elapsed >= FlavourTextTimings[nextIndex])
            {
                _popup.PopupEntity(
                    Loc.GetString($"ug-qualtoth-pray-flavour-{nextIndex + 1}"),
                    worshipperUid, worshipperUid, PopupType.MediumCaution);
                worshipper.PrayFlavoursSent++;
            }
        }
    }

    /// <summary>Returns true if the entity is a Tribal faction member with a humanoid body.</summary>
    private bool IsTribalHumanoid(EntityUid uid)
    {
        return _faction.IsMember(uid, TribalFaction)
               && HasComp<HumanoidProfileComponent>(uid);
    }

    private void SendProximityMessage(EntityUid uid, UgQualtothWorshipperComponent comp, TimeSpan curTime)
    {
        // Pick one of the three proximity strings based on how many times the player has been near.
        // Cycles through 1→2→3→1... so each visit feels slightly different.
        var variant = (int) (curTime.TotalMinutes % 3) + 1;
        _popup.PopupEntity(
            Loc.GetString($"ug-qualtoth-proximity-{variant}"),
            uid, uid, PopupType.SmallCaution);

        comp.NextProximityMessageAt = curTime + comp.ProximityCooldown;
    }

    // ──────────────────────────────────────────────────────────────────────────
    //  Verb: right-click "Pray to Ug-Qualtoth" on the idol
    // ──────────────────────────────────────────────────────────────────────────

    private void OnGetPrayVerb(Entity<UgQualtothArtifactComponent> idol, ref GetVerbsEvent<ActivationVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        var user = args.User;

        if (!IsTribalHumanoid(user))
            return;

        args.Verbs.Add(new ActivationVerb
        {
            Text = Loc.GetString("ug-qualtoth-verb-pray"),
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/_ft14/Interface/VerbIcons/star-regular.svg.192dpi.png")),
            Act = () => StartPraying(idol, user),
        });
    }

    private void StartPraying(Entity<UgQualtothArtifactComponent> idol, EntityUid user)
    {
        var worshipper = EnsureComp<UgQualtothWorshipperComponent>(user);

        // Cooldown check.
        if (worshipper.NextPrayAllowedAt.HasValue && _timing.CurTime < worshipper.NextPrayAllowedAt.Value)
        {
            var remaining = (worshipper.NextPrayAllowedAt.Value - _timing.CurTime).TotalMinutes;
            _popup.PopupEntity(
                Loc.GetString("ug-qualtoth-pray-cooldown", ("minutes", (int) Math.Ceiling(remaining))),
                idol, user, PopupType.SmallCaution);
            return;
        }

        if (worshipper.Stage >= 4)
        {
            _popup.PopupEntity(Loc.GetString("ug-qualtoth-pray-already-ascended"), idol, user, PopupType.Small);
            return;
        }

        // Record prayer start for flavor text delivery in Update().
        worshipper.PrayingStartedAt = _timing.CurTime;
        worshipper.PrayFlavoursSent = 0;

        _popup.PopupEntity(Loc.GetString("ug-qualtoth-pray-begin"), idol, user, PopupType.Medium);

        _doAfter.TryStartDoAfter(new DoAfterArgs(
            EntityManager,
            user,
            PrayDoAfterTime,
            new UgQualtothPrayDoAfterEvent(),
            idol,
            target: idol,
            used: idol
        )
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = false,
        });
    }

    /// <summary>
    /// Finds all other tribal players in proximity of the idol, ensures they have the
    /// worshipper component (draws them into the system), and sends each a private
    /// notification that a ritual has begun nearby.
    /// </summary>
    private void DrawInNearbyTribals(Entity<UgQualtothArtifactComponent> idol, EntityUid prayingPlayer)
    {
        var idolCoords = _transform.GetMapCoordinates(idol);

        _proximityBuffer.Clear();
        _lookup.GetEntitiesInRange<TransformComponent>(idolCoords, idol.Comp.ProximityRange, _proximityBuffer);

        foreach (var nearby in _proximityBuffer)
        {
            if (nearby.Owner == prayingPlayer)
                continue;

            if (!IsTribalHumanoid(nearby.Owner))
                continue;

            // Add component if not already present — this is the moment they're "drawn in".
            EnsureComp<UgQualtothWorshipperComponent>(nearby.Owner);

            _popup.PopupEntity(
                Loc.GetString("ug-qualtoth-ritual-begun-nearby"),
                nearby.Owner, nearby.Owner, PopupType.MediumCaution);
        }
    }

    private void OnPrayDoAfter(Entity<UgQualtothArtifactComponent> idol, ref UgQualtothPrayDoAfterEvent args)
    {
        var user = args.User;

        if (!TryComp<UgQualtothWorshipperComponent>(user, out var worshipper))
            return;

        // Always clear the in-prayer state regardless of outcome.
        worshipper.PrayingStartedAt = null;
        worshipper.PrayFlavoursSent = 0;

        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        worshipper.NextPrayAllowedAt = _timing.CurTime + worshipper.PrayCooldown;

        AddDevotion(user, worshipper, worshipper.PrayDevotionGain, idol);

        if (idol.Comp.PraySound != null)
            _audio.PlayPvs(idol.Comp.PraySound, idol);

        _popup.PopupEntity(
            Loc.GetString("ug-qualtoth-pray-success", ("devotion", (int) worshipper.Devotion)),
            user, user, PopupType.MediumCaution);

        _chat.TrySendInGameICMessage(user,
            Loc.GetString("ug-qualtoth-pray-emote"),
            InGameICChatType.Emote, ChatTransmitRange.Normal, ignoreActionBlocker: true);

        // Draw in anyone still within range when the ritual completes.
        // Anyone who left before the 20 seconds was up is excluded automatically
        // because GetEntitiesInRange only sees current positions.
        DrawInNearbyTribals(idol, user);
    }

    // ──────────────────────────────────────────────────────────────────────────
    //  Blood sacrifice
    // ──────────────────────────────────────────────────────────────────────────

    private void OnMobStateDeath(MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        var victim = args.Target;

        // Ignore entities that are already mid-deletion — their transform is unreliable.
        if (TerminatingOrDeleted(victim))
            return;

        var victimPos = _transform.GetWorldPosition(victim);

        var idolQuery = EntityQueryEnumerator<UgQualtothArtifactComponent, TransformComponent>();
        while (idolQuery.MoveNext(out var idolUid, out var idolComp, out var idolXform))
        {
            if (TerminatingOrDeleted(idolUid))
                continue;

            var idolPos = _transform.GetWorldPosition(idolXform);
            if ((victimPos - idolPos).Length() > idolComp.SacrificeRange)
                continue;

            var devotionGain = HasComp<HumanoidProfileComponent>(victim)
                ? idolComp.HumanoidSacrificeDevotionGain
                : idolComp.AnimalSacrificeDevotionGain;

            var worshipperQuery = EntityQueryEnumerator<UgQualtothWorshipperComponent, TransformComponent>();
            while (worshipperQuery.MoveNext(out var worshipperUid, out var worshipperComp, out var worshipperXform))
            {
                if (TerminatingOrDeleted(worshipperUid))
                    continue;

                if (worshipperXform.MapID != idolXform.MapID)
                    continue;

                // Don't award devotion for the worshipper's own death.
                if (worshipperUid == victim)
                    continue;

                AddDevotion(worshipperUid, worshipperComp, devotionGain,
                    new Entity<UgQualtothArtifactComponent>(idolUid, idolComp));

                _popup.PopupEntity(
                    Loc.GetString("ug-qualtoth-sacrifice-reward", ("devotion", (int) worshipperComp.Devotion)),
                    worshipperUid, worshipperUid, PopupType.Medium);
            }

            break;
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    //  Devotion + stage transitions
    // ──────────────────────────────────────────────────────────────────────────

    private void AddDevotion(EntityUid uid, UgQualtothWorshipperComponent comp, float amount,
        Entity<UgQualtothArtifactComponent> idol)
    {
        comp.Devotion += amount;
        CheckStageAdvance(uid, comp, idol);
    }

    private void CheckStageAdvance(EntityUid uid, UgQualtothWorshipperComponent comp,
        Entity<UgQualtothArtifactComponent> idol)
    {
        while (comp.Stage < 4)
        {
            var threshold = comp.Stage switch
            {
                0 => comp.Stage1Threshold,
                1 => comp.Stage2Threshold,
                2 => comp.Stage3Threshold,
                3 => comp.Stage4Threshold,
                _ => float.MaxValue,
            };

            if (comp.Devotion < threshold)
                break;

            comp.Stage++;
            ApplyStageEffects(uid, comp, idol);
        }
    }

    private void ApplyStageEffects(EntityUid uid, UgQualtothWorshipperComponent comp,
        Entity<UgQualtothArtifactComponent> idol)
    {
        // Apply stat/visual changes first — audio is non-critical and must not block the transformation.
        switch (comp.Stage)
        {
            case 1: ApplyStage1(uid); break;
            case 2: ApplyStage2(uid); break;
            case 3: ApplyStage3(uid); break;
            case 4: ApplyStage4(uid); break;
        }

        _speedMod.RefreshMovementSpeedModifiers(uid);

        _chat.TrySendInGameICMessage(uid,
            Loc.GetString($"ug-qualtoth-stage{comp.Stage}-emote"),
            InGameICChatType.Emote, ChatTransmitRange.Normal, ignoreActionBlocker: true);

        _popup.PopupEntity(Loc.GetString($"ug-qualtoth-stage{comp.Stage}-private"), uid, uid, PopupType.LargeCaution);

        if (idol.Comp.TransformSound != null)
            _audio.PlayPvs(idol.Comp.TransformSound, idol);
    }

    // #Cythisiax Edited - melee buffs go through one helper; keys are static ProtoIds (RA0033)
    private void BuffMelee(EntityUid uid, int slash, int blunt)
    {
        if (!TryComp<MeleeWeaponComponent>(uid, out var melee))
            return;

        if (slash != 0)
        {
            melee.Damage.DamageDict.TryGetValue(SlashDamage, out var current);
            melee.Damage.DamageDict[SlashDamage] = current + FixedPoint2.New(slash);
        }

        if (blunt != 0)
        {
            melee.Damage.DamageDict.TryGetValue(BluntDamage, out var current);
            melee.Damage.DamageDict[BluntDamage] = current + FixedPoint2.New(blunt);
        }

        Dirty(uid, melee);
    }

    private void SetModifierSet(EntityUid uid, ProtoId<DamageModifierSetPrototype> id)
    {
        if (_proto.HasIndex(id))
            _damageable.SetDamageModifierSetId(uid, id);
    }

    // ── Stage 1 ───────────────────────────────────────────────────────────────

    private void ApplyStage1(EntityUid uid)
    {
        AddMarking(uid, MarkingStage1);
        BuffMelee(uid, 5, 0);
    }

    private static readonly HumanoidVisualLayers[] Stage2HiddenLayers =
    {
        HumanoidVisualLayers.RLeg,
        HumanoidVisualLayers.LLeg,
        HumanoidVisualLayers.RFoot,
        HumanoidVisualLayers.LFoot,
    };

    // ── Stage 2 ───────────────────────────────────────────────────────────────

    private void ApplyStage2(EntityUid uid)
    {
        RemoveMarking(uid, MarkingStage1);
        AddMarking(uid, MarkingStage2);
        SetLayersHidden(uid, Stage2HiddenLayers, true);
        _inventory.TryUnequip(uid, uid, "gloves", out _, silent: false, force: true);
        _inventory.TryUnequip(uid, uid, "shoes", out _, silent: false, force: true);

        BuffMelee(uid, 8, 5);
        SetModifierSet(uid, Stage2DamageModifier);
    }

    // ── Stage 3 ───────────────────────────────────────────────────────────────

    private static readonly HumanoidVisualLayers[] Stage3HiddenLayers =
    {
        HumanoidVisualLayers.RArm,
        HumanoidVisualLayers.LArm,
        HumanoidVisualLayers.RHand,
        HumanoidVisualLayers.LHand,
        HumanoidVisualLayers.RLeg,
        HumanoidVisualLayers.LLeg,
        HumanoidVisualLayers.RFoot,
        HumanoidVisualLayers.LFoot,
    };

    private void ApplyStage3(EntityUid uid)
    {
        RemoveMarking(uid, MarkingStage2);
        AddMarking(uid, MarkingStage3);
        SetLayersHidden(uid, Stage3HiddenLayers, true);

        BuffMelee(uid, 12, 8);
        SetModifierSet(uid, Stage3DamageModifier);
    }

    // ── Stage 4 ──────────────────────────────────────────────────────────────

    private void ApplyStage4(EntityUid uid)
    {
        RemoveMarking(uid, MarkingStage3);
        SetLayersHidden(uid, Stage3HiddenLayers, false);

        // Polymorph the entity into the dedicated NPC abomination body.
        // #Cythisiax Removed - the fork's species swap fallback is gone: Wizden has no SetSpecies/SetSkinColor on a live body (nubody)
        var child = _polymorph.PolymorphEntity(uid, AbominationPolymorph);

        if (child != null)
        {
            BuffMelee(child.Value, 15, 10);
            SetModifierSet(child.Value, AbominationDamageModifier);
        }
        else
        {
            Log.Warning($"Ug-Qualtoth stage 4 polymorph failed for {ToPrettyString(uid)}, applying the buffs in place.");
            BuffMelee(uid, 15, 10);
            SetModifierSet(uid, AbominationDamageModifier);
        }

        _chatManager.DispatchServerAnnouncement(Loc.GetString("ug-qualtoth-stage4-announcement"));
    }

    // ──────────────────────────────────────────────────────────────────────────
    //  Visual helpers (nubody: markings live on organs, hidden layers on HideableHumanoidLayers)
    // ──────────────────────────────────────────────────────────────────────────

    // #Cythisiax Added - permanent hide uses PREVENTEQUIP as the "slot" so no clothing ever clears it
    private void SetLayersHidden(EntityUid uid, HumanoidVisualLayers[] layers, bool hidden)
    {
        foreach (var layer in layers)
        {
            _hideLayers.SetLayerOcclusion(uid, layer, hidden, SlotFlags.PREVENTEQUIP);
        }
    }

    private void AddMarking(EntityUid uid, ProtoId<MarkingPrototype> id)
    {
        if (!_proto.TryIndex(id, out var markingProto))
            return;

        var layer = markingProto.BodyPart;
        foreach (var organ in _body.EnumerateOrgans<VisualOrganMarkingsComponent>(uid))
        {
            // #Cythisiax Fixed - RA0002, the marking fields are read-only outside SharedVisualBodySystem: read them into locals, then call methods on the locals
            var markingData = organ.Comp2.MarkingData;
            var organMarkings = organ.Comp2.Markings;
            if (organ.Comp1.Category is not { } category || !markingData.Layers.Contains(layer))
                continue;

            var existing = organMarkings.TryGetValue(layer, out var list) ? list : new List<Marking>();
            if (existing.Any(m => m.MarkingId == id))
                return;

            var updated = new List<Marking>(existing) { new(id, markingProto.Sprites.Count) };
            _visualBody.ApplyMarkings(uid, new()
            {
                [category] = new() { [layer] = updated },
            });
            return;
        }
    }

    private void RemoveMarking(EntityUid uid, ProtoId<MarkingPrototype> id)
    {
        foreach (var organ in _body.EnumerateOrgans<VisualOrganMarkingsComponent>(uid))
        {
            if (organ.Comp1.Category is not { } category)
                continue;

            var organMarkings = organ.Comp2.Markings; // #Cythisiax Fixed - RA0002, read the restricted field into a local first
            foreach (var (layer, list) in organMarkings)
            {
                if (!list.Any(m => m.MarkingId == id))
                    continue;

                _visualBody.ApplyMarkings(uid, new()
                {
                    [category] = new() { [layer] = list.Where(m => m.MarkingId != id).ToList() },
                });
                return;
            }
        }
    }


    // ──────────────────────────────────────────────────────────────────────────
    //  Speed modifier
    // ──────────────────────────────────────────────────────────────────────────

    private void OnEquipAttempt(Entity<UgQualtothWorshipperComponent> ent,
        ref IsEquippingTargetAttemptEvent args)
    {
        if (ent.Comp.Stage < 2)
            return;

        if (args.Slot == "gloves" || args.Slot == "shoes")
            args.Cancel();
    }

    private void OnRefreshSpeed(Entity<UgQualtothWorshipperComponent> ent,
        ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.Stage <= 0)
            return;

        var multiplier = 1f + ent.Comp.SpeedBonusPerStage * ent.Comp.Stage;
        args.ModifySpeed(multiplier, multiplier);
    }
}
