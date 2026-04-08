using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Central Settings Manager with AudioMixer Integration
/// Singleton that stores, loads, and saves all game settings to PlayerPrefs.
/// Controls AudioMixer for global audio management.
/// Access via SettingsManager.Instance
/// </summary>
public class SettingsManager : MonoBehaviour
{
    public static SettingsManager Instance { get; private set; }

    [Header("Audio Mixer")]
    [SerializeField] private AudioMixer audioMixer;

    #region PlayerPrefs Keys
    // Display
    private const string KEY_RESOLUTION_WIDTH = "Settings_ResolutionWidth";
    private const string KEY_RESOLUTION_HEIGHT = "Settings_ResolutionHeight";
    private const string KEY_DISPLAY_MODE = "Settings_DisplayMode"; // 0=Fullscreen, 1=Windowed, 2=Borderless
    private const string KEY_TEXTURE_QUALITY = "Settings_TextureQuality"; // 0=Low, 1=Medium, 2=High, 3=Ultra
    private const string KEY_BRIGHTNESS = "Settings_Brightness";
    private const string KEY_CAMERA_FOV = "Settings_CameraFOV";

    // Audio
    private const string KEY_MASTER_VOLUME = "Settings_MasterVolume";
    private const string KEY_SFX_VOLUME = "Settings_SFXVolume";
    private const string KEY_SPECIMEN_VOLUME = "Settings_SpecimenVolume";
    private const string KEY_BACKGROUND_VOLUME = "Settings_BackgroundVolume";

    // Controls
    private const string KEY_SENSITIVITY = "Settings_Sensitivity";
    #endregion

    #region Display Settings
    public int ResolutionWidth { get; private set; }
    public int ResolutionHeight { get; private set; }
    public int DisplayMode { get; private set; } // 0=Fullscreen, 1=Windowed, 2=Borderless
    public int TextureQuality { get; private set; } // 0=Low, 1=Medium, 2=High, 3=Ultra
    public float Brightness { get; private set; } // 0-100
    public float CameraFOV { get; private set; } // Camera FOV in degrees
    #endregion

    #region Audio Settings
    public float MasterVolume { get; private set; } // 0-1
    public float SFXVolume { get; private set; } // 0-1
    public float SpecimenVolume { get; private set; } // 0-1
    public float BackgroundVolume { get; private set; } // 0-1
    #endregion

    #region Controls Settings
    public float Sensitivity { get; private set; } // 1-100
    #endregion

    #region Events
    public event System.Action OnDisplaySettingsChanged;
    public event System.Action OnAudioSettingsChanged;
    public event System.Action OnControlsSettingsChanged;
    public event System.Action OnAllSettingsLoaded;
    #endregion

    private void Awake()
    {
        // Singleton pattern with persistence
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        // Auto-load AudioMixer if not assigned
        if (audioMixer == null)
        {
            audioMixer = Resources.Load<AudioMixer>("GlobalAudioMixer");
            if (audioMixer == null)
            {
                // Try finding it in the Audio folder
                audioMixer = Resources.Load<AudioMixer>("Audio/GlobalAudioMixer");
            }
            
            if (audioMixer != null)
            {
                Debug.Log("[SettingsManager] Auto-loaded AudioMixer from Resources");
            }
            else
            {
                Debug.LogError("[SettingsManager] AudioMixer not found! Place GlobalAudioMixer in a Resources folder or assign it manually.");
            }
        }

        LoadAllSettings();
    }

    #region Load Settings
    public void LoadAllSettings()
    {
        LoadDisplaySettings();
        LoadAudioSettings();
        LoadControlsSettings();

        OnAllSettingsLoaded?.Invoke();
        Debug.Log("[SettingsManager] All settings loaded.");
    }

    private void LoadDisplaySettings()
    {
        // Default to current screen resolution
        ResolutionWidth = PlayerPrefs.GetInt(KEY_RESOLUTION_WIDTH, Screen.currentResolution.width);
        ResolutionHeight = PlayerPrefs.GetInt(KEY_RESOLUTION_HEIGHT, Screen.currentResolution.height);
        DisplayMode = PlayerPrefs.GetInt(KEY_DISPLAY_MODE, 0); // Default: Fullscreen
        TextureQuality = PlayerPrefs.GetInt(KEY_TEXTURE_QUALITY, 3); // Default: Ultra
        Brightness = PlayerPrefs.GetFloat(KEY_BRIGHTNESS, 50f); // Default: 50%
        CameraFOV = Mathf.Clamp(PlayerPrefs.GetFloat(KEY_CAMERA_FOV, 60f), 50f, 100f);
    }

