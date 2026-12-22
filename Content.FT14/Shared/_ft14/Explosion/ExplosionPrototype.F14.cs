namespace Content.Shared.Explosion;

public sealed partial class ExplosionPrototype
{
    /// <summary>
    /// When explosions merge, the strongest counts in full and the n-th one after it adds its intensity times this to the power of n.
    /// 1 is Wizden's plain sum.
    /// </summary>
    [DataField]
    public float CombineFalloff = 0.55f; // #Cythisiax Added - live's diminishing returns for stacked explosives
}
