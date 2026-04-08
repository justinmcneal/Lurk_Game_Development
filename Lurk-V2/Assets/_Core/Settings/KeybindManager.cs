using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using System.Collections.Generic;

/// <summary>
/// PHASE S5a: Keybind Manager
/// Stores and manages all keybindings with save/load to PlayerPrefs.
/// Works alongside Unity's Input System for rebinding.
/// </summary>
public class KeybindManager : MonoBehaviour
{
    public static KeybindManager Instance { get; private set; }

    [Header("Input Action Asset")]
    [SerializeField] private InputActionAsset inputActions;

    // Dictionary of action name -> current binding path
    private Dictionary<string, string> bindings = new Dictionary<string, string>();

    // Default bindings (restored on reset)
    private Dictionary<string, string> defaultBindings = new Dictionary<string, string>();

    // PlayerPrefs key prefix
    private const string KEY_PREFIX = "Keybind_";

    // Bump this number whenever you change default bindings to force a reset
    private const int BINDINGS_VERSION = 5;
    private const string VERSION_KEY = "Keybind_Version";

    #region Keybind Definitions
    // Movement keys
    public static readonly string ACTION_FORWARD = "Forward";
    public static readonly string ACTION_BACKWARD = "Backward";
    public static readonly string ACTION_LEFT = "Left";
    public static readonly string ACTION_RIGHT = "Right";
    public static readonly string ACTION_JUMP = "Jump";
    public static readonly string ACTION_SPRINT = "Sprint";
    public static readonly string ACTION_CROUCH = "Crouch";

    // Interaction keys
    public static readonly string ACTION_ATTACK  = "Attack";    // Left Mouse Button
    public static readonly string ACTION_SECONDARY = "Secondary"; // Right Mouse Button — use held item
    public static readonly string ACTION_EQUIP   = "Interact";            // E — pick up / interact / collect
    public static readonly string ACTION_THROW   = "Throw";
    public static readonly string ACTION_BACKPACK = "Backpack";
    public static readonly string ACTION_PICKUP  = "StoreToBackpack";    // F — store looked-at item directly into backpack
    #endregion

