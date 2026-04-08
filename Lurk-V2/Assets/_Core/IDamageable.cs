/// <summary>
/// Implement this on any object that can receive damage (enemies, destructibles, etc.).
/// </summary>
public interface IDamageable
{
    /// <summary>
    /// Deal the given amount of damage to this object.
    /// </summary>
    void TakeDamage(float amount);
}
