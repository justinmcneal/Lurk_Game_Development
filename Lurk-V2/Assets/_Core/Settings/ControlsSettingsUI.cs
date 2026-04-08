using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// PHASE S4: Controls Settings Page UI
/// Contains sensitivity slider, tab switching between Movement/Interaction panels, and keybind entries.
/// Loads and updates InputActionAsset keybindings.
/// </summary>
public class ControlsSettingsUI : MonoBehaviour
{
    [Header("Input System")]
    [Tooltip("Assign InputSystem_Actions.inputactions from Assets root")]
    [SerializeField] private InputActionAsset inputActions;

    [Header("Tab Switching")]
    [Tooltip("TabBarPanel/MovementButton")]
    [SerializeField] private Button movementButton;
    [Tooltip("TabBarPanel/InteractionButton")]
    [SerializeField] private Button interactionButton;
    [Tooltip("MovementPanel - shows movement keybinds")]
    [SerializeField] private GameObject movementPanel;
    [Tooltip("InteractionPanel - shows interaction keybinds")]
    [SerializeField] private GameObject interactionPanel;

    [Header("Button Styling")]
    [SerializeField] private Color normalColor = new Color(0.2f, 0.2f, 0.2f, 1f);
    [SerializeField] private Color hoverColor = new Color(0.3f, 0.3f, 0.3f, 1f);

    [Header("Sensitivity")]
    [SerializeField] private Slider sensitivitySlider;
    [SerializeField] private TextMeshProUGUI sensitivityValueText;

    [Header("Movement Keybinds")]
    [SerializeField] private TMP_InputField forwardKeybind;
    [SerializeField] private TMP_InputField backwardKeybind;
    [SerializeField] private TMP_InputField leftKeybind;
    [SerializeField] private TMP_InputField rightKeybind;
    [SerializeField] private TMP_InputField jumpKeybind;
    [SerializeField] private TMP_InputField sprintKeybind;
    [SerializeField] private TMP_InputField crouchKeybind;

    [Header("Interaction Keybinds")]
    [SerializeField] private TMP_InputField storeToBackpackKeybind;
    [SerializeField] private TMP_InputField throwKeybind;
    [SerializeField] private TMP_InputField backpackKeybind;
    [SerializeField] private TMP_InputField pickupKeybind;
    [SerializeField] private TMP_InputField interactKeybind;

    [Header("Reset Button")]
    [SerializeField] private Button resetControlsButton;

    [Header("Warning UI")]
    [Tooltip("Panel that shows binding conflict warning")]
    [SerializeField] private GameObject warningPanel;
    [Tooltip("Text showing which action the key is already bound to")]
    [SerializeField] private TextMeshProUGUI warningText;
    [Tooltip("Button to confirm rebinding (removes old binding)")]
    [SerializeField] private Button confirmRebindButton;
    [Tooltip("Button to cancel rebinding")]
    [SerializeField] private Button cancelRebindButton;

    private enum ControlsTab { Movement, Interaction }
    private ControlsTab currentTab = ControlsTab.Movement;

    // Temporary storage for pending rebind
    private string pendingActionName;
    private string pendingCompositePart;
    private int pendingBindingIndex;
    private int pendingTargetBindingIndex;
    private string pendingNewPath;
    private TMP_InputField pendingInputField;

    private void Awake()
    {
        // Load saved binding overrides from PlayerPrefs
        LoadBindingOverrides();
    }

