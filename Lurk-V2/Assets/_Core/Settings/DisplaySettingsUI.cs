using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

/// <summary>
/// PHASE S2: Display Settings Page UI
/// Controls resolution, display mode, texture quality, and brightness.
/// </summary>
public class DisplaySettingsUI : MonoBehaviour
{
    [Header("Resolution")]
    [SerializeField] private TMP_Dropdown resolutionDropdown;
    private List<Resolution> availableResolutions = new List<Resolution>();

    [Header("Display Mode")]
    [SerializeField] private TMP_Dropdown displayModeDropdown;
    private readonly string[] displayModeOptions = { "Fullscreen", "Windowed", "Borderless" };

    [Header("Texture Quality")]
    [SerializeField] private TMP_Dropdown textureQualityDropdown;
    private readonly string[] textureQualityOptions = { "Low", "Medium", "High", "Ultra" };

    [Header("Brightness")]
    [SerializeField] private Slider brightnessSlider;
    [SerializeField] private TextMeshProUGUI brightnessValueText;

    [Header("Field Of View")]
    [SerializeField] private Slider fovSlider;
    [SerializeField] private TextMeshProUGUI fovValueText;

    private void OnEnable()
    {
        // Initialize dropdowns
        PopulateResolutionDropdown();
        PopulateDisplayModeDropdown();
        PopulateTextureQualityDropdown();

        // Load current values from SettingsManager
        LoadCurrentSettings();

        // Subscribe to changes
        resolutionDropdown?.onValueChanged.AddListener(OnResolutionChanged);
        displayModeDropdown?.onValueChanged.AddListener(OnDisplayModeChanged);
        textureQualityDropdown?.onValueChanged.AddListener(OnTextureQualityChanged);
        brightnessSlider?.onValueChanged.AddListener(OnBrightnessChanged);
        fovSlider?.onValueChanged.AddListener(OnFovChanged);
    }

    private void OnDisable()
    {
        // Unsubscribe
        resolutionDropdown?.onValueChanged.RemoveListener(OnResolutionChanged);
        displayModeDropdown?.onValueChanged.RemoveListener(OnDisplayModeChanged);
        textureQualityDropdown?.onValueChanged.RemoveListener(OnTextureQualityChanged);
        brightnessSlider?.onValueChanged.RemoveListener(OnBrightnessChanged);
        fovSlider?.onValueChanged.RemoveListener(OnFovChanged);
    }

    #region Populate Dropdowns

    private void PopulateResolutionDropdown()
    {
        if (resolutionDropdown == null) return;

        resolutionDropdown.ClearOptions();
        availableResolutions.Clear();

        // Common resolutions to include
        List<Resolution> commonResolutions = new List<Resolution>();
        Resolution[] allResolutions = Screen.resolutions;
        
        // Define standard resolutions to include (below Full HD)
        HashSet<string> standardResolutions = new HashSet<string>
        {
            "800x600",    // SVGA
            "1024x576",   // WSVGA
            "1024x768",   // XGA
            "1152x864",   // XGA+
            "1280x720",   // HD
            "1280x800",   // WXGA
            "1360x768",   // HD
            "1366x768",   // Common laptop
            "1600x900",   // HD+
            "1920x1080"   // Full HD
        };

        // Get unique resolutions and filter to standard ones
        HashSet<string> seenResolutions = new HashSet<string>();
        
        foreach (var res in allResolutions)
        {
            string key = $"{res.width}x{res.height}";
            
            // Only include if it's a standard resolution and haven't seen it yet
            if (standardResolutions.Contains(key) && !seenResolutions.Contains(key))
            {
                seenResolutions.Add(key);
                commonResolutions.Add(res);
            }
        }

        // Always include current screen resolution if not in the list
        Resolution currentRes = Screen.currentResolution;
        string currentKey = $"{currentRes.width}x{currentRes.height}";
        if (!seenResolutions.Contains(currentKey))
        {
            commonResolutions.Add(currentRes);
        }

        // Sort by resolution (largest first)
        commonResolutions.Sort((a, b) =>
        {
            int aPixels = a.width * a.height;
            int bPixels = b.width * b.height;
            return bPixels.CompareTo(aPixels);
        });

        availableResolutions = commonResolutions;

        List<string> options = new List<string>();
        foreach (var res in availableResolutions)
        {
            options.Add($"{res.width} x {res.height}");
        }

        resolutionDropdown.AddOptions(options);
    }

