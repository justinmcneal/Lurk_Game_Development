using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Audio Settings Page UI - AudioMixer Integrated
/// Controls Master, SFX, Specimen, and Background volumes via AudioMixer.
/// </summary>
public class AudioSettingsUI : MonoBehaviour
{
    [Header("Master Volume")]
    [SerializeField] private Slider masterVolumeSlider;
    [SerializeField] private TextMeshProUGUI masterVolumeText;

    [Header("SFX Volume")]
    [SerializeField] private Slider sfxVolumeSlider;
    [SerializeField] private TextMeshProUGUI sfxVolumeText;

    [Header("Specimen Volume")]
    [SerializeField] private Slider specimenVolumeSlider;
    [SerializeField] private TextMeshProUGUI specimenVolumeText;

    [Header("Background Volume")]
    [SerializeField] private Slider backgroundVolumeSlider;
    [SerializeField] private TextMeshProUGUI backgroundVolumeText;

    [Header("Optional Preview")]
    [SerializeField] private AudioSource previewAudioSource;
    [SerializeField] private AudioClip previewClip;

    private void OnEnable()
    {
        Debug.Log("[AudioSettingsUI] OnEnable called");
        
        InitializeSliders();
        LoadCurrentSettings();

        // Subscribe to changes
        masterVolumeSlider?.onValueChanged.AddListener(OnMasterVolumeChanged);
        sfxVolumeSlider?.onValueChanged.AddListener(OnSFXVolumeChanged);
        specimenVolumeSlider?.onValueChanged.AddListener(OnSpecimenVolumeChanged);
        backgroundVolumeSlider?.onValueChanged.AddListener(OnBackgroundVolumeChanged);
        
        Debug.Log("[AudioSettingsUI] Listeners subscribed");
    }

    private void OnDisable()
    {
        // Unsubscribe
        masterVolumeSlider?.onValueChanged.RemoveListener(OnMasterVolumeChanged);
        sfxVolumeSlider?.onValueChanged.RemoveListener(OnSFXVolumeChanged);
        specimenVolumeSlider?.onValueChanged.RemoveListener(OnSpecimenVolumeChanged);
        backgroundVolumeSlider?.onValueChanged.RemoveListener(OnBackgroundVolumeChanged);
    }

    #region Initialize

    private void InitializeSliders()
    {
        SetupSlider(masterVolumeSlider, 0f, 1f);
        SetupSlider(sfxVolumeSlider, 0f, 1f);
        SetupSlider(specimenVolumeSlider, 0f, 1f);
        SetupSlider(backgroundVolumeSlider, 0f, 1f);
    }

    private void SetupSlider(Slider slider, float min, float max)
    {
        if (slider == null) return;
        slider.minValue = min;
        slider.maxValue = max;
    }

    #endregion

    #region Load Settings

    private void LoadCurrentSettings()
    {
        if (SettingsManager.Instance == null)
        {
            Debug.LogError("[AudioSettingsUI] SettingsManager.Instance is NULL!");
            return;
        }

        Debug.Log($"[AudioSettingsUI] Loading settings - Master: {SettingsManager.Instance.MasterVolume}, SFX: {SettingsManager.Instance.SFXVolume}");

        // Master
        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.SetValueWithoutNotify(SettingsManager.Instance.MasterVolume);
        }
        UpdateVolumeText(masterVolumeText, SettingsManager.Instance.MasterVolume);

        // SFX
        if (sfxVolumeSlider != null)
        {
            sfxVolumeSlider.SetValueWithoutNotify(SettingsManager.Instance.SFXVolume);
        }
        UpdateVolumeText(sfxVolumeText, SettingsManager.Instance.SFXVolume);

        // Specimen
        if (specimenVolumeSlider != null)
        {
            specimenVolumeSlider.SetValueWithoutNotify(SettingsManager.Instance.SpecimenVolume);
        }
        UpdateVolumeText(specimenVolumeText, SettingsManager.Instance.SpecimenVolume);

        // Background
        if (backgroundVolumeSlider != null)
        {
            backgroundVolumeSlider.SetValueWithoutNotify(SettingsManager.Instance.BackgroundVolume);
        }
        UpdateVolumeText(backgroundVolumeText, SettingsManager.Instance.BackgroundVolume);
    }

    #endregion

    #region Change Handlers

    private void OnMasterVolumeChanged(float value)
    {
        Debug.Log($"[AudioSettingsUI] Master volume changed to: {value}");
        SettingsManager.Instance?.SetMasterVolume(value);
        UpdateVolumeText(masterVolumeText, value);
    }

    private void OnSFXVolumeChanged(float value)
    {
        Debug.Log($"[AudioSettingsUI] SFX volume changed to: {value}");
        SettingsManager.Instance?.SetSFXVolume(value);
        UpdateVolumeText(sfxVolumeText, value);

        // Optional: Play preview sound
        PlayPreviewSound(SettingsManager.Instance?.GetEffectiveSFXVolume() ?? value);
    }

    private void OnSpecimenVolumeChanged(float value)
    {
        Debug.Log($"[AudioSettingsUI] Specimen volume changed to: {value}");
        SettingsManager.Instance?.SetSpecimenVolume(value);
        UpdateVolumeText(specimenVolumeText, value);
    }

    private void OnBackgroundVolumeChanged(float value)
    {
        Debug.Log($"[AudioSettingsUI] Background volume changed to: {value}");
        SettingsManager.Instance?.SetBackgroundVolume(value);
        UpdateVolumeText(backgroundVolumeText, value);
    }

    private void UpdateVolumeText(TextMeshProUGUI text, float value)
    {
        if (text != null)
        {
            text.text = $"{Mathf.RoundToInt(value * 100)}%";
        }
    }

    #endregion

    #region Preview

    private float lastPreviewTime;
    private const float PREVIEW_COOLDOWN = 0.3f;

    private void PlayPreviewSound(float volume)
    {
        if (previewAudioSource == null || previewClip == null) return;
        if (Time.unscaledTime - lastPreviewTime < PREVIEW_COOLDOWN) return;

        lastPreviewTime = Time.unscaledTime;
        previewAudioSource.PlayOneShot(previewClip, volume);
    }

    #endregion

    #region Reset

    public void ResetToDefaults()
    {
        SettingsManager.Instance?.ResetAudioToDefaults();
        LoadCurrentSettings();
    }

    #endregion
}