    private void LoadAudioSettings()
    {
        MasterVolume = PlayerPrefs.GetFloat(KEY_MASTER_VOLUME, 1f);
        SFXVolume = PlayerPrefs.GetFloat(KEY_SFX_VOLUME, 1f);
        SpecimenVolume = PlayerPrefs.GetFloat(KEY_SPECIMEN_VOLUME, 1f);
        BackgroundVolume = PlayerPrefs.GetFloat(KEY_BACKGROUND_VOLUME, 1f);

        // Apply loaded values to AudioMixer
        ApplyAudioMixerSettings();
    }

    private void LoadControlsSettings()
    {
        Sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KEY_SENSITIVITY, 50f), 1f, 100f);
        // Save clamped value back in case it was out of range from old settings
        PlayerPrefs.SetFloat(KEY_SENSITIVITY, Sensitivity);
        PlayerPrefs.Save();
    }
    #endregion

    #region Set Display Settings
    public void SetResolution(int width, int height)
    {
        ResolutionWidth = width;
        ResolutionHeight = height;
        PlayerPrefs.SetInt(KEY_RESOLUTION_WIDTH, width);
        PlayerPrefs.SetInt(KEY_RESOLUTION_HEIGHT, height);
        PlayerPrefs.Save();

        ApplyResolution();
        OnDisplaySettingsChanged?.Invoke();
    }

    public void SetDisplayMode(int mode)
    {
        DisplayMode = Mathf.Clamp(mode, 0, 2);
        PlayerPrefs.SetInt(KEY_DISPLAY_MODE, DisplayMode);
        PlayerPrefs.Save();

        ApplyResolution(); // Resolution and mode are applied together
        OnDisplaySettingsChanged?.Invoke();
    }

    public void SetTextureQuality(int quality)
    {
        TextureQuality = Mathf.Clamp(quality, 0, 3);
        PlayerPrefs.SetInt(KEY_TEXTURE_QUALITY, TextureQuality);
        PlayerPrefs.Save();

        ApplyTextureQuality();
        OnDisplaySettingsChanged?.Invoke();
    }

    public void SetBrightness(float value)
    {
        Brightness = Mathf.Clamp(value, 0f, 100f);
        PlayerPrefs.SetFloat(KEY_BRIGHTNESS, Brightness);
        PlayerPrefs.Save();

        ApplyBrightness();
        OnDisplaySettingsChanged?.Invoke();
    }

    public void SetCameraFOV(float value)
    {
        CameraFOV = Mathf.Clamp(value, 50f, 100f);
        PlayerPrefs.SetFloat(KEY_CAMERA_FOV, CameraFOV);
        PlayerPrefs.Save();

        OnDisplaySettingsChanged?.Invoke();
    }
    #endregion

    #region Set Audio Settings
    public void SetMasterVolume(float value)
    {
        MasterVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(KEY_MASTER_VOLUME, MasterVolume);
        PlayerPrefs.Save();
        
        SetMixerVolume("MasterVolume", MasterVolume);
        OnAudioSettingsChanged?.Invoke();
    }

    public void SetSFXVolume(float value)
    {
        SFXVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(KEY_SFX_VOLUME, SFXVolume);
        PlayerPrefs.Save();
        
        SetMixerVolume("SFXVolume", SFXVolume);
        OnAudioSettingsChanged?.Invoke();
    }

    public void SetSpecimenVolume(float value)
    {
        SpecimenVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(KEY_SPECIMEN_VOLUME, SpecimenVolume);
        PlayerPrefs.Save();
        
        SetMixerVolume("SpecimenVolume", SpecimenVolume);
        OnAudioSettingsChanged?.Invoke();
    }

    public void SetBackgroundVolume(float value)
    {
        BackgroundVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(KEY_BACKGROUND_VOLUME, BackgroundVolume);
        PlayerPrefs.Save();
        
        SetMixerVolume("BackgroundVolume", BackgroundVolume);
        OnAudioSettingsChanged?.Invoke();
    }

    /// <summary>
    /// Converts linear volume (0-1) to decibel scale and sets mixer parameter.
    /// </summary>
    private void SetMixerVolume(string parameterName, float linearValue)
    {
        if (audioMixer == null)
        {
            Debug.LogError($"[SettingsManager] AudioMixer not assigned! Cannot set {parameterName}. Please assign the AudioMixer in the Inspector!");
            return;
        }

        // Convert linear (0-1) to decibel (-80 to 0)
        // Use -80dB as minimum instead of -Infinity for smoother control
        float db = linearValue > 0.0001f ? 20f * Mathf.Log10(linearValue) : -80f;
        
        bool success = audioMixer.SetFloat(parameterName, db);
        
        if (success)
        {
            Debug.Log($"[SettingsManager] Set '{parameterName}' to {db:F2} dB (linear: {linearValue:F2})");
        }
        else
        {
            Debug.LogError($"[SettingsManager] Failed to set '{parameterName}'! Check if this parameter is exposed in the AudioMixer.");
        }
    }

    /// <summary>
    /// Apply all audio settings to the mixer (called on load).
    /// </summary>
    private void ApplyAudioMixerSettings()
    {
        SetMixerVolume("MasterVolume", MasterVolume);
        SetMixerVolume("BackgroundVolume", BackgroundVolume);
        SetMixerVolume("SFXVolume", SFXVolume);
        SetMixerVolume("SpecimenVolume", SpecimenVolume);
    }
    #endregion

    #region Set Controls Settings
    public void SetSensitivity(float value)
    {
        Sensitivity = Mathf.Clamp(value, 1f, 100f);
        PlayerPrefs.SetFloat(KEY_SENSITIVITY, Sensitivity);
        PlayerPrefs.Save();
        OnControlsSettingsChanged?.Invoke();
    }
    #endregion

    #region Apply Settings
    private void ApplyResolution()
    {
        FullScreenMode mode = DisplayMode switch
        {
            0 => FullScreenMode.ExclusiveFullScreen,
            1 => FullScreenMode.Windowed,
            2 => FullScreenMode.FullScreenWindow, // Borderless
            _ => FullScreenMode.ExclusiveFullScreen
        };

        Screen.SetResolution(ResolutionWidth, ResolutionHeight, mode);
        Debug.Log($"[SettingsManager] Resolution set to {ResolutionWidth}x{ResolutionHeight}, Mode: {mode}");
    }

    private void ApplyTextureQuality()
    {
        // Unity's master texture limit (0 = full res, 1 = half, 2 = quarter, etc.)
        // We invert: 3 (Ultra) = 0, 2 (High) = 1, 1 (Medium) = 2, 0 (Low) = 3
        int textureLimit = 3 - TextureQuality;
        QualitySettings.globalTextureMipmapLimit = textureLimit;
        Debug.Log($"[SettingsManager] Texture Quality set to level {TextureQuality} (mipmap limit: {textureLimit})");
    }

    private void ApplyBrightness()
    {
        // Brightness is typically applied via post-processing or a screen overlay
        // For now, we just store the value; it will be applied by a BrightnessController
        Debug.Log($"[SettingsManager] Brightness set to {Brightness}");
    }

    public void ApplyAllSettings()
    {
        ApplyResolution();
        ApplyTextureQuality();
        ApplyBrightness();
        Debug.Log("[SettingsManager] All display settings applied.");
    }
    #endregion

    #region Reset to Defaults
    public void ResetDisplayToDefaults()
    {
        SetResolution(Screen.currentResolution.width, Screen.currentResolution.height);
        SetDisplayMode(0);
        SetTextureQuality(3);
        SetBrightness(50f);
        SetCameraFOV(60f);
    }

    public void ResetAudioToDefaults()
    {
        SetMasterVolume(1f);
        SetSFXVolume(1f);
        SetSpecimenVolume(1f);
        SetBackgroundVolume(1f);
    }

    public void ResetControlsToDefaults()
    {
        SetSensitivity(50f);
    }

    public void ResetAllToDefaults()
    {
        ResetDisplayToDefaults();
        ResetAudioToDefaults();
        ResetControlsToDefaults();
        Debug.Log("[SettingsManager] All settings reset to defaults.");
    }
    #endregion

    #region Utility
    /// <summary>
    /// Calculate effective volume for a specific category.
    /// Always multiplied by MasterVolume.
    /// </summary>
    public float GetEffectiveSFXVolume() => MasterVolume * SFXVolume;
    public float GetEffectiveSpecimenVolume() => MasterVolume * SpecimenVolume;
    public float GetEffectiveBackgroundVolume() => MasterVolume * BackgroundVolume;
    #endregion
}