    private void PopulateDisplayModeDropdown()
    {
        if (displayModeDropdown == null) return;

        displayModeDropdown.ClearOptions();
        displayModeDropdown.AddOptions(new List<string>(displayModeOptions));
    }

    private void PopulateTextureQualityDropdown()
    {
        if (textureQualityDropdown == null) return;

        textureQualityDropdown.ClearOptions();
        textureQualityDropdown.AddOptions(new List<string>(textureQualityOptions));
    }

    #endregion

    #region Load Current Settings

    private void LoadCurrentSettings()
    {
        if (SettingsManager.Instance == null)
        {
            Debug.LogWarning("[DisplaySettingsUI] SettingsManager not found!");
            return;
        }

        // Resolution
        int currentWidth = SettingsManager.Instance.ResolutionWidth;
        int currentHeight = SettingsManager.Instance.ResolutionHeight;
        int resIndex = FindResolutionIndex(currentWidth, currentHeight);
        if (resolutionDropdown != null && resIndex >= 0)
        {
            resolutionDropdown.SetValueWithoutNotify(resIndex);
        }

        // Display Mode
        if (displayModeDropdown != null)
        {
            displayModeDropdown.SetValueWithoutNotify(SettingsManager.Instance.DisplayMode);
        }

        // Texture Quality
        if (textureQualityDropdown != null)
        {
            textureQualityDropdown.SetValueWithoutNotify(SettingsManager.Instance.TextureQuality);
        }

        // Brightness
        if (brightnessSlider != null)
        {
            brightnessSlider.minValue = 0f;
            brightnessSlider.maxValue = 100f;
            brightnessSlider.SetValueWithoutNotify(SettingsManager.Instance.Brightness);
        }
        UpdateBrightnessText(SettingsManager.Instance.Brightness);

        if (fovSlider != null)
        {
            if (fovSlider.maxValue <= fovSlider.minValue)
            {
                fovSlider.minValue = 50f;
                fovSlider.maxValue = 100f;
            }

            fovSlider.SetValueWithoutNotify(SettingsManager.Instance.CameraFOV);
        }
        UpdateFovText(SettingsManager.Instance.CameraFOV);
    }

    private int FindResolutionIndex(int width, int height)
    {
        for (int i = 0; i < availableResolutions.Count; i++)
        {
            if (availableResolutions[i].width == width && availableResolutions[i].height == height)
            {
                return i;
            }
        }
        // Default to first (highest) resolution if not found
        return 0;
    }

    #endregion

    #region Change Handlers

    private void OnResolutionChanged(int index)
    {
        if (index < 0 || index >= availableResolutions.Count) return;

        Resolution selected = availableResolutions[index];
        SettingsManager.Instance?.SetResolution(selected.width, selected.height);
        Debug.Log($"[DisplaySettings] Resolution changed to {selected.width}x{selected.height}");
    }

    private void OnDisplayModeChanged(int index)
    {
        SettingsManager.Instance?.SetDisplayMode(index);
        Debug.Log($"[DisplaySettings] Display mode changed to {displayModeOptions[index]}");
    }

    private void OnTextureQualityChanged(int index)
    {
        SettingsManager.Instance?.SetTextureQuality(index);
        Debug.Log($"[DisplaySettings] Texture quality changed to {textureQualityOptions[index]}");
    }

    private void OnBrightnessChanged(float value)
    {
        SettingsManager.Instance?.SetBrightness(value);
        UpdateBrightnessText(value);
    }

    private void OnFovChanged(float value)
    {
        SettingsManager.Instance?.SetCameraFOV(value);
        UpdateFovText(value);
    }

    private void UpdateBrightnessText(float value)
    {
        if (brightnessValueText != null)
        {
            brightnessValueText.text = $"{Mathf.RoundToInt(value)}%";
        }
    }

    private void UpdateFovText(float value)
    {
        if (fovValueText != null)
        {
            fovValueText.text = $"{Mathf.RoundToInt(value)}";
        }
    }

    #endregion

    #region Reset

    public void ResetToDefaults()
    {
        SettingsManager.Instance?.ResetDisplayToDefaults();
        LoadCurrentSettings();
    }

    #endregion
}
