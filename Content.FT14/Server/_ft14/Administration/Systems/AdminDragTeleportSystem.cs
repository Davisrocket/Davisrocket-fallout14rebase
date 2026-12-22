// #Cythisiax Added - ported from fork Content.Server/_Misfits/Administration/Systems/AdminDragTeleportSystem.cs
// Server-side handler for admin self-teleport via drag-and-drop.
// Receives the AdminSelfDragTeleportEvent from the client, validates admin permissions,
// and teleports the dragged entity to the requested coordinates.
// Restricted to aghost mode only: the sender must be a ghost with CanGhostInteract.
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Shared._ft14.Administration;
using Content.Shared.Database;
using Content.Shared.Ghost.Components;

namespace Content.Server._ft14.Administration.Systems;

/// <summary>
/// Handles the <see cref="AdminSelfDragTeleportEvent"/> sent by an admin client
/// who drags an entity (while in aghost mode) to empty space.
/// <para>
/// Security: admin privileges AND aghost state are verified server-side before any action
/// is taken, regardless of client-side checks.
/// </para>
/// </summary>
public sealed partial class AdminDragTeleportSystem : EntitySystem
{
    [Dependency] private IAdminManager _adminManager = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<AdminSelfDragTeleportEvent>(OnAdminDragTeleport);
    }

    private void OnAdminDragTeleport(AdminSelfDragTeleportEvent ev, EntitySessionEventArgs args)
    {
        // Server-side admin check, never trust the client alone.
        if (!_adminManager.IsAdmin(args.SenderSession))
            return;

        // Restrict to aghost mode: the sender's attached entity must be a ghost with CanGhostInteract.
        // This mirrors the client-side gate and prevents regular-admin exploitation.
        var senderEntity = args.SenderSession.AttachedEntity;
        if (senderEntity == null || !TryComp(senderEntity.Value, out GhostComponent? ghostComp) || !ghostComp.CanGhostInteract)
            return;

        // Resolve the dragged entity from the network ID.
        var entity = GetEntity(ev.DraggedEntity);
        if (!Exists(entity))
            return;

        // Convert the networked coordinates back to local EntityCoordinates.
        var targetCoords = GetCoordinates(ev.TargetCoordinates);

        // Validate that the target map still exists.
        if (!targetCoords.IsValid(EntityManager))
            return;

        // Perform the teleport.
        _transform.SetCoordinates(entity, targetCoords);
        _transform.AttachToGridOrMap(entity);

        // Log the admin action for accountability.
        _adminLogger.Add(
            LogType.Teleport,
            LogImpact.Low,
            $"{ToPrettyString(senderEntity.Value):actor} drag-teleported {ToPrettyString(entity):subject} to {targetCoords}");
    }
}
