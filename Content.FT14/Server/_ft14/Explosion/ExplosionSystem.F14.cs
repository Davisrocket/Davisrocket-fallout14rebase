using Content.Shared.Damage;
using Content.Shared.Stunnable;

namespace Content.Server.Explosion.EntitySystems;

// #Cythisiax Added - explosives stacked on one spot give diminishing returns, like live
public sealed partial class ExplosionSystem
{
    [Dependency] private SharedStunSystem _stun = default!;

    /// <summary>
    /// Weakest blast that knocks anyone over, so landmines and tiny grenades don't.
    /// </summary>
    private const float KnockdownMinForce = 15f;

    /// <summary>
    /// Knocks over a mob caught in a strong blast, for 0.75 to 5 seconds depending on how hard it was hit.
    /// The second pass that only throws shrapnel has no damage, so it is skipped.
    /// </summary>
    private void KnockdownFromBlast(EntityUid uid, DamageSpecifier? originalDamage, float throwForce)
    {
        if (originalDamage == null || throwForce < KnockdownMinForce || TerminatingOrDeleted(uid))
            return;

        var seconds = Math.Min((throwForce - 10f) * 0.15f, 5f);
        _stun.TryKnockdown(uid, TimeSpan.FromSeconds(seconds));
    }

    /// <summary>
    /// Adds another explosion to a queued one. The strongest counts in full, and every weaker one after it
    /// counts for less, by the explosion type's combine falloff.
    /// </summary>
    private static float CombineIntensity(QueuedExplosion queued, float added)
    {
        var intensities = queued.CombinedIntensities;

        // the queued explosion itself is the first one in the pile
        if (intensities.Count == 0)
            intensities.Add(queued.TotalIntensity);

        intensities.Add(added);
        intensities.Sort((a, b) => b.CompareTo(a));

        var total = 0f;
        var multiplier = 1f;
        foreach (var intensity in intensities)
        {
            total += intensity * multiplier;
            multiplier *= queued.Proto.CombineFalloff;
        }

        return total;
    }
}

public sealed partial class QueuedExplosion
{
    /// <summary>
    /// Intensity of every explosion merged into this one, empty until a second one joins.
    /// </summary>
    public readonly List<float> CombinedIntensities = new();
}
