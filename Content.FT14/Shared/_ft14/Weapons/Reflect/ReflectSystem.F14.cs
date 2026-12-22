// #Cythisiax Added - moved out of Wizden's ReflectSystem.cs unchanged
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Hands;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Random;
using Content.Shared.Examine;
using Content.Shared.Localizations;

namespace Content.Shared.Weapons.Reflect;

public sealed partial class ReflectSystem
{
    /// <summary>
    /// #Cythisiax Added - fork's reflectProbByType lookup. The first matching reflect type that has an override wins
    /// (in enum order); otherwise the flat <see cref="ReflectComponent.ReflectProb"/> is used.
    /// </summary>
    private static float GetReflectProb(ReflectComponent reflect, ReflectType matched)
    {
        foreach (var type in Enum.GetValues<ReflectType>())
        {
            if (type != ReflectType.None
                && (matched & type) != 0
                && reflect.ReflectProbByType.TryGetValue(type, out var prob))
            {
                return prob;
            }
        }

        return reflect.ReflectProb;
    }
}
