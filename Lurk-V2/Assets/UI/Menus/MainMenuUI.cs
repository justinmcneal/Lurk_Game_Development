using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.Audio;
using TMPro;

/// <summary>
/// Main Menu with New Game, Continue, Settings, Credits, Quit buttons.
/// Includes hover effects and panel switching.
/// </summary>
public class MainMenuUI : MonoBehaviour
{
    [Header("Main Menu Buttons")]
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button tutorialButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button creditsButton;
    [SerializeField] private Button shopButton;
    [SerializeField] private Button quitButton;

    [Header("Panels")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject creditsPanel;

    [Header("Settings Panel Buttons")]
    [SerializeField] private Button settingsBackButton;

    [Header("Credits Panel Buttons")]
    [SerializeField] private Button creditsBackButton;

    [Header("Scene")]
    [SerializeField] private string gameSceneName = "PlayerScene";
    [SerializeField] private string tutorialSceneName = "TutorialScene";
    [SerializeField] private string shopSceneName = "ShopScene";

    [Header("Audio")]
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioClip menuMusic;
    [SerializeField] private AudioMixerGroup musicMixerGroup; // Assign Master or Background group

    [Header("Continue State")]
    [SerializeField] private TextMeshProUGUI continueButtonText;

    [Header("Auth")]
    [SerializeField] private Button logoutButton;
    [SerializeField] private string loginSceneName = "LoginScene";

    private void Start()
    {
        // Show cursor
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Wire main menu buttons
        newGameButton?.onClick.AddListener(OnNewGameClicked);
        continueButton?.onClick.AddListener(OnContinueClicked);
        tutorialButton?.onClick.AddListener(OnTutorialClicked);
        settingsButton?.onClick.AddListener(OnSettingsClicked);
        creditsButton?.onClick.AddListener(OnCreditsClicked);
        shopButton?.onClick.AddListener(OnShopClicked);
        quitButton?.onClick.AddListener(OnQuitClicked);

        // Wire panel back buttons
        settingsBackButton?.onClick.AddListener(OnBackToMainMenu);
        creditsBackButton?.onClick.AddListener(OnBackToMainMenu);

        // Wire logout button
        logoutButton?.onClick.AddListener(OnLogoutClicked);

        // Check if save exists
        UpdateContinueButton();

        // Show main menu panel
        ShowMainMenu();

        // Play music
        PlayMenuMusic();
    }

    private void UpdateContinueButton()
    {
        bool hasSave = GameSaveState.HasSave();

        if (continueButton != null)
        {
            continueButton.interactable = hasSave;

            // Dim the text if no save
            if (continueButtonText != null)
            {
                continueButtonText.color = hasSave 
                    ? Color.white 
                    : new Color(0.5f, 0.5f, 0.5f, 0.5f);
            }
        }
    }

    #region Button Handlers

    public void OnNewGameClicked()
    {
        // Start a fresh run without deleting the existing continue save
        // until the player explicitly chooses to overwrite it via Save & Quit.
        GameSaveState.SetLaunchModeNewGame();

        Debug.Log("[MENU] Starting New Game");
        SceneManager.LoadScene(gameSceneName);
    }

    public void OnContinueClicked()
    {
        if (GameSaveState.HasSave())
        {
            GameSaveState.SetLaunchModeContinue();
            Debug.Log("[MENU] Continuing Game");
            SceneManager.LoadScene(GameSaveState.GetSavedScene(gameSceneName));
        }
    }

    public void OnTutorialClicked()
    {
        // Tutorial should not use runtime continue saves.
        GameSaveState.ClearSave();
        GameSaveState.SetLaunchModeTutorial();
        Debug.Log("[MENU] Loading Tutorial");
        SceneManager.LoadScene(tutorialSceneName);
    }

    public void OnSettingsClicked()
    {
        ShowSettingsPanel();
    }

    public void OnCreditsClicked()
    {
        ShowCreditsPanel();
    }

    public void OnQuitClicked()
    {
        Debug.Log("[MENU] Quitting Game");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void OnShopClicked()
    {
        Debug.Log("[MENU] Opening Shop");
        SceneManager.LoadScene(shopSceneName);
    }

    public void OnBackToMainMenu()
    {
        ShowMainMenu();
    }

    public void OnLogoutClicked()
    {
        Debug.Log("[MENU] Logging out...");
        
        // Disable button during logout to prevent double-clicks
        if (logoutButton != null) 
            logoutButton.interactable = false;
        
        // Call backend logout (clears tokens on server and locally)
        AuthService.Instance.Logout(success =>
        {
            // Also clear offline auth state
            AuthManager.Logout();
            
            Debug.Log($"[MENU] Logout completed. Success: {success}");
            
            // Return to login screen regardless of backend response
            SceneManager.LoadScene(loginSceneName);
        });
    }

    #endregion

    #region Panel Management

    private void ShowMainMenu()
    {
        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(true);
        
        if (settingsPanel != null)
            settingsPanel.SetActive(false);
        
        if (creditsPanel != null)
            creditsPanel.SetActive(false);
    }

    private void ShowSettingsPanel()
    {
        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(false);
        
        if (settingsPanel != null)
            settingsPanel.SetActive(true);
        
        if (creditsPanel != null)
            creditsPanel.SetActive(false);
    }

    private void ShowCreditsPanel()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(true);
    }

    #endregion

    #region Audio

    private void PlayMenuMusic()
    {
        if (musicSource != null && menuMusic != null)
        {
            // Route to mixer group
            if (musicMixerGroup != null)
            {
                musicSource.outputAudioMixerGroup = musicMixerGroup;
            }
            
            musicSource.clip = menuMusic;
            musicSource.loop = true;
            musicSource.Play();
        }
    }

    #endregion

    private void OnDestroy()
    {
        newGameButton?.onClick.RemoveAllListeners();
        continueButton?.onClick.RemoveAllListeners();
        tutorialButton?.onClick.RemoveAllListeners();
        settingsButton?.onClick.RemoveAllListeners();
        creditsButton?.onClick.RemoveAllListeners();
        quitButton?.onClick.RemoveAllListeners();
        settingsBackButton?.onClick.RemoveAllListeners();
        creditsBackButton?.onClick.RemoveAllListeners();
        logoutButton?.onClick.RemoveAllListeners();
    }
}
