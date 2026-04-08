using UnityEngine;

/// <summary>
/// PHASE S1b: Game Settings Bootstrap
/// Ensures SettingsManager and KeybindManager exist in the scene.
/// Place in any scene or use [RuntimeInitializeOnLoadMethod] for auto-creation.
/// </summary>
public class GameSettingsBootstrap : MonoBehaviour
{
    [Header("Auto-Create Managers")]
    [SerializeField] private bool createSettingsManager = true;
    [SerializeField] private bool createKeybindManager = true;

    private void Awake()
    {
        EnsureManagersExist();
    }

    private void EnsureManagersExist()
    {
        // Create SettingsManager if missing
        if (createSettingsManager && SettingsManager.Instance == null)
        {
            GameObject settingsObj = new GameObject("SettingsManager");
            settingsObj.AddComponent<SettingsManager>();
            Debug.Log("[Bootstrap] Created SettingsManager");
        }

        // Create KeybindManager if missing
        if (createKeybindManager && KeybindManager.Instance == null)
        {
            GameObject keybindObj = new GameObject("KeybindManager");
            keybindObj.AddComponent<KeybindManager>();
            Debug.Log("[Bootstrap] Created KeybindManager");
        }
    }

    /// <summary>
    /// Auto-create managers before any scene loads.
    /// SettingsManager will auto-load the AudioMixer from Resources/GlobalAudioMixer
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoCreateManagers()
    {
        // Only auto-create if no existing instances
        if (SettingsManager.Instance == null)
        {
            GameObject settingsObj = new GameObject("SettingsManager");
            settingsObj.AddComponent<SettingsManager>();
            Debug.Log("[Bootstrap] Auto-created SettingsManager with AudioMixer from Resources");
        }

        if (KeybindManager.Instance == null)
        {
            GameObject keybindObj = new GameObject("KeybindManager");
            keybindObj.AddComponent<KeybindManager>();
            Debug.Log("[Bootstrap] Auto-created KeybindManager");
        }
    }
}
