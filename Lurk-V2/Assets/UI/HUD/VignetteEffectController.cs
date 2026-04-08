using UnityEngine;

/// <summary>
/// Controls the VignetteEffect UI overlay visibility.
///
/// IMPORTANT: Place this component on a PARENT that is always active
/// (e.g. HUD Canvas). Assign the VignetteEffect GameObject to
/// <see cref="vignetteRoot"/>. This way the controller keeps running even
/// when VignetteEffect is disabled in the editor.
///
/// Visibility rules:
///   Scout  phase  → VignetteEffect disabled (hidden completely)
///   Escalate phase → enabled only when Larry is within <see cref="larryNearDistance"/>
///                    (fades in with distance-based intensity up to <see cref="escalateMaxAlpha"/>)
///   Chaos  phase  → always enabled, fades to <see cref="chaosMaxAlpha"/>
/// </summary>
[DisallowMultipleComponent]
public class VignetteEffectController : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The VignetteEffect GameObject to control. Can be disabled in editor; " +
             "this controller will activate it when needed.")]
    [SerializeField] private GameObject vignetteRoot;

    [Tooltip("CanvasGroup on the VignetteEffect — auto-fetched from vignetteRoot if not assigned.")]
    [SerializeField] private CanvasGroup canvasGroup;

    [Tooltip("EscalationManager — auto-found if not assigned.")]
    [SerializeField] private EscalationManager escalation;

    [Tooltip("Larry's transform — auto-found via LarryBrain if not assigned.")]
    [SerializeField] private Transform larry;
    [SerializeField] private Transform poto;

    [Tooltip("Player/camera transform used for distance checks. Defaults to Camera.main.")]
    [SerializeField] private Transform player;

    [Header("Escalate Phase — Larry Proximity")]
    [Tooltip("Distance at which the vignette starts appearing during Escalate phase.")]
    [SerializeField] private float larryNearDistance = 10f;

    [Header("Fade Settings")]
    [Tooltip("Alpha fade speed in units per second.")]
    [SerializeField] private float fadeSpeed = 2f;

    [Tooltip("Maximum alpha when Larry is at closest range during Escalate phase.")]
    [Range(0f, 1f)]
    [SerializeField] private float escalateMaxAlpha = 0.55f;

    [Tooltip("Alpha used in Chaos (chase active) phase — full intensity.")]
    [Range(0f, 1f)]
    [SerializeField] private float chaosMaxAlpha = 1f;

    // ── State ──────────────────────────────────────────────────────────────────

    private bool isChaosPhase;
    private bool isEscalatePhase;

    // ── Lifecycle ──────────────────────────────────────────────────────────────

    private void Awake()
    {
        // If vignetteRoot not assigned, try self
        if (vignetteRoot == null)
            vignetteRoot = gameObject;

        // Fetch CanvasGroup from the root if not assigned
        if (canvasGroup == null && vignetteRoot != null)
            canvasGroup = vignetteRoot.GetComponent<CanvasGroup>();

        if (escalation == null)
            escalation = FindFirstObjectByType<EscalationManager>();

        if (larry == null)
        {
            var brain = FindFirstObjectByType<LarryBrain>();
            if (brain != null)
                larry = brain.transform;
        }

        if (poto == null)
        {
            var brain = FindFirstObjectByType<PotoBrain>();
            if (brain != null)
                poto = brain.transform;
        }

        if (player == null)
            player = Camera.main != null ? Camera.main.transform : null;

        // Ensure vignette starts hidden without SetActive — use alpha
        SetVignetteActive(false, instant: true);
    }

    private void OnEnable()
    {
        if (escalation != null)
        {
            escalation.OnPhaseChanged += HandlePhaseChanged;
            if (escalation.CurrentPhase != null)
                HandlePhaseChanged(escalation.CurrentPhase);
        }
    }

    private void OnDisable()
    {
        if (escalation != null)
            escalation.OnPhaseChanged -= HandlePhaseChanged;
    }

    // ── Phase handling ─────────────────────────────────────────────────────────

    private void HandlePhaseChanged(EscalationPhaseSO phase)
    {
        isChaosPhase    = phase.chaseActive;
        isEscalatePhase = phase.hunterAware && !phase.chaseActive;
    }

    // ── Update ─────────────────────────────────────────────────────────────────

    private void Update()
    {
        float target = ComputeTargetAlpha();

        // Enable the root before fading in, disable after fully faded out
        if (target > 0f && vignetteRoot != null && !vignetteRoot.activeSelf)
            vignetteRoot.SetActive(true);

        if (canvasGroup != null)
        {
            canvasGroup.alpha = Mathf.MoveTowards(
                canvasGroup.alpha, target, fadeSpeed * Time.deltaTime);

            canvasGroup.blocksRaycasts = canvasGroup.alpha > 0.01f;
        }

        // Deactivate once fully faded out — keeps draw calls zero when invisible
        if (target <= 0f && canvasGroup != null && canvasGroup.alpha <= 0.01f
            && vignetteRoot != null && vignetteRoot.activeSelf)
        {
            canvasGroup.alpha = 0f;
            vignetteRoot.SetActive(false);
        }
    }

    private float ComputeTargetAlpha()
    {
        // ── Chaos: always show at full intensity ───────────────────────────────
        if (isChaosPhase)
            return chaosMaxAlpha;

        // ── Escalate: show only when Larry is nearby ──────────────────────────
        if (isEscalatePhase && player != null)
        {
            float dist = GetNearestHunterDistance();
            if (dist < larryNearDistance)
            {
                // Fade from 0 at the boundary to escalateMaxAlpha at closest range
                float t = 1f - Mathf.Clamp01(dist / larryNearDistance);
                return t * escalateMaxAlpha;
            }
        }

        // ── Scout / too far: hidden ────────────────────────────────────────────
        return 0f;
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    private float GetNearestHunterDistance()
    {
        float nearestDist = float.PositiveInfinity;

        if (larry != null)
            nearestDist = Mathf.Min(nearestDist, Vector3.Distance(player.position, larry.position));

        if (poto != null)
            nearestDist = Mathf.Min(nearestDist, Vector3.Distance(player.position, poto.position));

        return nearestDist;
    }

    private void SetVignetteActive(bool active, bool instant = false)
    {
        if (vignetteRoot != null)
            vignetteRoot.SetActive(active);

        if (canvasGroup != null && instant)
        {
            canvasGroup.alpha = active ? 1f : 0f;
            canvasGroup.blocksRaycasts = active;
            canvasGroup.interactable = false;
        }
    }
}
