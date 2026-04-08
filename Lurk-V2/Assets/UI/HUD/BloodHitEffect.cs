using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class BloodHitEffect : MonoBehaviour
{
    [Header("References")]
    [Tooltip("CanvasGroup that covers the screen (1 = fully red).")]
    [SerializeField] private CanvasGroup overlayGroup;

    [Header("Timing")]
    [Tooltip("Time it takes for the blood to fade in/out.")]
    [SerializeField] private float fadeDuration = 0.25f;
    [Tooltip("Delay to keep the overlay at full opacity before fading out.")]
    [SerializeField] private float holdDuration = 0.15f;

    [Header("Intensity")]
    [Tooltip("Peak alpha when a hit occurs.")]
    [Range(0f, 1f)]
    [SerializeField] private float maxAlpha = 0.65f;

    private Coroutine pulseCoroutine;

    private void Awake()
    {
        if (overlayGroup != null)
        {
            overlayGroup.alpha = 0f;
            overlayGroup.gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        PlayerHealth player = FindFirstObjectByType<PlayerHealth>();
        if (player != null)
            player.OnDamageTaken += HandleDamage;
    }

    private void OnDisable()
    {
        PlayerHealth player = FindFirstObjectByType<PlayerHealth>();
        if (player != null)
            player.OnDamageTaken -= HandleDamage;
    }

    public void TriggerBloodHit()
    {
        if (overlayGroup == null)
            return;

        if (pulseCoroutine != null)
            StopCoroutine(pulseCoroutine);

        pulseCoroutine = StartCoroutine(PlayPulse());
    }

    private void HandleDamage(float _, string __)
    {
        TriggerBloodHit();
    }

    private IEnumerator PlayPulse()
    {
        overlayGroup.gameObject.SetActive(true);

        // Fade in
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            overlayGroup.alpha = Mathf.Lerp(0f, maxAlpha, elapsed / fadeDuration);
            elapsed += Time.deltaTime;
            yield return null;
        }

        overlayGroup.alpha = maxAlpha;
        yield return new WaitForSeconds(holdDuration);

        // Fade out
        elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            overlayGroup.alpha = Mathf.Lerp(maxAlpha, 0f, elapsed / fadeDuration);
            elapsed += Time.deltaTime;
            yield return null;
        }

        overlayGroup.alpha = 0f;
        overlayGroup.gameObject.SetActive(false);
        pulseCoroutine = null;
    }
}
