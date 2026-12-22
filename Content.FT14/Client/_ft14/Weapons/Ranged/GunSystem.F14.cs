// #Cythisiax Added - the barrel tip and shader flash parts of CreateEffect, moved out of Wizden's GunSystem.cs
using System.Numerics;
using Content.Client._ft14.Weapons.Ranged;
using Content.Shared.Item;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared._ft14.Weapons.Ranged;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    private void GetMuzzleFlashPlacement(
        EntityUid gunUid,
        TransformComponent gunXform,
        MuzzleFlashEvent message,
        EntityUid? tracked,
        out Vector2 flashPos,
        out Angle flashAngle,
        out float flashScale,
        out EntityUid? trackTarget,
        out Vector2 userWorldPos)
    {
        // #Cythisiax Edited - flash now comes out the end of the barrel instead of your belly
        var gunWorldPos = _xform.GetWorldPosition(gunXform);

        if (_muzzleTip.TryGetTip(gunUid, message.Angle, _eyeManager.CurrentEye.Rotation, out var holder, out var tipOffset, out flashAngle, out flashScale))
        {
            trackTarget = holder;
            userWorldPos = _xform.GetWorldPosition(holder);
            flashPos = userWorldPos + tipOffset;
        }
        else
        {
            // no barrel data for this gun so guess from the item size
            var reach = 0.35f;

            if (TryComp(gunUid, out ItemComponent? sizeItem))
            {
                reach += sizeItem.Size.Id switch
                {
                    "Tiny" => 0f,
                    "Small" => 0.03f,
                    "Normal" => 0.08f,
                    "Large" => 0.12f,
                    _ => 0.15f,
                };
            }

            flashAngle = message.Angle;
            flashScale = 1f;
            flashPos = gunWorldPos + message.Angle.ToVec() * reach;
            trackTarget = tracked;
            userWorldPos = tracked != null && Exists(tracked.Value)
                ? _xform.GetWorldPosition(tracked.Value)
                : gunWorldPos;
        }
    }

    private bool TrySpawnShaderFlash(EntityUid gunUid, MuzzleFlashEvent message, MapCoordinates flashCoords, Angle flashAngle, float flashScale)
    {
        // #Cythisiax Added - new shader flash draws itself so no sprite entity is needed
        if (_protoManager.TryIndex<EntityPrototype>(message.Prototype, out var flashProto) &&
            flashProto.TryComp<MuzzleFlashLookComponent>(out var flashLook, Factory))
        {
            _muzzleOverlay.Spawn(flashCoords, flashAngle, flashLook, flashScale);
            SetMuzzleLight(gunUid, 0.4f);
            return true;
        }

        return false;
    }
}
