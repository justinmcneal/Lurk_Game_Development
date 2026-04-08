using UnityEngine;

/// <summary>
/// ScriptableObject that stores the stats for a weapon (fists, item, etc.).
/// Create via: Assets → Create → Lurk → WeaponData
/// Create a "FistWeaponData" asset and assign it to AttackController for the default punch.
/// </summary>
[CreateAssetMenu(fileName = "WeaponData", menuName = "Lurk/WeaponData")]
public class WeaponData : ScriptableObject
{
    [Header("Stats")]
    [Tooltip("Damage applied per hit to an IDamageable target.")]
    public float damage = 10f;

    [Tooltip("Maximum reach of this weapon (metres). Used for the attack raycast.")]
    public float attackRange = 1.5f;

    [Tooltip("Minimum time (seconds) between consecutive attacks.")]
    public float attackCooldown = 0.8f;

    [Header("Effects")]
    [Tooltip("Name of the Animator trigger to fire on attack. Leave blank to skip.")]
    public string animationTrigger = "Attack";

    [Tooltip("Noise emitted when attacking (radius in metres).")]
    public float noiseRadius = 5f;

    [Tooltip("Noise intensity [0‑1].")]
    [Range(0f, 1f)]
    public float noiseIntensity = 0.3f;
}
