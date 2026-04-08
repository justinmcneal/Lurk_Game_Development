using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;

/// <summary>
/// Flashlight item that can be toggled on/off with right-click when held.
/// 
/// Setup:
/// 1. Add this component to a GameObject with a Light (child or sibling)
/// 2. Add PickableItem component for pickup detection
/// 3. Add Rigidbody for physics/pickup
/// 4. The light will toggle on/off when pressing right-click while held
/// 
/// Note: This item is NOT consumable - it stays in inventory when used.
/// </summary>
[RequireComponent(typeof(PickableItem))]
public class FlashlightItem : MonoBehaviour
{
    [Header("Light Reference")]
    [Tooltip("The Light component to toggle. If not assigned, will search children.")]
    [SerializeField] private Light flashlight;

    [Header("Settings")]
    [Tooltip("Whether the flashlight starts on or off.")]
    [SerializeField] private bool startsOn = false;

    [Tooltip("Use KeybindManager for input. Disable to use raw Mouse input.")]
    [SerializeField] private bool useKeybindManager = true;

    [Header("Fog Assist")]
    [Tooltip("When enabled, turning on the flashlight temporarily lowers global fog density.")]
    [SerializeField] private bool improveVisibilityAgainstFog = false;

    [Tooltip("Multiplier applied to RenderSettings fog density while flashlight is on.")]
    [Range(0.05f, 1f)]
    [SerializeField] private float fogDensityMultiplierWhenOn = 0.35f;

    [Header("Audio (Optional)")]
    [Tooltip("Sound played when toggling the flashlight.")]
    [SerializeField] private AudioClip toggleSound;

    [Tooltip("Volume for the toggle sound.")]
    [Range(0f, 1f)]
    [SerializeField] private float toggleVolume = 0.5f;

    [Tooltip("AudioMixer group for this sound (e.g., SFX). Assign from GlobalAudioMixer.")]
    [SerializeField] private AudioMixerGroup mixerGroup;

    private AudioSource audioSource;
    private bool isOn;
    private bool fogStateCaptured;
    private bool initialFogEnabled;
    private float initialFogDensity;

    /// <summary>Whether the flashlight is currently on.</summary>
    public bool IsOn => isOn;

    void Awake()
    {
        // Auto-find light if not assigned
        if (flashlight == null)
        {
            flashlight = GetComponentInChildren<Light>();
            if (flashlight == null)
            {
                Debug.LogWarning($"[FlashlightItem] No Light found on {gameObject.name}! Add a Light component.");
            }
        }

        // Setup audio source for toggle sound
        if (toggleSound != null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f; // 3D sound
            
            // Route to mixer group (SFX) for volume control
            if (mixerGroup != null)
            {
                audioSource.outputAudioMixerGroup = mixerGroup;
            }
        }

        // Set initial state
        CaptureFogState();
        isOn = startsOn;
        ApplyFlashlightState();
    }

    private void OnDisable()
    {
        RestoreFogState();
    }

    private void OnDestroy()
    {
        RestoreFogState();
    }

    void Update()
    {
        // Only process input if this item is currently held by the player
        if (!IsHeld()) return;

        // Check for right-click / secondary action
        if (WasSecondaryPressed())
        {
            Toggle();
        }
    }

    /// <summary>
    /// Check if this item is currently being held by the player.
    /// An item is considered "held" when it's parented to a HoldPoint.
    /// </summary>
    private bool IsHeld()
    {
        // Check if we have a parent (held items are parented to HoldPoint)
        Transform parent = transform.parent;
        if (parent == null) return false;

        // Additional check: verify parent is a HoldPoint (optional safety check)
        // Items in world have no parent, items in backpack are disabled
        // Only held items are enabled AND have a parent
        return gameObject.activeInHierarchy && parent != null;
    }

    /// <summary>
    /// Check if the secondary action key (right-click) was pressed this frame.
    /// </summary>
    private bool WasSecondaryPressed()
    {
        if (useKeybindManager && KeybindManager.Instance != null)
        {
            return KeybindManager.Instance.WasPressedThisFrame(KeybindManager.ACTION_SECONDARY);
        }

        // Fallback to raw input
        if (Mouse.current != null)
        {
            return Mouse.current.rightButton.wasPressedThisFrame;
        }

        return false;
    }

    /// <summary>
    /// Toggle the flashlight on/off.
    /// </summary>
    public void Toggle()
    {
        isOn = !isOn;
        ApplyFlashlightState();

        // Play toggle sound
        if (audioSource != null && toggleSound != null)
        {
            audioSource.PlayOneShot(toggleSound, toggleVolume);
        }

        Debug.Log($"[FlashlightItem] Flashlight {(isOn ? "ON" : "OFF")}");
    }

    private void ApplyFlashlightState()
    {
        if (flashlight != null)
        {
            flashlight.enabled = isOn;
        }

        if (!improveVisibilityAgainstFog || !RenderSettings.fog)
            return;

        if (!fogStateCaptured)
            CaptureFogState();

        if (!fogStateCaptured)
            return;

        if (isOn)
        {
            RenderSettings.fogDensity = initialFogDensity * fogDensityMultiplierWhenOn;
        }
        else
        {
            RestoreFogState();
        }
    }

    private void CaptureFogState()
    {
        initialFogEnabled = RenderSettings.fog;
        initialFogDensity = RenderSettings.fogDensity;
        fogStateCaptured = true;
    }

    private void RestoreFogState()
    {
        if (!fogStateCaptured)
            return;

        RenderSettings.fog = initialFogEnabled;
        RenderSettings.fogDensity = initialFogDensity;
    }

    /// <summary>
    /// Turn the flashlight on.
    /// </summary>
    public void TurnOn()
    {
        if (!isOn) Toggle();
    }

    /// <summary>
    /// Turn the flashlight off.
    /// </summary>
    public void TurnOff()
    {
        if (isOn) Toggle();
    }
}
