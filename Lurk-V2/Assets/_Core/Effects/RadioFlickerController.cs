using UnityEngine;
using UnityEngine.Audio;
using System.Collections;

/// <summary>
/// Makes lights and emissive materials flicker with radio static effects.
/// Attach to lights, screens, or any object with emissive materials.
/// Triggers automatically based on oxygen percentage.
/// </summary>
public class RadioFlickerController : MonoBehaviour
{
    [Header("Targets (assign what you want to flicker)")]
    [Tooltip("Light component to flicker (optional)")]
    [SerializeField] private Light targetLight;
    
    [Tooltip("Renderer with emissive material (optional)")]
    [SerializeField] private Renderer targetRenderer;
    
    [Tooltip("Name of the emission color property in the shader")]
    [SerializeField] private string emissivePropertyName = "_EmissionColor";

    [Header("Trigger Settings")]
    [SerializeField] private OxygenManager oxygen;
    
    [Tooltip("Oxygen percentages at which flicker triggers")]
    [SerializeField] private float[] triggerAtPercents = { 0.85f, 0.70f, 0.55f };
    
    [Tooltip("Random delay range before flicker starts (seconds)")]
    [SerializeField] private Vector2 triggerDelayRange = new Vector2(0f, 2f);

    [Header("Flicker Behavior")]
    [Tooltip("How long each flicker event lasts")]
    [SerializeField] private float flickerDuration = 2.5f;
    
    [Tooltip("Speed of flicker oscillation")]
    [SerializeField] private float flickerSpeed = 15f;
    
    [Tooltip("Minimum brightness during flicker (0-1)")]
    [Range(0f, 1f)]
    [SerializeField] private float minIntensity = 0.05f;
    
    [Tooltip("Maximum brightness during flicker (0-1)")]
    [Range(0f, 2f)]
    [SerializeField] private float maxIntensity = 1.2f;
    
    [Tooltip("Chance of complete blackout during flicker")]
    [Range(0f, 1f)]
    [SerializeField] private float blackoutChance = 0.3f;
    
    [Tooltip("Duration of blackout moments")]
    [SerializeField] private float blackoutDuration = 0.1f;

    [Header("Audio")]
    [SerializeField] private AudioMixerGroup sfxMixerGroup;
    
    [Tooltip("Static/buzz sound during flicker")]
    [SerializeField] private AudioClip staticClip;
    
    [Tooltip("Electric hum/buzz clip")]
    [SerializeField] private AudioClip buzzClip;
    
    [SerializeField] private float audioVolume = 0.4f;

    [Header("Advanced")]
    [Tooltip("If true, flicker can retrigger after cooldown")]
    [SerializeField] private bool canRetrigger = true;
    
    [SerializeField] private float retriggerCooldown = 10f;

    // Cached values
    private float originalLightIntensity;
    private Color originalLightColor;
    private Color originalEmission;
    private Material material;
    private AudioSource audioSource;       // looped static
    private AudioSource oneShotSource;     // buzz one-shots
    
    // State
    private int triggersUsed;
    private bool isFlickering;
    private float lastFlickerTime;
    private bool hasStarted;

    private void Awake()
    {
        // Create audio source
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 1f; // 3D
        audioSource.minDistance = 2f;
        audioSource.maxDistance = 20f;
        
        if (sfxMixerGroup != null)
            audioSource.outputAudioMixerGroup = sfxMixerGroup;

        // Create one-shot source (buzz/clicks)
        oneShotSource = gameObject.AddComponent<AudioSource>();
        oneShotSource.playOnAwake = false;
        oneShotSource.loop = false;
        oneShotSource.spatialBlend = audioSource.spatialBlend;
        oneShotSource.minDistance = audioSource.minDistance;
        oneShotSource.maxDistance = audioSource.maxDistance;

        if (sfxMixerGroup != null)
            oneShotSource.outputAudioMixerGroup = sfxMixerGroup;
    }

