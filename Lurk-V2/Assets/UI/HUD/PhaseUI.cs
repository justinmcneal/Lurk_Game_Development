using UnityEngine;
using TMPro;
using System.Collections;
using UnityEngine.UI;

public class PhaseUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TextMeshProUGUI phaseText;
    [SerializeField] private TextMeshProUGUI threatText;
    [SerializeField] private TextMeshProUGUI phaseDescriptionText;
    [SerializeField] private TextMeshProUGUI phaseLegendText;
    [SerializeField] private CanvasGroup descriptionCanvasGroup;
    [SerializeField] private Graphic accentLineGraphic;
    [SerializeField] private Graphic phaseIconGraphic;

    [Header("Phase Colors")]
    [SerializeField] private Color scoutColor = Color.green;
    [SerializeField] private Color escalateColor = Color.yellow;
    [SerializeField] private Color chaosColor = Color.red;

    [Header("Description")]
    [SerializeField] private bool showDescriptionOnPhaseChange = true;
    [SerializeField] private float descriptionShowSeconds = 4f;
    [SerializeField] private float descriptionFadeSeconds = 0.35f;

    [Header("Gameplay Guidance")]
    [SerializeField] private bool showPersistentPhaseLegend = true;

    private EscalationManager escalation;
    private Coroutine descriptionRoutine;

    private void Start()
    {
        escalation = FindFirstObjectByType<EscalationManager>();

        if (escalation == null)
        {
            Debug.LogWarning("[PhaseUI] EscalationManager not found!");
            enabled = false;
            return;
        }

        // Subscribe to phase changes
        escalation.OnPhaseChanged += HandlePhaseChanged;

        UpdatePersistentLegend();

        // Initialize with current phase
        if (escalation.CurrentPhase != null)
            HandlePhaseChanged(escalation.CurrentPhase);
    }

    private void OnDestroy()
    {
        if (escalation != null)
            escalation.OnPhaseChanged -= HandlePhaseChanged;
    }

    private void HandlePhaseChanged(EscalationPhaseSO phase)
    {
        if (phaseText == null || phase == null) return;

        string explanation = GetPhaseExplanation(phase);
        phaseText.text = phaseDescriptionText == null
            ? $"{phase.phaseName}\n{explanation}"
            : phase.phaseName;

        // Color based on phase name
        string phaseLower = phase.phaseName.ToLower();
        Color phaseColor;
        if (phaseLower.Contains("scout"))
            phaseColor = scoutColor;
        else if (phaseLower.Contains("escalat"))
            phaseColor = escalateColor;
        else if (phaseLower.Contains("chaos"))
            phaseColor = chaosColor;
        else
            phaseColor = Color.white;

        phaseText.color = phaseColor;
        if (accentLineGraphic != null) accentLineGraphic.color = phaseColor;
        if (phaseIconGraphic != null) phaseIconGraphic.color = phaseColor;
        if (threatText != null)
        {
            threatText.text = GetThreatLabel(phase);
            threatText.color = phaseColor;
        }

        if (phaseDescriptionText != null)
            phaseDescriptionText.text = explanation;

        if (showDescriptionOnPhaseChange)
            ShowDescriptionTemporarily();
    }

    private string GetPhaseExplanation(EscalationPhaseSO phase)
    {
        if (!string.IsNullOrWhiteSpace(phase.description))
            return phase.description.Trim();

        string phaseLower = phase.phaseName.ToLowerInvariant();
        if (phaseLower.Contains("scout"))
            return "Low threat. Explore quietly and gather resources.";
        if (phaseLower.Contains("escalat"))
            return "Larry is listening. Loud actions are much riskier.";
        if (phaseLower.Contains("chaos"))
            return "High danger. Prioritize survival and extraction.";

        return "Threat phase changed.";
    }

    private string GetThreatLabel(EscalationPhaseSO phase)
    {
        if (phase == null)
            return "Threat: Unknown";

        string phaseLower = phase.phaseName.ToLowerInvariant();
        if (phase.chaseActive || phaseLower.Contains("chaos"))
            return "Threat: High";
        if (phase.hunterAware || phaseLower.Contains("escalat"))
            return "Threat: Medium";
        if (phaseLower.Contains("scout"))
            return "Threat: Low";

        return "Threat: Unknown";
    }

    private void UpdatePersistentLegend()
    {
        if (phaseLegendText == null)
            return;

        if (!showPersistentPhaseLegend)
        {
            phaseLegendText.text = string.Empty;
            return;
        }

        phaseLegendText.text =
            "How phases work:\n" +
            "Scout: low threat, explore quietly.\n" +
            "Escalate: Larry is listening, noise is risky.\n" +
            "Chaos: high danger, survival first.";
    }

    private void ShowDescriptionTemporarily()
    {
        if (descriptionCanvasGroup == null)
            return;

        if (descriptionRoutine != null)
            StopCoroutine(descriptionRoutine);

        descriptionRoutine = StartCoroutine(DescriptionSequence());
    }

    private IEnumerator DescriptionSequence()
    {
        descriptionCanvasGroup.alpha = 1f;
        yield return new WaitForSeconds(descriptionShowSeconds);

        float elapsed = 0f;
        float fadeDuration = Mathf.Max(0.01f, descriptionFadeSeconds);

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);
            descriptionCanvasGroup.alpha = 1f - t;
            yield return null;
        }

        descriptionCanvasGroup.alpha = 0f;
        descriptionRoutine = null;
    }
}