    private void OnEnable()
    {
        InitializeSensitivitySlider();
        LoadCurrentSettings();

        // Subscribe to tab buttons
        movementButton?.onClick.AddListener(() => SwitchTab(ControlsTab.Movement));
        interactionButton?.onClick.AddListener(() => SwitchTab(ControlsTab.Interaction));

        // Subscribe to sensitivity changes
        sensitivitySlider?.onValueChanged.AddListener(OnSensitivityChanged);

        // Subscribe to reset button
        resetControlsButton?.onClick.AddListener(ResetToDefaults);

        // Subscribe to warning panel buttons
        confirmRebindButton?.onClick.AddListener(ConfirmRebind);
        cancelRebindButton?.onClick.AddListener(CancelRebind);

        // Hide warning panel initially
        if (warningPanel != null)
            warningPanel.SetActive(false);

        // Initialize tab state
        SwitchTab(ControlsTab.Movement);

        // Subscribe to SettingsManager to update PlayerController
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.OnControlsSettingsChanged += OnControlsSettingsApplied;
        }
    }

    private void OnDisable()
    {
        // Unsubscribe tab buttons
        movementButton?.onClick.RemoveAllListeners();
        interactionButton?.onClick.RemoveAllListeners();

        sensitivitySlider?.onValueChanged.RemoveListener(OnSensitivityChanged);
        resetControlsButton?.onClick.RemoveListener(ResetToDefaults);
        confirmRebindButton?.onClick.RemoveListener(ConfirmRebind);
        cancelRebindButton?.onClick.RemoveListener(CancelRebind);

        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.OnControlsSettingsChanged -= OnControlsSettingsApplied;
        }
    }

    #region Tab Switching

    private void SwitchTab(ControlsTab tab)
    {
        currentTab = tab;

        // Show/hide panels
        if (movementPanel != null)
            movementPanel.SetActive(tab == ControlsTab.Movement);
        if (interactionPanel != null)
            interactionPanel.SetActive(tab == ControlsTab.Interaction);

        // Update button styles - active tab looks hovered
        UpdateTabButtonStyle(movementButton, tab == ControlsTab.Movement);
        UpdateTabButtonStyle(interactionButton, tab == ControlsTab.Interaction);
    }

    private void UpdateTabButtonStyle(Button button, bool isActive)
    {
        if (button == null) return;

        ColorBlock colors = button.colors;
        if (isActive)
        {
            // Active tab stays in hover color and remains hoverable
            colors.normalColor = hoverColor;
            colors.highlightedColor = hoverColor;
            colors.selectedColor = hoverColor;
        }
        else
        {
            // Inactive tab uses normal appearance
            colors.normalColor = normalColor;
            colors.highlightedColor = hoverColor;
            colors.selectedColor = normalColor;
        }
        button.colors = colors;
    }

    #endregion

    #region Initialize

    private void InitializeSensitivitySlider()
    {
        if (sensitivitySlider == null) return;

        // Force 1-100 range regardless of Inspector values
        sensitivitySlider.minValue = 1f;
        sensitivitySlider.maxValue = 100f;
        sensitivitySlider.wholeNumbers = true;

        // Force clamp current value to new range
        if (sensitivitySlider.value > 100f)
        {
            sensitivitySlider.value = 100f;
            SettingsManager.Instance?.SetSensitivity(100f);
        }
        else if (sensitivitySlider.value < 1f)
        {
            sensitivitySlider.value = 50f;
            SettingsManager.Instance?.SetSensitivity(50f);
        }
    }

    #endregion

    #region Load Settings

    private void LoadCurrentSettings()
    {
        if (SettingsManager.Instance == null)
        {
            Debug.LogWarning("[ControlsSettingsUI] SettingsManager not found!");
            return;
        }

        // Sensitivity
        if (sensitivitySlider != null)
        {
            sensitivitySlider.SetValueWithoutNotify(SettingsManager.Instance.Sensitivity);
        }
        UpdateSensitivityText(SettingsManager.Instance.Sensitivity);

        // Load keybinds from KeybindManager
        LoadKeybinds();
    }

    private void LoadKeybinds()
    {
        if (inputActions == null)
        {
            Debug.LogWarning("[ControlsSettingsUI] InputActionAsset not assigned! Assign InputSystem_Actions.inputactions in Inspector.");
            return;
        }

        // Load bindings from InputActionAsset
        // Movement - Handle "Move" as 2D Vector Composite with Up/Down/Left/Right parts
        SetInputFieldFromComposite(forwardKeybind, "Player/Move", "up");
        SetInputFieldFromComposite(backwardKeybind, "Player/Move", "down");
        SetInputFieldFromComposite(leftKeybind, "Player/Move", "left");
        SetInputFieldFromComposite(rightKeybind, "Player/Move", "right");
        
        // Other actions
        SetInputFieldFromAction(jumpKeybind, "Player/Jump", 0);
        SetInputFieldFromAction(sprintKeybind, "Player/Sprint", 0);
        SetInputFieldFromAction(crouchKeybind, "Player/Crouch", 0);

        // Interaction - Use "Interact" action, and map others to available actions
        SetInputFieldFromAction(storeToBackpackKeybind, "Player/StoreToBackpack", 0);
        SetInputFieldFromAction(throwKeybind, "Player/Throw", 0);
        SetInputFieldFromAction(backpackKeybind, "Player/Backpack", 0);
        SetInputFieldFromAction(pickupKeybind, "Player/StoreToBackpack", 0);
        SetInputFieldFromAction(interactKeybind, "Player/Interact", 0);

        // Make input fields read-only and setup click listeners for rebinding
        SetupRebindListener(forwardKeybind, "Player/Move", "up");
        SetupRebindListener(backwardKeybind, "Player/Move", "down");
        SetupRebindListener(leftKeybind, "Player/Move", "left");
        SetupRebindListener(rightKeybind, "Player/Move", "right");
        SetupRebindListener(jumpKeybind, "Player/Jump", null, 0);
        SetupRebindListener(sprintKeybind, "Player/Sprint", null, 0);
        SetupRebindListener(crouchKeybind, "Player/Crouch", null, 0);
        SetupRebindListener(storeToBackpackKeybind, "Player/StoreToBackpack", null, 0);
        SetupRebindListener(throwKeybind, "Player/Throw", null, 0);
        SetupRebindListener(backpackKeybind, "Player/Backpack", null, 0);
        SetupRebindListener(pickupKeybind, "Player/StoreToBackpack", null, 0);
        SetupRebindListener(interactKeybind, "Player/Interact", null, 0);
    }

    private void SetInputFieldFromComposite(TMP_InputField inputField, string actionName, string compositePart)
    {
        if (inputField == null) return;

        var action = inputActions.FindAction(actionName);
        if (action == null)
        {
            inputField.text = "Not Found";
            Debug.LogWarning($"[ControlsSettingsUI] Action '{actionName}' not found in InputActionAsset");
            return;
        }

        // Find the keyboard binding for the specified composite part (up/down/left/right)
        for (int i = 0; i < action.bindings.Count; i++)
        {
            var binding = action.bindings[i];
            if (binding.isPartOfComposite && binding.name.ToLower() == compositePart.ToLower())
            {
                // Check if it's a keyboard binding (not gamepad)
                if (binding.effectivePath.Contains("Keyboard"))
                {
                    inputField.text = InputControlPath.ToHumanReadableString(binding.effectivePath);
                    inputField.readOnly = true;
                    return;
                }
            }
        }

        inputField.text = "None";
        inputField.readOnly = true;
    }

    private void SetInputFieldFromAction(TMP_InputField inputField, string actionName, int bindingIndex)
    {
        if (inputField == null) return;

        var action = inputActions.FindAction(actionName);
        if (action == null)
        {
            inputField.text = "Not Found";
            Debug.LogWarning($"[ControlsSettingsUI] Action '{actionName}' not found in InputActionAsset");
            return;
        }

        // Find keyboard binding at specified index (skip gamepad bindings)
        int keyboardBindingCount = 0;
        for (int i = 0; i < action.bindings.Count; i++)
        {
            var binding = action.bindings[i];
            if (!binding.isComposite && !binding.isPartOfComposite && binding.effectivePath.Contains("Keyboard"))
            {
                if (keyboardBindingCount == bindingIndex)
                {
                    inputField.text = InputControlPath.ToHumanReadableString(binding.effectivePath);
                    inputField.readOnly = true;
                    return;
                }
                keyboardBindingCount++;
            }
        }

        inputField.text = "None";
        inputField.readOnly = true;
    }

    private void SetupRebindListener(TMP_InputField inputField, string actionName, string compositePart = null, int bindingIndex = 0)
    {
        if (inputField == null) return;

        // Add click listener to start rebinding
        inputField.onSelect.AddListener((text) => StartRebinding(inputField, actionName, compositePart, bindingIndex));
    }

    private void StartRebinding(TMP_InputField inputField, string actionName, string compositePart = null, int bindingIndex = 0)
    {
        if (inputActions == null) return;

        var action = inputActions.FindAction(actionName);
        if (action == null) return;

        // Find the correct binding index to rebind
        int targetBindingIndex = -1;

        if (compositePart != null)
        {
            // For composite bindings (Move action with up/down/left/right)
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (binding.isPartOfComposite && binding.name.ToLower() == compositePart.ToLower() && binding.effectivePath.Contains("Keyboard"))
                {
                    targetBindingIndex = i;
                    break;
                }
            }
        }
        else
        {
            // For simple actions (Jump, Sprint, etc.) - find keyboard binding at index
            int keyboardBindingCount = 0;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (!binding.isComposite && !binding.isPartOfComposite && binding.effectivePath.Contains("Keyboard"))
                {
                    if (keyboardBindingCount == bindingIndex)
                    {
                        targetBindingIndex = i;
                        break;
                    }
                    keyboardBindingCount++;
                }
            }
        }

        if (targetBindingIndex == -1)
        {
            Debug.LogWarning($"[ControlsSettingsUI] Could not find binding for {actionName} {compositePart}");
            return;
        }

        // Show waiting prompt
        inputField.text = "Press any key...";

        // Disable the action while rebinding
        action.Disable();

        // Start rebinding operation
        var rebindOperation = action.PerformInteractiveRebinding(targetBindingIndex)
            .WithControlsExcluding("Mouse")
            .OnMatchWaitForAnother(0.1f)
            .OnComplete(operation =>
            {
                // Rebind complete - check for conflicts
                string newPath = action.bindings[targetBindingIndex].effectivePath;
                var conflict = CheckBindingConflict(actionName, newPath, targetBindingIndex);

                if (conflict.hasConflict)
                {
                    // Store pending rebind data
                    pendingActionName = actionName;
                    pendingCompositePart = compositePart;
                    pendingBindingIndex = bindingIndex;
                    pendingTargetBindingIndex = targetBindingIndex;
                    pendingNewPath = newPath;
                    pendingInputField = inputField;

                    // Show warning panel
                    ShowBindingConflictWarning(conflict.conflictActionName, InputControlPath.ToHumanReadableString(newPath));

                    // Revert the binding temporarily
                    action.RemoveBindingOverride(targetBindingIndex);
                    inputField.text = InputControlPath.ToHumanReadableString(action.bindings[targetBindingIndex].effectivePath);
                }
                else
                {
                    // No conflict - apply binding
                    inputField.text = InputControlPath.ToHumanReadableString(newPath);
                    SaveBindingOverride(action);
                    Debug.Log($"[ControlsSettingsUI] Rebound {actionName} to {newPath}");
                }

                action.Enable();
                operation.Dispose();
            })
            .OnCancel(operation =>
            {
                // Rebind cancelled
                inputField.text = InputControlPath.ToHumanReadableString(action.bindings[targetBindingIndex].effectivePath);
                action.Enable();
                operation.Dispose();
            });

        rebindOperation.Start();
    }

    private (bool hasConflict, string conflictActionName) CheckBindingConflict(string currentActionName, string newPath, int excludeBindingIndex)
    {
        if (inputActions == null)
            return (false, null);

        foreach (var map in inputActions.actionMaps)
        {
            foreach (var action in map.actions)
            {
                string fullActionName = $"{map.name}/{action.name}";

                // Skip the current action being rebound
                if (fullActionName == currentActionName)
                    continue;

                // Check all bindings in this action
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    var binding = action.bindings[i];
                    
                    // Only check keyboard bindings, skip composite headers
                    if (!binding.isComposite && binding.effectivePath == newPath)
                    {
                        // Found conflict
                        string readableName = action.name;
                        if (binding.isPartOfComposite)
                        {
                            readableName += $" ({binding.name})";
                        }
                        return (true, readableName);
                    }
                }
            }
        }

        return (false, null);
    }

    private void ShowBindingConflictWarning(string conflictingAction, string keyName)
    {
        if (warningPanel == null)
        {
            Debug.LogWarning("[ControlsSettingsUI] Warning panel not assigned! Cannot show conflict warning.");
            // Auto-confirm if no warning UI
            ConfirmRebind();
            return;
        }

        warningPanel.SetActive(true);

        if (warningText != null)
        {
            warningText.text = $"The key '{keyName}' is already bound to '{conflictingAction}'.\n\nDo you want to reassign it?";
        }
    }

    private void ConfirmRebind()
    {
        if (warningPanel != null)
            warningPanel.SetActive(false);

        if (inputActions == null || pendingActionName == null)
            return;

        var action = inputActions.FindAction(pendingActionName);
        if (action == null)
            return;

        // Remove the conflicting binding from other action
        RemoveConflictingBinding(pendingNewPath, pendingActionName);

        // Apply the new binding
        action.ApplyBindingOverride(pendingTargetBindingIndex, pendingNewPath);

        // Update UI
        if (pendingInputField != null)
        {
            pendingInputField.text = InputControlPath.ToHumanReadableString(pendingNewPath);
        }

        // Save
        SaveBindingOverride(action);

        Debug.Log($"[ControlsSettingsUI] Confirmed rebind: {pendingActionName} to {pendingNewPath}");

        // Clear pending data
        ClearPendingRebind();

        // Reload all keybinds to reflect changes
        LoadKeybinds();
    }

    private void CancelRebind()
    {
        if (warningPanel != null)
            warningPanel.SetActive(false);

        Debug.Log("[ControlsSettingsUI] Cancelled rebind");

        // Clear pending data
        ClearPendingRebind();
    }

    private void RemoveConflictingBinding(string path, string excludeActionName)
    {
        if (inputActions == null)
            return;

        foreach (var map in inputActions.actionMaps)
        {
            foreach (var action in map.actions)
            {
                string fullActionName = $"{map.name}/{action.name}";

                // Skip the action being rebound
                if (fullActionName == excludeActionName)
                    continue;

                // Find and remove conflicting binding
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    var binding = action.bindings[i];
                    if (!binding.isComposite && binding.effectivePath == path)
                    {
                        // Remove this binding override
                        action.RemoveBindingOverride(i);
                        SaveBindingOverride(action);
                        Debug.Log($"[ControlsSettingsUI] Removed conflicting binding from {action.name}");
                        return;
                    }
                }
            }
        }
    }

    private void ClearPendingRebind()
    {
        pendingActionName = null;
        pendingCompositePart = null;
        pendingBindingIndex = 0;
        pendingTargetBindingIndex = 0;
        pendingNewPath = null;
        pendingInputField = null;
    }

    private void SaveBindingOverride(InputAction action)
    {
        // Save binding overrides to PlayerPrefs for persistence
        for (int i = 0; i < action.bindings.Count; i++)
        {
            string key = $"InputBinding_{action.actionMap.name}_{action.name}_{i}";
            PlayerPrefs.SetString(key, action.bindings[i].overridePath ?? action.bindings[i].path);
        }
        PlayerPrefs.Save();
    }

    private void LoadBindingOverrides()
    {
        if (inputActions == null)
        {
            Debug.LogWarning("[ControlsSettingsUI] InputActionAsset not assigned!");
            return;
        }

        // Load saved binding overrides from PlayerPrefs
        foreach (var map in inputActions.actionMaps)
        {
            foreach (var action in map.actions)
            {
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    string key = $"InputBinding_{action.actionMap.name}_{action.name}_{i}";
                    if (PlayerPrefs.HasKey(key))
                    {
                        string overridePath = PlayerPrefs.GetString(key);
                        action.ApplyBindingOverride(i, overridePath);
                    }
                }
            }
        }

        Debug.Log("[ControlsSettingsUI] Loaded binding overrides from PlayerPrefs");
    }

    #endregion

    #region Sensitivity

    private void OnSensitivityChanged(float value)
    {
        SettingsManager.Instance?.SetSensitivity(value);
        UpdateSensitivityText(value);
    }

    private void UpdateSensitivityText(float value)
    {
        if (sensitivityValueText != null)
        {
            sensitivityValueText.text = $"{Mathf.RoundToInt(value)}%";
        }
    }

    private void OnControlsSettingsApplied()
    {
        // Find and update PlayerController sensitivity
        var playerController = FindFirstObjectByType<PlayerController>();
        if (playerController != null && SettingsManager.Instance != null)
        {
            playerController.mouseSensitivity = SettingsManager.Instance.Sensitivity;
            Debug.Log($"[ControlsSettings] PlayerController sensitivity updated to {SettingsManager.Instance.Sensitivity}");
        }
    }

    #endregion

    #region Reset

    public void ResetToDefaults()
    {
        // Reset sensitivity
        SettingsManager.Instance?.ResetControlsToDefaults();

        // Reset InputActionAsset bindings to defaults
        if (inputActions != null)
        {
            foreach (var map in inputActions.actionMaps)
            {
                foreach (var action in map.actions)
                {
                    action.RemoveAllBindingOverrides();
                    
                    // Clear PlayerPrefs
                    for (int i = 0; i < action.bindings.Count; i++)
                    {
                        string key = $"InputBinding_{action.actionMap.name}_{action.name}_{i}";
                        PlayerPrefs.DeleteKey(key);
                    }
                }
            }
            PlayerPrefs.Save();
            Debug.Log("[ControlsSettingsUI] Reset all keybinds to defaults");
        }

        // Reload UI
        LoadCurrentSettings();
    }

    #endregion
}
