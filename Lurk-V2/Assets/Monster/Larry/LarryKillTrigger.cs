using UnityEngine;

public class LarryKillTrigger : MonoBehaviour
{
    [Header("Attack Settings")]
    [Tooltip("Damage dealt per hit. Default: 20 (5 hits to kill with 100 max health)")]
    [SerializeField] private float damagePerHit = 20f;
    
    [Tooltip("Cooldown between hits to prevent spam damage")]
    [SerializeField] private float hitCooldown = 1f;

    [Header("Audio")]
    [SerializeField] private AudioSource attackAudioSource;
    [SerializeField] private AudioClip attackSfx;
    [SerializeField] [Range(0f, 1f)] private float attackSfxVolume = 1f;
    
    private float lastHitTime = -999f;

    private void Awake()
    {
        if (attackAudioSource == null)
            attackAudioSource = GetComponent<AudioSource>();

        if (attackAudioSource == null)
        {
            attackAudioSource = gameObject.AddComponent<AudioSource>();
            attackAudioSource.playOnAwake = false;
            attackAudioSource.spatialBlend = 1f;
        }
    }
    
    private void OnTriggerEnter(Collider other)
    {
        // Check cooldown
        if (Time.time - lastHitTime < hitCooldown)
            return;
        
        var hp = other.GetComponentInParent<PlayerHealth>();
        if (hp != null)
        {
            hp.TakeDamage(damagePerHit, "Larry");
            PlayAttackSfx();
            lastHitTime = Time.time;
            Debug.Log($"[LARRY] Hit player for {damagePerHit} damage!");
        }
    }

    private void PlayAttackSfx()
    {
        if (attackAudioSource == null || attackSfx == null)
            return;

        attackAudioSource.PlayOneShot(attackSfx, attackSfxVolume);
    }
}
