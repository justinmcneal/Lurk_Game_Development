using UnityEngine;

/// <summary>
/// Any weapon — fists, held object, etc. — should implement this so AttackController
/// can invoke it without knowing the concrete type.
/// </summary>
public interface IAttackable
{
    /// <summary>Damage dealt per hit.</summary>
    float Damage { get; }

    /// <summary>Maximum reach of this weapon in world units.</summary>
    float AttackRange { get; }

    /// <summary>Minimum seconds between attacks.</summary>
    float AttackCooldown { get; }

    /// <summary>
    /// Execute the attack. The <paramref name="origin"/> is typically the camera or 
    /// a hand-bone transform used for raycasting/hitbox detection.
    /// </summary>
    void OnAttack(Transform origin);
}
