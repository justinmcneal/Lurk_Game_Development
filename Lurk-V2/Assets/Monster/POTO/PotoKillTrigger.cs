using UnityEngine;

public class PotoKillTrigger : MonoBehaviour
{
    [Header("Attack Settings")]
    [SerializeField] private float damagePerHit = 20f;
    [SerializeField] private float hitCooldown = 1f;
    [SerializeField] private PotoAnimatorDriver animatorDriver;

    [Header("Audio")]
    [SerializeField] private AudioSource attackAudioSource;
    [SerializeField] private AudioClip attackSfx;
    [SerializeField] [Range(0f, 1f)] private float attackSfxVolume = 1f;

    private float lastHitTime = -999f;

    private void Reset()
    {
        attackAudioSource = GetComponent<AudioSource>();
        animatorDriver = GetComponentInParent<PotoAnimatorDriver>();
    }

    private void Awake()
    {
        if (attackAudioSource == null)
            attackAudioSource = GetComponent<AudioSource>();

        if (animatorDriver == null)
            animatorDriver = GetComponentInParent<PotoAnimatorDriver>();

        if (attackAudioSource == null)
        {
            attackAudioSource = gameObject.AddComponent<AudioSource>();
            attackAudioSource.playOnAwake = false;
            attackAudioSource.spatialBlend = 1f;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (Time.time - lastHitTime < hitCooldown)
            return;

        PlayerHealth hp = other.GetComponentInParent<PlayerHealth>();
        if (hp == null)
            return;

        animatorDriver?.TriggerAttack();
        hp.TakeDamage(damagePerHit, "Poto");
        PlayAttackSfx();
        lastHitTime = Time.time;
        Debug.Log($"[POTO] Hit player for {damagePerHit} damage.");
    }

    private void PlayAttackSfx()
    {
        if (attackAudioSource == null || attackSfx == null)
            return;

        attackAudioSource.PlayOneShot(attackSfx, attackSfxVolume);
    }

    public void ConfigureRuntime(float damage, float cooldown)
    {
        damagePerHit = Mathf.Max(0f, damage);
        hitCooldown = Mathf.Max(0f, cooldown);
    }

    public void ConfigureAnimatorDriver(PotoAnimatorDriver driver)
    {
        animatorDriver = driver;
    }
}
