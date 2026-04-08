using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// PHASE S2b: Brightness Controller (Post-Processing Version)
/// Applies brightness setting via URP Post-Processing Volume.
/// Attach to a GameObject with a Volume component.
/// </summary>
[RequireComponent(typeof(Volume))]
public class BrightnessPostProcessing : MonoBehaviour
{
    private Volume volume;
    private ColorAdjustments colorAdjustments;

    // Brightness range: 0-100
    private const float MIN_EXPOSURE = -1.0f;  // Darker (at 0% brightness)
    private const float MAX_EXPOSURE = 1.2f;   // Brightest (at 100% brightness)

    private void Awake()
    {
        volume = GetComponent<Volume>();
        
        if (volume == null)
        {
            Debug.LogError("[BrightnessPostProcessing] Volume component not found!");
            return;
        }

        if (volume.profile == null)
        {
            Debug.LogError("[BrightnessPostProcessing] Volume Profile is not assigned!");
            return;
        }

        // Get or add ColorAdjustments override
        if (!volume.profile.TryGet(out colorAdjustments))
        {
            colorAdjustments = volume.profile.Add<ColorAdjustments>();
        }

        // Enable color adjustments and post exposure
        colorAdjustments.active = true;
        colorAdjustments.postExposure.overrideState = true;
    }

    private void Start()
    {
        // Subscribe to settings changes
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.OnDisplaySettingsChanged += UpdateBrightness;
            UpdateBrightness(); // Apply initial value
        }
        else
        {
            Debug.LogWarning("[BrightnessPostProcessing] SettingsManager.Instance is null!");
        }
    }

    private void OnDestroy()
    {
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.OnDisplaySettingsChanged -= UpdateBrightness;
        }
    }

    private void UpdateBrightness()
    {
        if (SettingsManager.Instance == null || colorAdjustments == null) return;

        float brightness = SettingsManager.Instance.Brightness; // 0-100
        float exposure = ConvertBrightnessToExposure(brightness);

        // Apply exposure adjustment
        colorAdjustments.postExposure.overrideState = true;
        colorAdjustments.postExposure.value = exposure;
    }

    private float ConvertBrightnessToExposure(float brightness)
    {
        // Map 0-100 brightness to exposure range (linear)
        // 0% → MIN_EXPOSURE (-1.0, darker)
        // 100% → MAX_EXPOSURE (1.2, very bright)
        return Mathf.Lerp(MIN_EXPOSURE, MAX_EXPOSURE, brightness / 100f);
    }

    /// <summary>
    /// Manually set brightness (used for preview in settings menu).
    /// </summary>
    public void SetBrightness(float value)
    {
        if (colorAdjustments == null) return;

        float exposure = ConvertBrightnessToExposure(value);
        colorAdjustments.postExposure.value = exposure;
    }
}
