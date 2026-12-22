using Content.Shared.Speech.Components; // #Cythisiax Added - Wizden namespace
using Content.Server.Preferences.Managers;
using Content.Shared._ft14.Special;
using Content.Shared._ft14.Special.Components;
using Content.Shared._ft14.SpecialStats;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Preferences;
using Content.Shared.Radio.Components;
using Content.Shared.Radio.EntitySystems;
using Robust.Shared.Containers;
using Robust.Shared.Player;

namespace Content.Server._ft14.Special;

/// <summary>
/// Keeps Z.A.X silicon SPECIAL behavior consistent across NPC, ghost-role, and admin-spawned player chassis.
/// </summary>
public sealed partial class ZaxSpecialSystem : EntitySystem
{
    [Dependency] private IServerPreferencesManager _preferences = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private EncryptionKeySystem _encryption = default!;
    [Dependency] private SharedSpecialSystem _special = default!;

    private static readonly string[] ZaxKeyPrototypes =
    {
        "EncryptionKeyWastelandGlobal",
        "EncryptionKeyZAX",
    };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ZaxNeutralSpecialComponent, ComponentStartup>(OnNeutralStartup);
        SubscribeLocalEvent<ZaxNeutralSpecialComponent, MindAddedMessage>(OnNeutralMindAdded);
        SubscribeLocalEvent<ZaxNeutralSpecialComponent, PlayerAttachedEvent>(OnNeutralPlayerAttached);

        SubscribeLocalEvent<ZaxPlayerSpecialComponent, ComponentStartup>(OnPlayerStartup);
        SubscribeLocalEvent<ZaxPlayerSpecialComponent, PlayerAttachedEvent>(OnPlayerAttached);
    }

    private void OnNeutralStartup(Entity<ZaxNeutralSpecialComponent> ent, ref ComponentStartup args)
    {
        ApplyNeutral(ent.Owner);
        EnsureZaxKeys(ent.Owner);
    }

    private void OnNeutralMindAdded(Entity<ZaxNeutralSpecialComponent> ent, ref MindAddedMessage args)
    {
        ApplyNeutral(ent.Owner);
        EnsureZaxKeys(ent.Owner);
    }

    private void OnNeutralPlayerAttached(Entity<ZaxNeutralSpecialComponent> ent, ref PlayerAttachedEvent args)
    {
        ApplyNeutral(ent.Owner);
        EnsureZaxKeys(ent.Owner);
    }

    private void OnPlayerStartup(Entity<ZaxPlayerSpecialComponent> ent, ref ComponentStartup args)
    {
        ApplyNeutral(ent.Owner);
        EnsureZaxKeys(ent.Owner);
    }

    private void OnPlayerAttached(Entity<ZaxPlayerSpecialComponent> ent, ref PlayerAttachedEvent args)
    {
        if (HasComp<ZaxNeutralSpecialComponent>(ent.Owner))
        {
            ApplyNeutral(ent.Owner);
            EnsureZaxKeys(ent.Owner);
            return;
        }

        ApplySelectedProfile(ent.Owner, args.Player);
        EnsureZaxKeys(ent.Owner);
    }

    private void ApplyNeutral(EntityUid uid)
    {
        RemComp<ReplacementAccentComponent>(uid);

        var special = EnsureComp<SpecialComponent>(uid);
        _special.TrySetBaseValues(uid, SpecialProfile.Default(), special);
        RaiseStatsReady(uid);
    }

    private void ApplySelectedProfile(EntityUid uid, ICommonSession player)
    {
        var special = EnsureComp<SpecialComponent>(uid);

        if (_preferences.GetPreferencesOrNull(player.UserId)?.SelectedCharacter is HumanoidCharacterProfile profile)
            _special.TryApplyProfileBaseValues(uid, profile, special);
        else
            _special.TrySetBaseValues(uid, SpecialProfile.Default(), special);

        RaiseStatsReady(uid);
    }

    private void RaiseStatsReady(EntityUid uid)
    {
        var ev = new SpecialStatsReadyEvent(uid);
        RaiseLocalEvent(uid, ref ev, true);
    }

    private void EnsureZaxKeys(EntityUid uid)
    {
        if (!TryComp<EncryptionKeyHolderComponent>(uid, out var keyHolder))
            return;

        keyHolder.KeyContainer = _container.EnsureContainer<Container>(uid, EncryptionKeyHolderComponent.KeyContainerName);

        foreach (var prototype in ZaxKeyPrototypes)
        {
            if (HasKey(keyHolder, prototype))
                continue;

            EntityManager.SpawnInContainerOrDrop(prototype, uid, keyHolder.KeyContainer.ID, out _);
        }

        _encryption.UpdateChannels(uid, keyHolder);
    }

    private bool HasKey(EncryptionKeyHolderComponent keyHolder, string prototype)
    {
        foreach (var contained in keyHolder.KeyContainer.ContainedEntities)
        {
            if (MetaData(contained).EntityPrototype?.ID == prototype)
                return true;
        }

        return false;
    }
}
