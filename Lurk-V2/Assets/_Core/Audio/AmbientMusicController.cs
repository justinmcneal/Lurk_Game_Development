using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Phase-reactive ambient music controller with proximity-based tension layering.
/// Plays looping background audio that responds to escalation phases.
/// Adds a tension layer that intensifies when Larry gets closer during Escalate/Chaos.
/// Output: Background mixer group (for ambient drones/atmosphere).
/// </summary>
public class AmbientMusicController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private EscalationManager escalation;
    [SerializeField] private AudioMixerGroup backgroundMixerGroup;
    [SerializeField] private Transform larry;
    [SerializeField] private Transform player;

    [Header("Ambient Tracks")]
    [Tooltip("Default ambient loop (plays during Scout phase)")]
    [SerializeField] private AudioClip scoutAmbient;
    
    [Tooltip("Optional: Different track for Escalate phase")]
    [SerializeField] private AudioClip escalateAmbient;
    
    [Tooltip("Optional: Different track for Chaos phase")]
    [SerializeField] private AudioClip chaosAmbient;
    
    [Tooltip("Optional: Overrides chaos track specifically when chaseActive=true")]
    [SerializeField] private AudioClip chaseAmbientOverride;

    [Header("Proximity Tension Layer")]
    [Tooltip("Tension layer that fades in as Larry gets closer (strings, drones, etc)")]
    [SerializeField] private AudioClip tensionLayer;
    
    [Tooltip("Distance at which tension is silent")]
    [SerializeField] private float tensionMaxDistance = 30f;
    
    [Tooltip("Distance at which tension is at full volume")]
    [SerializeField] private float tensionMinDistance = 5f;
    
    [Tooltip("Maximum volume of tension layer")]
    [Range(0f, 1f)]
    [SerializeField] private float tensionMaxVolume = 0.4f;
    
    [Tooltip("How fast tension layer responds to distance changes")]
    [SerializeField] private float tensionSmoothSpeed = 3f;

    [Header("Volume Settings")]
    [Tooltip("Base volume before phase multiplier")]
    [Range(0f, 1f)]
    [SerializeField] private float baseVolume = 0.2f;
    
    [Tooltip("Multiply base volume by phase's audioIntensity")]
    [SerializeField] private bool usePhaseIntensity = true;
    
    [Tooltip("How fast volume transitions between phases (seconds)")]
    [SerializeField] private float fadeSpeed = 2f;
    
    [Header("Chase Accents")]
    [Tooltip("Optional one-shot stinger played when chase starts")]
    [SerializeField] private AudioClip chaseStartStinger;
    
    [Range(0f, 1f)]
    [SerializeField] private float chaseStingerVolume = 0.8f;

    private AudioSource ambientSource;
    private AudioSource tensionSource;
    private AudioSource stingerSource;
    private float targetVolume;
    private float targetTensionVolume;
    private bool isHunterActive;

    private void Awake()
    {
        // Create dedicated AudioSource for ambient music
        ambientSource = gameObject.AddComponent<AudioSource>();
        ambientSource.loop = true;
        ambientSource.playOnAwake = false;
        ambientSource.spatialBlend = 0f; // 2D (non-directional)
        ambientSource.priority = 64; // Medium priority
        
        if (backgroundMixerGroup != null)
            ambientSource.outputAudioMixerGroup = backgroundMixerGroup;

        // Create dedicated AudioSource for tension layer
        tensionSource = gameObject.AddComponent<AudioSource>();
        tensionSource.loop = true;
        tensionSource.playOnAwake = false;
        tensionSource.spatialBlend = 0f; // 2D
        tensionSource.priority = 65;
        tensionSource.volume = 0f;
        
        if (backgroundMixerGroup != null)
            tensionSource.outputAudioMixerGroup = backgroundMixerGroup;
        
        // Create one-shot source for chase start accent
        stingerSource = gameObject.AddComponent<AudioSource>();
        stingerSource.loop = false;
        stingerSource.playOnAwake = false;
        stingerSource.spatialBlend = 0f; // 2D
        stingerSource.priority = 63;
        
        if (backgroundMixerGroup != null)
            stingerSource.outputAudioMixerGroup = backgroundMixerGroup;
    }

    private void Start()
    {
        // Find EscalationManager if not assigned
        if (escalation == null)
            escalation = FindFirstObjectByType<EscalationManager>();

        // Find Larry and Player if not assigned
        if (larry == null)
            larry = FindLarry();
        if (player == null)
            player = GameObject.FindGameObjectWithTag("Player")?.transform;

        if (escalation == null)
        {
            Debug.LogWarning("[AmbientMusicController] EscalationManager not found. Using static ambient.");
            // Fall back to playing scout ambient at base volume
            PlayAmbient(scoutAmbient, baseVolume);
            return;
        }

        // Subscribe to phase changes
        escalation.OnPhaseChanged += OnPhaseChanged;
        escalation.OnChaseStart += OnChaseStart;

        // Initialize with current phase
        if (escalation.CurrentPhase != null)
            OnPhaseChanged(escalation.CurrentPhase);
        else if (scoutAmbient != null)
            PlayAmbient(scoutAmbient, baseVolume);

        // Start tension layer (will be silent until Larry is close)
        if (tensionLayer != null)
        {
            tensionSource.clip = tensionLayer;
            tensionSource.Play();
        }
    }

    private void OnDestroy()
    {
        if (escalation != null)
        {
            escalation.OnPhaseChanged -= OnPhaseChanged;
            escalation.OnChaseStart -= OnChaseStart;
        }
    }

    private void Update()
    {
        // Smooth ambient volume transitions
        if (ambientSource != null && !Mathf.Approximately(ambientSource.volume, targetVolume))
        {
            ambientSource.volume = Mathf.MoveTowards(
                ambientSource.volume,
                targetVolume,
                (1f / fadeSpeed) * Time.deltaTime
            );
        }

        // Update proximity-based tension layer
        UpdateTensionLayer();
    }

    private void UpdateTensionLayer()
    {
        if (tensionSource == null || tensionLayer == null) return;
        if (!isHunterActive)
        {
            // During Scout, tension layer is silent
            targetTensionVolume = 0f;
        }
        else if (larry != null && player != null)
        {
            // Calculate distance-based tension
            float distance = Vector3.Distance(larry.position, player.position);
            
            // Inverse lerp: far = 0, close = 1
            float proximityFactor = 1f - Mathf.InverseLerp(tensionMinDistance, tensionMaxDistance, distance);
            proximityFactor = Mathf.Clamp01(proximityFactor);
            
            targetTensionVolume = proximityFactor * tensionMaxVolume;
        }
        else
        {
            targetTensionVolume = 0f;
        }

        // Smooth tension volume
        tensionSource.volume = Mathf.MoveTowards(
            tensionSource.volume,
            targetTensionVolume,
            tensionSmoothSpeed * Time.deltaTime
        );
    }

    private void OnPhaseChanged(EscalationPhaseSO phase)
    {
        if (phase == null) return;

        // Track hunter activity for tension layer
        isHunterActive = phase.hunterAware;

        // Determine which clip to play based on phase/chase state
        AudioClip clip = GetClipForPhase(phase);
        
        // Calculate target volume
        float intensity = usePhaseIntensity ? phase.audioIntensity : 1f;
        float volume = baseVolume * intensity;

        Debug.Log($"[AmbientMusic] Phase '{phase.phaseName}' | intensity={intensity:0.00} | volume={volume:0.00} | hunterActive={isHunterActive}");

        // Crossfade to new track if different
        if (clip != null && clip != ambientSource.clip)
        {
            CrossfadeTo(clip, volume);
        }
        else
        {
            // Same clip, just adjust volume
            targetVolume = volume;
        }
    }

    private AudioClip GetClipForPhase(EscalationPhaseSO phase)
    {
        if (phase == null) return scoutAmbient;

        if (phase.chaseActive && chaseAmbientOverride != null)
            return chaseAmbientOverride;

        return phase.phaseName.ToLowerInvariant() switch
        {
            "escalate" when escalateAmbient != null => escalateAmbient,
            "chaos" when chaosAmbient != null => chaosAmbient,
            _ => scoutAmbient // Default/Scout or fallback
        };
    }

    private void PlayAmbient(AudioClip clip, float volume)
    {
        if (clip == null) return;

        ambientSource.clip = clip;
        ambientSource.volume = volume;
        targetVolume = volume;
        ambientSource.Play();
    }

    private void CrossfadeTo(AudioClip newClip, float newVolume)
    {
        // Simple crossfade: fade out current, switch clip, fade in
        // For more complex crossfading, use two AudioSources
        targetVolume = 0f;
        
        // When volume reaches 0, switch clip (handled in coroutine or Update check)
        StartCoroutine(CrossfadeCoroutine(newClip, newVolume));
    }

    private void OnChaseStart()
    {
        if (stingerSource == null || chaseStartStinger == null) return;
        stingerSource.PlayOneShot(chaseStartStinger, chaseStingerVolume);
    }

    private System.Collections.IEnumerator CrossfadeCoroutine(AudioClip newClip, float newVolume)
    {
        // Fade out
        while (ambientSource.volume > 0.01f)
        {
            ambientSource.volume = Mathf.MoveTowards(ambientSource.volume, 0f, (1f / fadeSpeed) * Time.deltaTime);
            yield return null;
        }

        // Switch clip
        ambientSource.clip = newClip;
        ambientSource.volume = 0f;
        ambientSource.Play();
        targetVolume = newVolume;

        // Fade in handled by Update()
    }

    /// <summary>
    /// Manually set volume (for settings menu integration).
    /// </summary>
    public void SetBaseVolume(float volume)
    {
        baseVolume = Mathf.Clamp01(volume);
        if (escalation?.CurrentPhase != null)
            OnPhaseChanged(escalation.CurrentPhase);
    }

    /// <summary>
    /// Find Larry by LarryBrain component (avoids requiring "Larry" tag).
    /// </summary>
    private Transform FindLarry()
    {
        var larryBrain = FindFirstObjectByType<LarryBrain>();
        return larryBrain != null ? larryBrain.transform : null;
    }
}