    private void Start()
    {
        if (oxygen == null)
            oxygen = FindFirstObjectByType<OxygenManager>();

        CacheTargetsAndSortThresholds();
        hasStarted = true;
    }

    private void Update()
    {
        if (oxygen == null || isFlickering) return;
        if (triggersUsed >= triggerAtPercents.Length && !canRetrigger) return;

        // Check cooldown for retrigger
        if (canRetrigger && triggersUsed >= triggerAtPercents.Length)
        {
            if (Time.time - lastFlickerTime < retriggerCooldown)
                return;
            triggersUsed = 0; // Reset for retrigger
        }

        float percent = oxygen.OxygenPercentRemaining;

        if (percent <= triggerAtPercents[triggersUsed])
        {
            triggersUsed++;
            float delay = Random.Range(triggerDelayRange.x, triggerDelayRange.y);
            StartCoroutine(TriggerFlickerDelayed(delay));
        }
    }

    private IEnumerator TriggerFlickerDelayed(float delay)
    {
        if (delay > 0)
            yield return new WaitForSeconds(delay);

        StartCoroutine(FlickerRoutine());
    }

    /// <summary>
    /// Manually trigger a flicker effect.
    /// </summary>
    public void TriggerFlicker()
    {
        if (!isFlickering)
            StartCoroutine(FlickerRoutine());
    }

