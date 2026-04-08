using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PHASE S2b: Brightness Controller (UI Overlay Version)
/// Applies brightness setting via screen overlay for UI elements.
/// Used alongside BrightnessPostProcessing for complete brightness control.
/// Attach to a full-screen UI Image that covers the screen.
/// </summary>
[RequireComponent(typeof(Image))]
public class BrightnessController : MonoBehaviour
{
    private Image overlayImage;

    private void Awake()
    {
        overlayImage = GetComponent<Image>();

        // Start with transparent overlay
        overlayImage.color = new Color(0, 0, 0, 0);
        overlayImage.raycastTarget = false; // Don't block clicks
    }

    private void Start()
    {
        // Subscribe to settings changes
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.OnDisplaySettingsChanged += UpdateBrightness;
            UpdateBrightness(); // Apply initial value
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
        if (SettingsManager.Instance == null || overlayImage == null) return;

        float brightness = SettingsManager.Instance.Brightness; // 0-100

        // Map 0-100 brightness to alpha 220/255 down to 0
        // 0% brightness = 220/255 (0.863) black overlay
        // 100% brightness = 0 overlay (clear)
        float alpha = (100f - brightness) / 100f * 0.863f;
        overlayImage.color = new Color(0, 0, 0, alpha);
    }

    /// <summary>
    /// Manually set brightness (used for preview in settings menu).
    /// </summary>
    public void SetBrightness(float value)
    {
        if (overlayImage == null) return;

        // Map 0-100 brightness to alpha 220/255 down to 0
        float alpha = (100f - value) / 100f * 0.863f;
        overlayImage.color = new Color(0, 0, 0, alpha);
    }
}
