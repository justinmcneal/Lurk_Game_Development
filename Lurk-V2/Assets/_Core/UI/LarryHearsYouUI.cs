using UnityEngine;
using TMPro;
using System.Collections;

/// <summary>
/// Displays creepy text prompts when Larry detects the player's noise.
/// Shows brief, unsettling messages that fade in/out.
/// </summary>
public class LarryHearsYouUI : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("TextMeshPro text component for displaying messages")]
    [SerializeField] private TextMeshProUGUI messageText;
    
    [Tooltip("Optional CanvasGroup for fade effects")]
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Display Settings")]
    [Tooltip("How long the message stays visible")]
    [SerializeField] private float displayDuration = 2f;
    
    [Tooltip("Fade in/out speed")]
    [SerializeField] private float fadeDuration = 0.3f;
    
    [Tooltip("Minimum time between messages")]
    [SerializeField] private float cooldownDuration = 5f;
    
    [Tooltip("Only show messages during Escalate phase (not Chaos)")]
    [SerializeField] private bool escalatePhaseOnly = true;

    [Header("Messages")]
    [Tooltip("Pool of creepy messages to display")]
    [SerializeField] private string[] creepyMessages = new string[]
    {
        "He heard you...",
        "Something's listening...",
        "You made a sound...",
        "It knows you're here...",
        "Silence... too late.",
        "That was too loud...",
        "He's coming...",
        "You shouldn't have done that...",
        "Larry hears you...",
        "Shhhh... it's too late now.",
        "He's aware of you...",
        "You've been noticed..."
    };

    [Header("Intensity-Based Messages")]
    [Tooltip("Messages for high intensity sounds (sprinting, jumping)")]
    [SerializeField] private string[] highIntensityMessages = new string[]
    {
        "He HEARD that.",
        "TOO LOUD!",
        "He's rushing toward you...",
        "That got his attention...",
        "He knows EXACTLY where you are.",
        "Bad move."
    };
    
    [Tooltip("Intensity threshold for high-intensity messages")]
    [SerializeField] private float highIntensityThreshold = 0.7f;

    private float lastMessageTime = -100f;
    private Coroutine displayCoroutine;
    private EscalationManager escalation;
    private bool isEscalatePhase;

    private void Start()
    {
        // Find escalation manager
        escalation = FindFirstObjectByType<EscalationManager>();
        
        if (escalation != null)
        {
            escalation.OnPhaseChanged += OnPhaseChanged;
            if (escalation.CurrentPhase != null)
                OnPhaseChanged(escalation.CurrentPhase);
        }

        // Subscribe to Larry hearing events
        LarryBrain.OnLarryHeardNoise += OnLarryHeardNoise;

        // Initialize UI as hidden
        if (canvasGroup != null)
            canvasGroup.alpha = 0f;
        if (messageText != null)
            messageText.text = "";
    }

    private void OnDestroy()
    {
        if (escalation != null)
            escalation.OnPhaseChanged -= OnPhaseChanged;
        
        LarryBrain.OnLarryHeardNoise -= OnLarryHeardNoise;
    }

    private void OnPhaseChanged(EscalationPhaseSO phase)
    {
        if (phase == null) return;
        
        // Track if we're in Escalate phase (hunterAware but not chasing)
        isEscalatePhase = phase.hunterAware && !phase.chaseActive;
    }

    private void OnLarryHeardNoise(string source, float intensity)
    {
        // Respect cooldown
        if (Time.time - lastMessageTime < cooldownDuration)
            return;

        // Optionally only show in Escalate phase
        if (escalatePhaseOnly && !isEscalatePhase)
            return;

        // Skip if source is not from player (environment sounds, etc.)
        if (source == null || !IsPlayerNoise(source))
            return;

        // Pick appropriate message based on intensity
        string message = GetRandomMessage(intensity);
        ShowMessage(message);
    }

    private bool IsPlayerNoise(string source)
    {
        string lower = source.ToLowerInvariant();
        return lower.Contains("player") || 
               lower.Contains("walk") || 
               lower.Contains("sprint") || 
               lower.Contains("jump") || 
               lower.Contains("footstep") ||
               lower.Contains("land");
    }

    private string GetRandomMessage(float intensity)
    {
        if (intensity >= highIntensityThreshold && highIntensityMessages.Length > 0)
        {
            return highIntensityMessages[Random.Range(0, highIntensityMessages.Length)];
        }
        
        if (creepyMessages.Length > 0)
        {
            return creepyMessages[Random.Range(0, creepyMessages.Length)];
        }
        
        return "He heard you...";
    }

    private void ShowMessage(string message)
    {
        lastMessageTime = Time.time;

        if (displayCoroutine != null)
            StopCoroutine(displayCoroutine);
        
        displayCoroutine = StartCoroutine(DisplayMessageCoroutine(message));
    }

    private IEnumerator DisplayMessageCoroutine(string message)
    {
        if (messageText != null)
            messageText.text = message;

        // Fade in
        if (canvasGroup != null)
        {
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                canvasGroup.alpha = Mathf.Lerp(0f, 1f, elapsed / fadeDuration);
                yield return null;
            }
            canvasGroup.alpha = 1f;
        }

        // Hold
        yield return new WaitForSeconds(displayDuration);

        // Fade out
        if (canvasGroup != null)
        {
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                canvasGroup.alpha = Mathf.Lerp(1f, 0f, elapsed / fadeDuration);
                yield return null;
            }
            canvasGroup.alpha = 0f;
        }

        if (messageText != null)
            messageText.text = "";
    }

    /// <summary>
    /// Manually trigger a message (for testing or scripted events).
    /// </summary>
    public void TriggerMessage(string customMessage = null)
    {
        string message = customMessage ?? GetRandomMessage(0.5f);
        ShowMessage(message);
    }
}
