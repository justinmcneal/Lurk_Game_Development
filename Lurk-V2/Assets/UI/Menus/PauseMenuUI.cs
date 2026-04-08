using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using TMPro;

public class PauseMenuUI : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject pauseMenuPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject pauseTitle;
    
    [Header("Buttons")]
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private Button saveAndQuitButton;
    [SerializeField] private Button quitWithoutSaveButton;
    [SerializeField] private Button settingsBackButton;

    [Header("Save Overwrite Dialog (Optional)")]
    [SerializeField] private GameObject saveOverwriteDialogPanel;
    [SerializeField] private Button confirmOverwriteSaveButton;
    [SerializeField] private Button cancelOverwriteSaveButton;
    [SerializeField] private TMP_Text saveOverwriteDialogText;
    
    [Header("Scene")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("Audio")]
    [SerializeField] private bool muteAudioListenerWhenPaused = false;
    [SerializeField] private bool pauseGameplaySourcesWhenPaused = true;
    [SerializeField] private bool pauseOnly3DSources = true;
    [SerializeField] private AudioSource[] gameplayAudioSources;
    [Header("Quit Behavior")]
    [SerializeField] private bool autoSaveOnApplicationQuit = true;

    public bool IsPaused { get; private set; }
    public event System.Action<bool> OnPauseStateChanged;
    private bool isInSettingsPanel;
    private readonly List<AudioSource> pausedSources = new List<AudioSource>();
    
    private void Start()
    {
        muteAudioListenerWhenPaused = false;
        GameSaveState.AllowAutoSaveOnQuit();

        if (resumeButton != null) resumeButton.onClick.AddListener(OnResumeClicked);
        if (settingsButton != null) settingsButton.onClick.AddListener(OnSettingsClicked);
        if (quitButton != null) quitButton.onClick.AddListener(OnQuitClicked);
        if (saveAndQuitButton != null) saveAndQuitButton.onClick.AddListener(OnSaveAndQuitClicked);
        if (quitWithoutSaveButton != null) quitWithoutSaveButton.onClick.AddListener(OnQuitWithoutSaveClicked);
        if (settingsBackButton != null) settingsBackButton.onClick.AddListener(OnSettingsBackClicked);
        if (confirmOverwriteSaveButton != null) confirmOverwriteSaveButton.onClick.AddListener(OnConfirmOverwriteSaveClicked);
        if (cancelOverwriteSaveButton != null) cancelOverwriteSaveButton.onClick.AddListener(OnCancelOverwriteSaveClicked);
        
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (saveOverwriteDialogPanel != null) saveOverwriteDialogPanel.SetActive(false);

    }
    
    private void Update()
    {
        if (Keyboard.current == null) return;
        if (!Keyboard.current.escapeKey.wasPressedThisFrame) return;

        if (saveOverwriteDialogPanel != null && saveOverwriteDialogPanel.activeSelf)
        {
            HideSaveOverwriteDialog();
            return;
        }

        if (isInSettingsPanel)
            OnSettingsBackClicked();
        else if (IsPaused)
            Resume();
        else
            Pause();
    }
    
    public void Pause()
    {
        IsPaused = true;
        Time.timeScale = 0f;
        if (muteAudioListenerWhenPaused)
            AudioListener.pause = true;
        else if (pauseGameplaySourcesWhenPaused)
            PauseGameplayAudioSources();
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(true);
        if (pauseTitle != null) pauseTitle.SetActive(true);
        SetButtonsVisible(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        BringPauseUIToFront();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        OnPauseStateChanged?.Invoke(true);
    }
    
    public void Resume()
    {
        IsPaused = false;
        isInSettingsPanel = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        ResumeGameplayAudioSources();
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        OnPauseStateChanged?.Invoke(false);
    }
    
    public void OnResumeClicked() => Resume();
    
    public void OnSettingsClicked()
    {
        isInSettingsPanel = true;
        if (pauseTitle != null) pauseTitle.SetActive(false);
        SetButtonsVisible(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
    }
    
    public void OnSettingsBackClicked()
    {
        isInSettingsPanel = false;
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (pauseTitle != null) pauseTitle.SetActive(true);
        SetButtonsVisible(true);
    }
    
    public void OnQuitClicked()
    {
        // Plain Quit should not trigger save-overwrite prompts.
        OnQuitWithoutSaveClicked();
    }

    public void OnSaveAndQuitClicked()
    {
        bool hasExistingSave = GameSaveState.HasSave();
        bool isContinuingCurrentSave = GameSaveState.IsContinueLaunchForActiveScene();

        // Prompt only when this save action would overwrite a different existing save
        // (e.g., player started a New Game while an older save exists).
        if (hasExistingSave && !isContinuingCurrentSave)
        {
            ShowSaveOverwriteDialog();
            return;
        }

        SaveAndQuitToMainMenu();
    }

    public void OnQuitWithoutSaveClicked()
    {
        // Keep any previous save untouched.
        autoSaveOnApplicationQuit = false;
        GameSaveState.SuppressAutoSaveOnQuit();
        Debug.Log("[PauseMenuUI] Quit without save: autosave suppressed for this run.");
        GameSaveState.DiscardUnsavedSessionChanges();
        HideSaveOverwriteDialog();
        ReturnToMainMenu();
    }

    private void SaveAndQuitToMainMenu()
    {
        autoSaveOnApplicationQuit = true;
        GameSaveState.AllowAutoSaveOnQuit();
        Debug.Log("[PauseMenuUI] Save and quit: autosave allowed.");
        GameSaveState.MarkCurrentSceneAsSave();
        GameSaveState.CaptureRuntimeState();
        GameSaveState.CommitUnsavedSessionChanges();
        HideSaveOverwriteDialog();
        ReturnToMainMenu();
    }

    private void ShowSaveOverwriteDialog()
    {
        if (saveOverwriteDialogPanel == null)
        {
            // Fallback if dialog isn't wired in the scene yet.
            SaveAndQuitToMainMenu();
            return;
        }

        if (saveOverwriteDialogText != null)
            saveOverwriteDialogText.text = "This will overwrite your existing save. Continue?";

        saveOverwriteDialogPanel.SetActive(true);
        saveOverwriteDialogPanel.transform.SetAsLastSibling();
    }

    private void HideSaveOverwriteDialog()
    {
        if (saveOverwriteDialogPanel != null && saveOverwriteDialogPanel.activeSelf)
            saveOverwriteDialogPanel.SetActive(false);
    }

    private void OnConfirmOverwriteSaveClicked()
    {
        SaveAndQuitToMainMenu();
    }

    private void OnCancelOverwriteSaveClicked()
    {
        HideSaveOverwriteDialog();
    }

    private void ReturnToMainMenu()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        ResumeGameplayAudioSources();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(mainMenuSceneName);
    }

    private void OnApplicationQuit()
    {
        if (!autoSaveOnApplicationQuit)
            return;
        if (GameSaveState.IsAutoSaveOnQuitSuppressed())
        {
            Debug.Log("[PauseMenuUI] OnApplicationQuit skipped due to autosave suppression.");
            return;
        }

        // Persist resume point when player exits while in a gameplay scene.
        if (Application.isPlaying)
        {
            GameSaveState.MarkCurrentSceneAsSave();
            GameSaveState.CaptureRuntimeState();
        }
    }
    
    private void SetButtonsVisible(bool visible)
    {
        if (resumeButton != null) resumeButton.gameObject.SetActive(visible);
        if (settingsButton != null) settingsButton.gameObject.SetActive(visible);
        if (quitButton != null) quitButton.gameObject.SetActive(visible);
        if (saveAndQuitButton != null) saveAndQuitButton.gameObject.SetActive(visible);
        if (quitWithoutSaveButton != null) quitWithoutSaveButton.gameObject.SetActive(visible);
    }
    
    private void OnDestroy()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        ResumeGameplayAudioSources();
        if (resumeButton != null) resumeButton.onClick.RemoveAllListeners();
        if (settingsButton != null) settingsButton.onClick.RemoveAllListeners();
        if (quitButton != null) quitButton.onClick.RemoveAllListeners();
        if (saveAndQuitButton != null) saveAndQuitButton.onClick.RemoveAllListeners();
        if (quitWithoutSaveButton != null) quitWithoutSaveButton.onClick.RemoveAllListeners();
        if (settingsBackButton != null) settingsBackButton.onClick.RemoveAllListeners();
        if (confirmOverwriteSaveButton != null) confirmOverwriteSaveButton.onClick.RemoveAllListeners();
        if (cancelOverwriteSaveButton != null) cancelOverwriteSaveButton.onClick.RemoveAllListeners();
    }

    private void PauseGameplayAudioSources()
    {
        pausedSources.Clear();

        if (gameplayAudioSources != null && gameplayAudioSources.Length > 0)
        {
            for (int i = 0; i < gameplayAudioSources.Length; i++)
            {
                AudioSource source = gameplayAudioSources[i];
                TryPauseSource(source);
            }
            return;
        }

        AudioSource[] allSources = FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < allSources.Length; i++)
        {
            AudioSource source = allSources[i];
            if (source == null)
                continue;

            if (pauseOnly3DSources && source.spatialBlend <= 0.01f)
                continue;

            TryPauseSource(source);
        }
    }

    private void TryPauseSource(AudioSource source)
    {
        if (source == null || !source.isPlaying)
            return;

        source.Pause();
        pausedSources.Add(source);
    }

    private void ResumeGameplayAudioSources()
    {
        for (int i = 0; i < pausedSources.Count; i++)
        {
            AudioSource source = pausedSources[i];
            if (source != null)
                source.UnPause();
        }

        pausedSources.Clear();
    }

    private void BringPauseUIToFront()
    {
        if (pauseMenuPanel != null)
            pauseMenuPanel.transform.SetAsLastSibling();

        if (pauseTitle != null)
            pauseTitle.transform.SetAsLastSibling();

        if (settingsPanel != null && settingsPanel.activeSelf)
            settingsPanel.transform.SetAsLastSibling();

        if (saveOverwriteDialogPanel != null && saveOverwriteDialogPanel.activeSelf)
            saveOverwriteDialogPanel.transform.SetAsLastSibling();
    }
}