    private IEnumerator FlickerRoutine()
    {
        isFlickering = true;
        lastFlickerTime = Time.time;

        // Play audio
        PlayFlickerAudio();

        float elapsed = 0f;
        float noiseOffset = Random.Range(0f, 100f);

        while (elapsed < flickerDuration)
        {
            // Calculate flicker intensity using Perlin noise for organic feel
            float noise = Mathf.PerlinNoise(Time.time * flickerSpeed + noiseOffset, 0f);
            float intensity = Mathf.Lerp(minIntensity, maxIntensity, noise);

            // Random blackout moments
            if (Random.value < blackoutChance * Time.deltaTime * flickerSpeed)
            {
                intensity = 0f;
                yield return new WaitForSeconds(blackoutDuration);
            }

            // Apply to light
            ApplyLightIntensity(intensity);

            // Apply to emissive material
            ApplyEmissionIntensity(intensity);

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (audioSource != null && audioSource.isPlaying)
        {
            audioSource.Stop();
            audioSource.loop = false;
            audioSource.clip = null;
        }

        // Restore original values smoothly
        yield return StartCoroutine(RestoreOriginalValues(0.3f));

        isFlickering = false;

        Debug.Log("[RadioFlicker] Flicker complete");
    }

    private void ApplyLightIntensity(float intensity)
    {
        if (targetLight == null) return;

        targetLight.intensity = originalLightIntensity * intensity;

        // Optional: Slight color shift during flicker
        if (intensity < 0.5f)
        {
            // Shift toward orange/red when dim
            targetLight.color = Color.Lerp(originalLightColor, new Color(1f, 0.7f, 0.5f), (0.5f - intensity) * 2f);
        }
        else
        {
            targetLight.color = originalLightColor;
        }
    }

    private void ApplyEmissionIntensity(float intensity)
    {
        if (material == null || !material.HasProperty(emissivePropertyName)) return;

        Color emission = originalEmission * intensity;
        material.SetColor(emissivePropertyName, emission);
    }

    private IEnumerator RestoreOriginalValues(float duration)
    {
        float elapsed = 0f;
        float startLightIntensity = targetLight != null ? targetLight.intensity : 0f;
        Color startEmission = material != null && material.HasProperty(emissivePropertyName) 
            ? material.GetColor(emissivePropertyName) 
            : Color.black;

        while (elapsed < duration)
        {
            float t = elapsed / duration;

            if (targetLight != null)
            {
                targetLight.intensity = Mathf.Lerp(startLightIntensity, originalLightIntensity, t);
                targetLight.color = Color.Lerp(targetLight.color, originalLightColor, t);
            }

            if (material != null && material.HasProperty(emissivePropertyName))
            {
                material.SetColor(emissivePropertyName, Color.Lerp(startEmission, originalEmission, t));
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        // Ensure final values are exact
        if (targetLight != null)
        {
            targetLight.intensity = originalLightIntensity;
            targetLight.color = originalLightColor;
        }

        if (material != null && material.HasProperty(emissivePropertyName))
        {
            material.SetColor(emissivePropertyName, originalEmission);
        }
    }

    private void PlayFlickerAudio()
    {
        if (audioSource == null) return;

        // Loop static during flicker
        if (staticClip != null)
        {
            audioSource.clip = staticClip;
            audioSource.loop = true;
            audioSource.volume = audioVolume;
            audioSource.Play();
        }

        // Buzz as one-shot
        if (buzzClip != null && oneShotSource != null)
        {
            oneShotSource.PlayOneShot(buzzClip, audioVolume * 0.6f);
        }
    }

    /// <summary>
    /// Runtime configuration entrypoint used by scene/bootstrap setup code.
    /// </summary>
    public void ConfigureRuntime(
        OxygenManager oxygenManager,
        Light lightTarget,
        Renderer rendererTarget,
        AudioClip staticAudioClip,
        AudioClip buzzAudioClip,
        float[] triggerPercents,
        Vector2 triggerDelay,
        float durationSeconds,
        float speed,
        float minIntensityValue,
        float maxIntensityValue,
        float blackoutChanceValue,
        float blackoutDurationSeconds,
        float volume,
        bool allowRetrigger,
        float retriggerCooldownSeconds,
        string emissionProperty = "_EmissionColor")
    {
        oxygen = oxygenManager;
        targetLight = lightTarget;
        targetRenderer = rendererTarget;
        staticClip = staticAudioClip;
        buzzClip = buzzAudioClip;
        triggerDelayRange = triggerDelay;
        flickerDuration = durationSeconds;
        flickerSpeed = speed;
        minIntensity = minIntensityValue;
        maxIntensity = maxIntensityValue;
        blackoutChance = blackoutChanceValue;
        blackoutDuration = blackoutDurationSeconds;
        audioVolume = volume;
        canRetrigger = allowRetrigger;
        retriggerCooldown = retriggerCooldownSeconds;

        if (!string.IsNullOrWhiteSpace(emissionProperty))
            emissivePropertyName = emissionProperty;

        if (triggerPercents != null && triggerPercents.Length > 0)
        {
            triggerAtPercents = new float[triggerPercents.Length];
            System.Array.Copy(triggerPercents, triggerAtPercents, triggerPercents.Length);
        }

        if (hasStarted)
            CacheTargetsAndSortThresholds();
    }

    private void CacheTargetsAndSortThresholds()
    {
        if (triggerAtPercents == null || triggerAtPercents.Length == 0)
            triggerAtPercents = new float[] { 0.85f, 0.70f, 0.55f };

        // Cache original light values
        if (targetLight != null)
        {
            originalLightIntensity = targetLight.intensity;
            originalLightColor = targetLight.color;
        }

        // Cache original material emission
        if (targetRenderer != null)
        {
            // Clean old runtime material before replacing it.
            if (material != null)
            {
                Destroy(material);
                material = null;
            }

            // Get instance material to avoid modifying shared material
            material = targetRenderer.material;

            if (material != null && material.HasProperty(emissivePropertyName))
            {
                originalEmission = material.GetColor(emissivePropertyName);
                material.EnableKeyword("_EMISSION");
            }
        }

        System.Array.Sort(triggerAtPercents);
        System.Array.Reverse(triggerAtPercents);
        triggersUsed = 0;
    }

    private void OnDestroy()
    {
        // Clean up instanced material
        if (material != null)
        {
            Destroy(material);
        }
    }
}
