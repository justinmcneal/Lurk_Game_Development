using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Settings Tabs UI Controller - Refactored for direct hierarchy navigation
/// Manages tab navigation between Display, Audio, and Controls pages.
/// Works with the new manual UI structure (no UI generator).
/// </summary>
public class SettingsTabsUI : MonoBehaviour
{
    [Header("Tab Buttons (Found in TabsPanel)")]
    [Tooltip("Assign from: SettingsPanel/TabsPanel/DisplayButton")]
    [SerializeField] private Button displayTabButton;
    [Tooltip("Assign from: SettingsPanel/TabsPanel/AudioButton")]
    [SerializeField] private Button audioTabButton;
    [Tooltip("Assign from: SettingsPanel/TabsPanel/ControlsButton")]
    [SerializeField] private Button controlsTabButton;

    [Header("Content Panels (Found in nested SettingsPanel)")]
    [Tooltip("Assign from: SettingsPanel/SettingsPanel/DisplayPanel")]
    [SerializeField] private GameObject displayPanel;
    [Tooltip("Assign from: SettingsPanel/SettingsPanel/AudioPanel")]
    [SerializeField] private GameObject audioPanel;
    [Tooltip("Assign from: SettingsPanel/SettingsPanel/ControlsPanel")]
    [SerializeField] private GameObject controlsPanel;

    [Header("Tab Button Styling")]
    [SerializeField] private Color activeTabColor = Color.clear; // Transparent background
    [SerializeField] private Color inactiveTabColor = Color.clear; // Transparent background
    [SerializeField] private Color activeTextColor = new Color(1f, 0.267f, 0.267f, 1f); // #FF4444
    [SerializeField] private Color inactiveTextColor = new Color(0.545f, 0.2f, 0.2f, 1f); // #8B3333

    public enum SettingsTab
    {
        Display,
        Audio,
        Controls
    }

    private SettingsTab currentTab = SettingsTab.Display;

    private void Start()
    {
        // Initialize references if needed
        ValidateReferences();

        // Wire tab buttons
        displayTabButton?.onClick.AddListener(() => SwitchTab(SettingsTab.Display));
        audioTabButton?.onClick.AddListener(() => SwitchTab(SettingsTab.Audio));
        controlsTabButton?.onClick.AddListener(() => SwitchTab(SettingsTab.Controls));

        // Default to Display tab
        SwitchTab(SettingsTab.Display);
    }

    private void ValidateReferences()
    {
        // Validate button references
        if (displayTabButton == null)
            Debug.LogWarning("[SettingsTabsUI] DisplayButton not assigned!");
        if (audioTabButton == null)
            Debug.LogWarning("[SettingsTabsUI] AudioButton not assigned!");
        if (controlsTabButton == null)
            Debug.LogWarning("[SettingsTabsUI] ControlsButton not assigned!");

        // Validate panel references
        if (displayPanel == null)
            Debug.LogWarning("[SettingsTabsUI] DisplayPanel not assigned!");
        if (audioPanel == null)
            Debug.LogWarning("[SettingsTabsUI] AudioPanel not assigned!");
        if (controlsPanel == null)
            Debug.LogWarning("[SettingsTabsUI] ControlsPanel not assigned!");

    }

    private void OnDestroy()
    {
        displayTabButton?.onClick.RemoveAllListeners();
        audioTabButton?.onClick.RemoveAllListeners();
        controlsTabButton?.onClick.RemoveAllListeners();
    }

    #region Tab Switching

    public void SwitchTab(SettingsTab tab)
    {
        currentTab = tab;

        // Show/hide content panels
        if (displayPanel != null)
            displayPanel.SetActive(tab == SettingsTab.Display);
        
        if (audioPanel != null)
            audioPanel.SetActive(tab == SettingsTab.Audio);
        
        if (controlsPanel != null)
            controlsPanel.SetActive(tab == SettingsTab.Controls);

        // Update tab button styling
        UpdateTabButtonStyle(displayTabButton, tab == SettingsTab.Display);
        UpdateTabButtonStyle(audioTabButton, tab == SettingsTab.Audio);
        UpdateTabButtonStyle(controlsTabButton, tab == SettingsTab.Controls);
    }

    private void UpdateTabButtonStyle(Button button, bool isActive)
    {
        if (button == null) return;

        // Update button background color
        var colors = button.colors;
        
        if (isActive)
        {
            // Active tab: stays in "hovered" appearance
            Color hoverColor = new Color(1f, 1f, 1f, 0.1f); // Light hover effect
            colors.normalColor = hoverColor;
            colors.highlightedColor = hoverColor;
            colors.pressedColor = hoverColor;
            colors.selectedColor = hoverColor;
        }
        else
        {
            // Inactive tabs: normal with hover effect
            colors.normalColor = inactiveTabColor;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.05f); // Subtle hover
            colors.pressedColor = new Color(1f, 1f, 1f, 0.08f);
            colors.selectedColor = inactiveTabColor;
        }
        
        button.colors = colors;

        // Update button text color
        var text = button.GetComponentInChildren<TextMeshProUGUI>();
        if (text != null)
        {
            text.color = isActive ? activeTextColor : inactiveTextColor;
        }
    }

    #endregion

    #region Public Methods

    /// <summary>
    /// Switch to a specific settings tab.
    /// </summary>
    public void ShowTab(SettingsTab tab)
    {
        SwitchTab(tab);
    }

    /// <summary>
    /// Get the current active tab.
    /// </summary>
    public SettingsTab CurrentTab => currentTab;

    #endregion
}
