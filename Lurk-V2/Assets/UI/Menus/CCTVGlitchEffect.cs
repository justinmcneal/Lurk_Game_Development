using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Full-screen CCTV-style glitch effect overlay.
/// Attach to a full-screen RawImage with the CCTVGlitch material.
/// </summary>
public class CCTVGlitchEffect : MonoBehaviour{
    [Header("References")]
    [SerializeField] private RawImage glitchOverlay;
    [SerializeField] private Material glitchMaterial;

    [Header("Ambient Glitch")]
    [SerializeField] private bool enableAmbientGlitch = true;
    [SerializeField] private float ambientIntensity = 0.05f;
    [SerializeField] private float scanlineIntensity = 0.15f;
    [SerializeField] private float noiseIntensity = 0.08f;

    [Header("Glitch Burst")]
    [SerializeField] private float burstIntensity = 0.4f;
    [SerializeField] private float burstDuration = 0.15f;
    [SerializeField] private float burstNoiseIntensity = 0.3f;

    // Shader property IDs for performance
    private static readonly int GlitchIntensity = Shader.PropertyToID("_GlitchIntensity");
    private static readonly int ScanlineIntensity = Shader.PropertyToID("_ScanlineIntensity");
    private static readonly int NoiseIntensity = Shader.PropertyToID("_NoiseIntensity");
    private static readonly int TimeOffset = Shader.PropertyToID("_TimeOffset");

    private Material instanceMaterial;
    private float currentIntensity;
    private float targetIntensity;

    private void Awake(){
        if (glitchMaterial != null){
            // Create instance to avoid modifying the original
            instanceMaterial = new Material(glitchMaterial);
            if (glitchOverlay != null)
                glitchOverlay.material = instanceMaterial;
        }

        currentIntensity = enableAmbientGlitch ? ambientIntensity : 0f;
        targetIntensity = currentIntensity;
    }

    private void Update(){
        if (instanceMaterial == null) return;

        // Smooth transition to target intensity
        currentIntensity = Mathf.Lerp(currentIntensity, targetIntensity, Time.deltaTime * 10f);

        // Update shader properties
        instanceMaterial.SetFloat(GlitchIntensity, currentIntensity);
        instanceMaterial.SetFloat(ScanlineIntensity, scanlineIntensity);
        instanceMaterial.SetFloat(NoiseIntensity, noiseIntensity + (currentIntensity > ambientIntensity ? burstNoiseIntensity : 0f));
        instanceMaterial.SetFloat(TimeOffset, Time.time);

        // Random ambient glitch spikes
        if (enableAmbientGlitch && Random.value < 0.002f){
            StartCoroutine(MicroGlitch());
        }
    }

    /// <summary>
    /// Trigger a glitch burst effect (call from SplashSequenceController).
    /// </summary>
    public IEnumerator PlayGlitchBurst(){
        targetIntensity = burstIntensity;
        yield return new WaitForSeconds(burstDuration);
        targetIntensity = enableAmbientGlitch ? ambientIntensity : 0f;
    }

    /// <summary>
    /// Fade in the glitch effect (e.g., during logo fade-in).
    /// </summary>
    public IEnumerator FadeIn(float duration){
        float startScanline = 0f;
        float startNoise = 0f;
        float t = 0f;

        while (t < duration){
            t += Time.deltaTime;
            float p = t / duration;

            // Ease in
            p = p * p;

            scanlineIntensity = Mathf.Lerp(startScanline, 0.15f, p);
            noiseIntensity = Mathf.Lerp(startNoise, 0.08f, p);
            targetIntensity = Mathf.Lerp(0f, ambientIntensity, p);

            yield return null;
        }

        scanlineIntensity = 0.15f;
        noiseIntensity = 0.08f;
        targetIntensity = ambientIntensity;
    }

    /// <summary>
    /// Small random glitch for ambient effect.
    /// </summary>
    private IEnumerator MicroGlitch(){
        float originalTarget = targetIntensity;
        targetIntensity = ambientIntensity * 3f;
        yield return new WaitForSeconds(0.05f);
        targetIntensity = originalTarget;
    }

    private void OnDestroy(){
        if (instanceMaterial != null)
            Destroy(instanceMaterial);
    }
}