    public event System.Action<string> OnKeybindChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        InitializeDefaultBindings();
        LoadBindings();
    }

    #region Initialize

    private void InitializeDefaultBindings()
    {
        // Movement defaults (keyboard)
        defaultBindings[ACTION_FORWARD] = "<Keyboard>/w";
        defaultBindings[ACTION_BACKWARD] = "<Keyboard>/s";
        defaultBindings[ACTION_LEFT] = "<Keyboard>/a";
        defaultBindings[ACTION_RIGHT] = "<Keyboard>/d";
        defaultBindings[ACTION_JUMP] = "<Keyboard>/space";
        defaultBindings[ACTION_SPRINT] = "<Keyboard>/leftShift";
        defaultBindings[ACTION_CROUCH] = "<Keyboard>/leftCtrl";

        // Interaction defaults
        defaultBindings[ACTION_ATTACK]  = "<Mouse>/leftButton";
        defaultBindings[ACTION_SECONDARY] = "<Mouse>/rightButton";
        defaultBindings[ACTION_EQUIP]   = "<Keyboard>/e";
        defaultBindings[ACTION_THROW]   = "<Keyboard>/g";
        defaultBindings[ACTION_BACKPACK]= "<Keyboard>/b";
        defaultBindings[ACTION_PICKUP]  = "<Keyboard>/f";

        Debug.Log("[KeybindManager] Default bindings initialized.");
    }

    #endregion

    #region Save/Load

    private void LoadBindings()
    {
        // Check if saved bindings are from an older version — if so, wipe and use new defaults
        int savedVersion = PlayerPrefs.GetInt(VERSION_KEY, 0);
        if (savedVersion < BINDINGS_VERSION)
        {
            Debug.Log($"[KeybindManager] Bindings version changed ({savedVersion} -> {BINDINGS_VERSION}). Resetting to new defaults.");
            foreach (var kvp in defaultBindings)
            {
                PlayerPrefs.DeleteKey(KEY_PREFIX + kvp.Key);
            }
            PlayerPrefs.SetInt(VERSION_KEY, BINDINGS_VERSION);
            PlayerPrefs.Save();
        }

        bindings.Clear();

        foreach (var kvp in defaultBindings)
        {
            string saved = PlayerPrefs.GetString(KEY_PREFIX + kvp.Key, kvp.Value);
            bindings[kvp.Key] = saved;
            Debug.Log($"[KeybindManager] Loaded: {kvp.Key} = {saved}");
        }

        Debug.Log("[KeybindManager] Bindings loaded from PlayerPrefs.");
    }

    public void SaveBindings()
    {
        foreach (var kvp in bindings)
        {
            PlayerPrefs.SetString(KEY_PREFIX + kvp.Key, kvp.Value);
        }
        PlayerPrefs.Save();
        Debug.Log("[KeybindManager] Bindings saved to PlayerPrefs.");
    }

    #endregion

    #region Get/Set Bindings

    /// <summary>
    /// Get the current binding path for an action.
    /// </summary>
    public string GetBinding(string actionName)
    {
        if (bindings.TryGetValue(actionName, out string path))
        {
            return path;
        }
        return null;
    }

    /// <summary>
    /// Get the display name for a keybind (e.g., "W" instead of "<Keyboard>/w")
    /// </summary>
    public string GetBindingDisplayName(string actionName)
    {
        string path = GetBinding(actionName);
        if (string.IsNullOrEmpty(path)) return "None";

        // Parse the path to get a readable name
        // e.g., "<Keyboard>/w" -> "W", "<Keyboard>/leftShift" -> "Left Shift"
        return GetReadableName(path);
    }

    /// <summary>
    /// Set a new binding for an action.
    /// </summary>
    public void SetBinding(string actionName, string newPath)
    {
        if (!bindings.ContainsKey(actionName))
        {
            Debug.LogWarning($"[KeybindManager] Unknown action: {actionName}");
            return;
        }

        bindings[actionName] = newPath;
        PlayerPrefs.SetString(KEY_PREFIX + actionName, newPath);
        PlayerPrefs.Save();

        OnKeybindChanged?.Invoke(actionName);
        Debug.Log($"[KeybindManager] {actionName} bound to {newPath}");
    }

    /// <summary>
    /// Check if a key is pressed for a specific action.
    /// </summary>
    public bool IsPressed(string actionName)
    {
        string path = GetBinding(actionName);
        if (string.IsNullOrEmpty(path)) return false;

        // Use InputSystem to check if the key at path is pressed
        var control = InputSystem.FindControl(path);
        if (control is ButtonControl button)
        {
            return button.isPressed;
        }

        return false;
    }

    /// <summary>
    /// Check if a key was pressed this frame for a specific action.
    /// </summary>
    public bool WasPressedThisFrame(string actionName)
    {
        string path = GetBinding(actionName);
        if (string.IsNullOrEmpty(path)) return false;

        var control = InputSystem.FindControl(path);
        if (control is ButtonControl button)
        {
            return button.wasPressedThisFrame;
        }

        return false;
    }

    #endregion

    #region Utility

    private string GetReadableName(string path)
    {
        if (string.IsNullOrEmpty(path)) return "None";

        // Remove device prefix: "<Keyboard>/leftShift" -> "leftShift"
        int slashIndex = path.LastIndexOf('/');
        string keyName = slashIndex >= 0 ? path.Substring(slashIndex + 1) : path;

        // Format common key names
        return keyName switch
        {
            "space" => "Space",
            "leftShift" => "Left Shift",
            "rightShift" => "Right Shift",
            "leftCtrl" => "Left Ctrl",
            "rightCtrl" => "Right Ctrl",
            "leftAlt" => "Left Alt",
            "rightAlt" => "Right Alt",
            "tab" => "Tab",
            "escape" => "Esc",
            "enter" => "Enter",
            "backspace" => "Backspace",
            _ => keyName.Length == 1 ? keyName.ToUpper() : CapitalizeFirst(keyName)
        };
    }

    private string CapitalizeFirst(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return char.ToUpper(text[0]) + text.Substring(1);
    }

    #endregion

    #region Reset

    public void ResetToDefaults()
    {
        foreach (var kvp in defaultBindings)
        {
            bindings[kvp.Key] = kvp.Value;
            PlayerPrefs.SetString(KEY_PREFIX + kvp.Key, kvp.Value);
        }
        PlayerPrefs.Save();

        Debug.Log("[KeybindManager] All keybinds reset to defaults.");

        // Notify all listeners
        foreach (var actionName in bindings.Keys)
        {
            OnKeybindChanged?.Invoke(actionName);
        }
    }

    /// <summary>
    /// Reset a single keybind to its default.
    /// </summary>
    public void ResetBinding(string actionName)
    {
        if (defaultBindings.TryGetValue(actionName, out string defaultPath))
        {
            SetBinding(actionName, defaultPath);
        }
    }

    #endregion

    #region Rebinding

    /// <summary>
    /// Check if a binding path is already used by another action.
    /// </summary>
    public string GetConflictingAction(string actionName, string newPath)
    {
        foreach (var kvp in bindings)
        {
            if (kvp.Key != actionName && kvp.Value == newPath)
            {
                return kvp.Key;
            }
        }
        return null;
    }

    /// <summary>
    /// Get the InputControl path from a raw keyboard key.
    /// </summary>
    public static string KeyToPath(Key key)
    {
        return $"<Keyboard>/{key.ToString().ToLower()}";
    }

    #endregion
}
