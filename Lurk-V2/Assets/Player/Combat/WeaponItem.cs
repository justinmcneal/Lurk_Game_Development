using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Add this component (alongside a <see cref="PickableItem"/>) to any world object
/// that should also function as a weapon when held in the player's hand.
/// 
/// If the object has no WeaponItem, the player can still pick it up and throw it,
/// but left-click will fall back to the default fist attack.
/// </summary>
[RequireComponent(typeof(PickableItem))]
public class WeaponItem : MonoBehaviour, IAttackable
{
    [SerializeField] private WeaponData data;
    [Header("Gameplay Differentiation")]
    [SerializeField] private float staggerDurationSeconds = 0.35f;
    [Tooltip("-1 = infinite. Set a positive value for breakable weapons.")]
    [SerializeField] private int durabilityHits = -1;
    [SerializeField] private bool autoAssignRemoteDurability = true;
    [SerializeField] private int remoteAutoDurabilityHits = 8;

    [Header("Audio")]
    [SerializeField] private AudioSource attackAudioSource;
    [SerializeField] private AudioMixerGroup sfxMixerGroup;
    [SerializeField] private AudioClip hitSfx;
    [SerializeField] [Range(0f, 1f)] private float hitSfxVolume = 0.8f;
    [SerializeField] private AudioClip worldImpactSfx;
    [SerializeField] [Range(0f, 1f)] private float worldImpactVolume = 0.9f;
    [SerializeField] private float minWorldImpactSpeed = 1f;
    [SerializeField] private float maxWorldImpactSpeed = 8f;
    [SerializeField] private float worldImpactCooldown = 0.12f;

    private int remainingDurability = -1;
    private float nextWorldImpactTime;

    public bool HasWeaponData => data != null;
    public WeaponData CurrentWeaponData => data;

    private void Awake()
    {
        remainingDurability = durabilityHits;

        if (remainingDurability < 0 && autoAssignRemoteDurability)
        {
            PickableItem pickable = GetComponent<PickableItem>();
            string display = pickable != null ? pickable.DisplayName : gameObject.name;
            if (!string.IsNullOrWhiteSpace(display) && display.ToLowerInvariant().Contains("remote"))
                remainingDurability = Mathf.Max(1, remoteAutoDurabilityHits);
        }

        if (attackAudioSource == null)
        {
            attackAudioSource = gameObject.AddComponent<AudioSource>();
        }

        attackAudioSource.playOnAwake = false;
        attackAudioSource.loop = false;
        attackAudioSource.spatialBlend = 1f;
        attackAudioSource.dopplerLevel = 0f;

        if (sfxMixerGroup != null)
            attackAudioSource.outputAudioMixerGroup = sfxMixerGroup;
    }

    // ── IAttackable ────────────────────────────────────────────────
    public float Damage        => data != null ? data.damage        : 0f;
    public float AttackRange   => data != null ? data.attackRange   : 1f;
    public float AttackCooldown=> data != null ? data.attackCooldown: 1f;
    public string AnimationTrigger => data != null ? data.animationTrigger : string.Empty;

    // ──────────────────────────────────────────────────────────────
    public void OnAttack(Transform origin)
    {
        if (remainingDurability == 0)
        {
            Debug.Log($"[WeaponItem] {gameObject.name} is depleted and can no longer attack.");
            return;
        }

        if (data == null)
        {
            Debug.LogWarning($"[WeaponItem] {gameObject.name} has no WeaponData assigned!");
            return;
        }

        // Raycast from origin (camera / hand)
        bool connectedHit = false;
        if (origin != null)
        {
            Ray ray = new Ray(origin.position, origin.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, data.attackRange))
            {
                connectedHit = true;

                IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                if (target != null)
                {
                    target.TakeDamage(data.damage);
                    PlayHitSfx();
                    Debug.Log($"[WeaponItem] {gameObject.name} hit {hit.collider.name} for {data.damage} dmg.");
                }
                else
                {
                    Debug.Log($"[WeaponItem] {gameObject.name} hit {hit.collider.name} (no IDamageable).");
                }

                if (staggerDurationSeconds > 0f)
                {
                    IStaggerable staggerable = hit.collider.GetComponentInParent<IStaggerable>();
                    staggerable?.ApplyStagger(staggerDurationSeconds);
                }
            }
        }

        // Emit noise
        NoiseBus.Emit(transform.position, data.noiseRadius, data.noiseIntensity, $"WeaponAttack_{gameObject.name}");

        if (connectedHit && remainingDurability > 0)
        {
            remainingDurability--;
            if (remainingDurability == 0)
            {
                Debug.Log($"[WeaponItem] {gameObject.name} has broken (durability depleted).");
            }
        }
    }

    private void PlayHitSfx()
    {
        if (attackAudioSource == null || hitSfx == null)
            return;

        attackAudioSource.PlayOneShot(hitSfx, hitSfxVolume);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (attackAudioSource == null || worldImpactSfx == null)
            return;

        if (transform.parent != null)
            return;

        if (Time.unscaledTime < nextWorldImpactTime)
            return;

        float impactSpeed = collision.relativeVelocity.magnitude;
        if (impactSpeed < minWorldImpactSpeed)
            return;

        float normalizedVolume = Mathf.Clamp01(impactSpeed / Mathf.Max(minWorldImpactSpeed, maxWorldImpactSpeed));
        attackAudioSource.pitch = Random.Range(0.95f, 1.05f);
        attackAudioSource.PlayOneShot(worldImpactSfx, worldImpactVolume * normalizedVolume);
        nextWorldImpactTime = Time.unscaledTime + Mathf.Max(0f, worldImpactCooldown);
    }

    /// <summary>
    /// Assign weapon data at runtime (used by map bootstrap/auto-setup).
    /// </summary>
    public void ConfigureRuntimeWeaponData(WeaponData runtimeData)
    {
        data = runtimeData;
    }
}
