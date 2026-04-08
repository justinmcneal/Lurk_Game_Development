using System.Collections;
using UnityEngine;
using TMPro;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameOverUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TextMeshProUGUI messageText;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private bool disableIfDeathFailWinUIFound = true;
    [SerializeField] private bool disableRunStateAutoSceneLoad = true;

    [Header("Messages")]
    [SerializeField] private string deathMessage = "YOU DIED";
    [SerializeField] private string winMessage = "RUN COMPLETE";

    [Header("Finale Override")]
    [SerializeField] private bool useFinaleOverride = true;
    [SerializeField] private string finaleSceneName = "PlayerSceneLevel3";
    [SerializeField] private string finaleDeathMessage = "GAME OVER";
    [SerializeField] private string finaleWinMessage = "CONGRATULATIONS. YOU FINISHED THE GAME.";

    [Header("Lose Buttons")]
    [SerializeField] private bool showLoseButtons = true;
    [SerializeField] private Button tryAgainButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private string menuSceneName = "StartScene";
    [SerializeField] private bool loseButtonsDisableAutoRestart = true;
    [SerializeField] private bool clearSaveOnQuit = true;

    [Header("Legacy Win Buttons")]
    [SerializeField] private bool hideLegacyWinButtons = true;
    [SerializeField] private Button nextLevelButton;
    [SerializeField] private Button saveAndQuitButton;
    [SerializeField] private string nextLevelButtonName = "NextLevelButton";
    [SerializeField] private string saveAndQuitButtonName = "SaveAndQuitButton";

    [Header("HUD & Win Flow")]
    [SerializeField] private bool hideHudOnRunEnd = true;
    [SerializeField] private GameObject hudCanvasRoot;
    [SerializeField] private bool autoFindHudCanvasByName = true;
    [SerializeField] private string hudCanvasName = "HUD Canvas";
    [SerializeField] private bool pauseGameplayOnOutcome = true;
    [SerializeField] private bool returnToMenuOnWin = true;
    [SerializeField] private float winReturnDelaySeconds = 2.5f;
    [SerializeField] private bool clearSaveOnWinReturn = true;

    [Header("Death Restart")]
    [SerializeField] private bool restartOnDeath = true;
    [SerializeField] private float restartDelaySeconds = 2f;
    [SerializeField] private bool clearSaveBeforeRestart = true;
    [Tooltip("Leave empty to restart the active scene.")]
    [SerializeField] private string restartSceneNameOverride = "";

    [Header("Colors")]
    [SerializeField] private Color deathColor = new Color(0.8f, 0.1f, 0.1f, 1f); // Dark red
    [SerializeField] private Color winColor = new Color(0.1f, 0.8f, 0.3f, 1f);   // Green

    [Header("Runtime Styling")]
    [SerializeField] private bool applyAtmosphericStyling = true;
    [SerializeField] private Color overlayColor = new Color(0.03f, 0.035f, 0.035f, 0.94f);
    [SerializeField] private Color frameColor = new Color(0.08f, 0.09f, 0.09f, 0.9f);
    [SerializeField] private Color textColor = new Color(0.91f, 0.89f, 0.84f, 1f);
    [SerializeField] private Color dimTextColor = new Color(0.76f, 0.74f, 0.7f, 0.76f);
    [SerializeField] private string deathDetailMessage = "Vital telemetry terminated. Expedition record archived under contamination protocol.";
    [SerializeField] private string winDetailMessage = "Facility ledger synchronized. Surviving crew may proceed to the final transfer route.";

    private TextMeshProUGUI detailText;
    private TextMeshProUGUI systemTagText;
    private CanvasGroup loseButtonGroup;

    private RunStateManager runState;
    private Coroutine deathRestartRoutine;
    private Coroutine winReturnRoutine;
    private bool pausedByGameOverUI;

    private void Awake()
    {
        // Start hidden
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        if (messageText != null)
            messageText.gameObject.SetActive(false);

        if (tryAgainButton != null)
            loseButtonGroup = tryAgainButton.transform.parent.GetComponent<CanvasGroup>() ?? tryAgainButton.transform.parent.gameObject.AddComponent<CanvasGroup>();

        if (applyAtmosphericStyling)
            BuildRuntimePresentation();

        ResolveHudCanvasIfNeeded();
        ResolveLegacyWinButtonsIfNeeded();
        SetWinButtonsVisible(false);
        SetLoseButtonsVisible(false);
        if (tryAgainButton != null) tryAgainButton.onClick.AddListener(OnTryAgainClicked);
        if (quitButton != null) quitButton.onClick.AddListener(OnQuitClicked);
    }

    private void Start()
    {
        if (disableIfDeathFailWinUIFound && HasActiveDeathFailWinUI())
        {
            enabled = false;
            return;
        }

        runState = FindFirstObjectByType<RunStateManager>();
        if (runState == null)
            return;

        if (disableRunStateAutoSceneLoad)
            runState.SetAutoLoadStartSceneOnEnd(false);

        runState.OnRunStateChanged += OnRunStateChanged;

        if (runState.State != RunStateManager.RunState.Playing)
            OnRunStateChanged(runState.State);
    }

    private void OnDestroy()
    {
        if (runState != null)
            runState.OnRunStateChanged -= OnRunStateChanged;

        if (deathRestartRoutine != null)
        {
            StopCoroutine(deathRestartRoutine);
            deathRestartRoutine = null;
        }

        if (winReturnRoutine != null)
        {
            StopCoroutine(winReturnRoutine);
            winReturnRoutine = null;
        }

        RestoreRuntimeFlow();

        if (tryAgainButton != null) tryAgainButton.onClick.RemoveListener(OnTryAgainClicked);
        if (quitButton != null) quitButton.onClick.RemoveListener(OnQuitClicked);
    }

    private void OnRunStateChanged(RunStateManager.RunState state)
    {
        if (state == RunStateManager.RunState.Dead)
        {
            ApplyOutcomePause();
            ShowMessage(ResolveDeathMessage(), deathColor);
            SetHudVisible(false);
            SetWinButtonsVisible(false);
            SetLoseButtonsVisible(showLoseButtons);
            if (ShouldAutoRestartOnDeath() && deathRestartRoutine == null)
                deathRestartRoutine = StartCoroutine(RestartAfterDeathRoutine());
        }
        else if (state == RunStateManager.RunState.Won)
        {
            ApplyOutcomePause();
            ShowMessage(ResolveWinMessage(), winColor);
            SetHudVisible(false);
            SetWinButtonsVisible(false);
            SetLoseButtonsVisible(false);

            if (returnToMenuOnWin && winReturnRoutine == null)
                winReturnRoutine = StartCoroutine(ReturnToMenuAfterWinRoutine());
        }
    }

    private IEnumerator RestartAfterDeathRoutine()
    {
        float delay = Mathf.Max(0f, restartDelaySeconds);
        if (delay > 0f)
            yield return new WaitForSecondsRealtime(delay);

        PrepareForRestart();
        string sceneName = GetRestartSceneName();
        deathRestartRoutine = null;
        SceneManager.LoadScene(sceneName);
    }

    private bool ShouldAutoRestartOnDeath()
    {
        if (!restartOnDeath)
            return false;

        if (!loseButtonsDisableAutoRestart)
            return true;

        if (!showLoseButtons)
            return true;

        return tryAgainButton == null && quitButton == null;
    }

    private void OnTryAgainClicked()
    {
        if (winReturnRoutine != null)
        {
            StopCoroutine(winReturnRoutine);
            winReturnRoutine = null;
        }

        if (deathRestartRoutine != null)
        {
            StopCoroutine(deathRestartRoutine);
            deathRestartRoutine = null;
        }

        PrepareForRestart();
        SceneManager.LoadScene(GetRestartSceneName());
    }

    private void OnQuitClicked()
    {
        if (winReturnRoutine != null)
        {
            StopCoroutine(winReturnRoutine);
            winReturnRoutine = null;
        }

        if (deathRestartRoutine != null)
        {
            StopCoroutine(deathRestartRoutine);
            deathRestartRoutine = null;
        }

        if (clearSaveOnQuit)
            GameSaveState.ClearSave();

        RestoreRuntimeFlow();
        SetHudVisible(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(menuSceneName);
    }

    private void PrepareForRestart()
    {
        string restartSceneName = GetRestartSceneName();
        string activeSceneName = SceneManager.GetActiveScene().name;
        bool canRestoreIntoRestartScene =
            string.Equals(restartSceneName, activeSceneName, System.StringComparison.OrdinalIgnoreCase) &&
            GameSaveState.IsSceneSavable(activeSceneName);

        if (canRestoreIntoRestartScene)
        {
            GameSaveState.MarkCurrentSceneAsSave();
            GameSaveState.CaptureRuntimeState();
            GameSaveState.CommitUnsavedSessionChanges();
            GameSaveState.SetLaunchModeContinue();
        }
        else if (clearSaveBeforeRestart)
        {
            GameSaveState.ClearSave();
            GameSaveState.SetLaunchModeNewGame();
        }

        RestoreRuntimeFlow();
        SetHudVisible(true);
    }

    private void RestoreRuntimeFlow()
    {
        if (!pausedByGameOverUI)
            return;

        Time.timeScale = 1f;
        AudioListener.pause = false;
        pausedByGameOverUI = false;
    }

    private string GetRestartSceneName()
    {
        return string.IsNullOrWhiteSpace(restartSceneNameOverride)
            ? SceneManager.GetActiveScene().name
            : restartSceneNameOverride;
    }

    private IEnumerator ReturnToMenuAfterWinRoutine()
    {
        float delay = Mathf.Max(0f, winReturnDelaySeconds);
        if (delay > 0f)
            yield return new WaitForSecondsRealtime(delay);

        if (clearSaveOnWinReturn)
            GameSaveState.ClearSave();

        RestoreRuntimeFlow();
        SetHudVisible(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        winReturnRoutine = null;
        SceneManager.LoadScene(menuSceneName);
    }

    private string ResolveDeathMessage()
    {
        if (useFinaleOverride && IsFinaleScene())
            return finaleDeathMessage;

        return deathMessage;
    }

    private string ResolveWinMessage()
    {
        if (useFinaleOverride && IsFinaleScene())
            return finaleWinMessage;

        return winMessage;
    }

    private bool IsFinaleScene()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        return !string.IsNullOrWhiteSpace(finaleSceneName) &&
               string.Equals(sceneName, finaleSceneName, System.StringComparison.OrdinalIgnoreCase);
    }

    private void ShowMessage(string message, Color color)
    {
        if (messageText == null) return;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        if (!messageText.gameObject.activeSelf)
            messageText.gameObject.SetActive(true);

        messageText.text = message;
        messageText.color = textColor;

        if (systemTagText != null)
            systemTagText.color = color;

        if (detailText != null)
            detailText.text = color == deathColor ? deathDetailMessage : winDetailMessage;
    }

    private void SetLoseButtonsVisible(bool visible)
    {
        if (loseButtonGroup != null)
        {
            loseButtonGroup.alpha = visible ? 1f : 0f;
            loseButtonGroup.interactable = visible;
            loseButtonGroup.blocksRaycasts = visible;
            loseButtonGroup.gameObject.SetActive(visible);
        }

        if (tryAgainButton != null)
            tryAgainButton.gameObject.SetActive(visible);

        if (quitButton != null)
            quitButton.gameObject.SetActive(visible);
    }

    private void SetWinButtonsVisible(bool visible)
    {
        if (!hideLegacyWinButtons)
            return;

        if (nextLevelButton != null)
            nextLevelButton.gameObject.SetActive(visible);

        if (saveAndQuitButton != null)
            saveAndQuitButton.gameObject.SetActive(visible);
    }

    private void ResolveLegacyWinButtonsIfNeeded()
    {
        if (!hideLegacyWinButtons || !gameObject.activeInHierarchy)
            return;

        if (nextLevelButton == null && !string.IsNullOrWhiteSpace(nextLevelButtonName))
            nextLevelButton = FindButtonInChildrenByName(nextLevelButtonName);

        if (saveAndQuitButton == null && !string.IsNullOrWhiteSpace(saveAndQuitButtonName))
            saveAndQuitButton = FindButtonInChildrenByName(saveAndQuitButtonName);
    }

    private void ResolveHudCanvasIfNeeded()
    {
        if (hudCanvasRoot != null || !autoFindHudCanvasByName)
            return;

        if (string.IsNullOrWhiteSpace(hudCanvasName))
            return;

        GameObject found = GameObject.Find(hudCanvasName);
        if (found != null && found != gameObject)
            hudCanvasRoot = found;
    }

    private Button FindButtonInChildrenByName(string objectName)
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child == null || !string.Equals(child.name, objectName, System.StringComparison.Ordinal))
                continue;

            Button button = child.GetComponent<Button>();
            if (button != null)
                return button;
        }

        return null;
    }

    private static bool HasActiveDeathFailWinUI()
    {
        DeathFailWinUI[] candidates = FindObjectsByType<DeathFailWinUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < candidates.Length; i++)
        {
            DeathFailWinUI ui = candidates[i];
            if (ui == null)
                continue;

            if (ui.isActiveAndEnabled && ui.gameObject.activeInHierarchy)
                return true;
        }

        return false;
    }

    private void SetHudVisible(bool visible)
    {
        if (!hideHudOnRunEnd)
            return;

        ResolveHudCanvasIfNeeded();
        if (hudCanvasRoot != null)
            hudCanvasRoot.SetActive(visible);
    }

    private void ApplyOutcomePause()
    {
        if (!pauseGameplayOnOutcome || pausedByGameOverUI)
            return;

        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        pausedByGameOverUI = true;
    }

    private void BuildRuntimePresentation()
    {
        RectTransform root = transform as RectTransform;
        if (root == null)
            return;

        Transform fadeTransform = transform.Find("FadeImage");
        if (fadeTransform != null && fadeTransform.TryGetComponent(out Image fadeImage))
            fadeImage.color = overlayColor;

        CreateEdgeShade(root, "TopShade", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 220f));
        CreateEdgeShade(root, "BottomShade", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 180f));

        GameObject frameObject = new GameObject("OutcomeFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform frameRect = frameObject.GetComponent<RectTransform>();
        frameRect.SetParent(root, false);
        frameRect.anchorMin = new Vector2(0.5f, 0.5f);
        frameRect.anchorMax = new Vector2(0.5f, 0.5f);
        frameRect.pivot = new Vector2(0.5f, 0.5f);
        frameRect.anchoredPosition = new Vector2(0f, 34f);
        frameRect.sizeDelta = new Vector2(930f, 320f);
        Image frameImage = frameObject.GetComponent<Image>();
        frameImage.color = frameColor;
        frameImage.raycastTarget = false;
        frameObject.transform.SetSiblingIndex(1);

        if (messageText != null)
        {
            messageText.rectTransform.SetParent(frameRect, false);
            messageText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            messageText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            messageText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            messageText.rectTransform.anchoredPosition = new Vector2(0f, 12f);
            messageText.rectTransform.sizeDelta = new Vector2(840f, 102f);
            messageText.alignment = TextAlignmentOptions.Center;
            messageText.fontSize = 52f;
            messageText.characterSpacing = 14f;
            messageText.lineSpacing = 6f;
            messageText.color = textColor;
        }

        systemTagText = CreateRuntimeText("SystemTag", frameRect, 22f, FontStyles.Bold, new Vector2(0f, 88f), new Vector2(760f, 36f));
        detailText = CreateRuntimeText("DetailText", frameRect, 21f, FontStyles.Normal, new Vector2(0f, -56f), new Vector2(780f, 74f));
        detailText.color = dimTextColor;
        detailText.characterSpacing = 3f;
        detailText.lineSpacing = 6f;

        GameObject dividerObject = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        RectTransform dividerRect = dividerObject.GetComponent<RectTransform>();
        dividerRect.SetParent(frameRect, false);
        dividerRect.anchorMin = new Vector2(0.5f, 0.5f);
        dividerRect.anchorMax = new Vector2(0.5f, 0.5f);
        dividerRect.pivot = new Vector2(0.5f, 0.5f);
        dividerRect.anchoredPosition = new Vector2(0f, -8f);
        dividerRect.sizeDelta = new Vector2(330f, 2f);
        dividerObject.GetComponent<Image>().color = deathColor;

        StyleButton(tryAgainButton, deathColor, "> RESTART EXPEDITION");
        StyleButton(quitButton, deathColor, "> TERMINATE SESSION");
    }

    private TextMeshProUGUI CreateRuntimeText(string name, RectTransform parent, float fontSize, FontStyles fontStyle, Vector2 anchoredPosition, Vector2 size)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        if (messageText != null)
            text.font = messageText.font;
        text.fontSize = fontSize;
        text.fontStyle = fontStyle;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private void StyleButton(Button button, Color accent, string label)
    {
        if (button == null)
            return;

        if (button.TryGetComponent(out Image image))
            image.color = new Color(0.1f, 0.11f, 0.11f, 0.92f);

        RectTransform buttonRect = button.transform as RectTransform;
        if (buttonRect != null)
            buttonRect.sizeDelta = new Vector2(560f, 72f);

        Outline outline = button.GetComponent<Outline>() ?? button.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(accent.r, accent.g, accent.b, 0.28f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        TextMeshProUGUI labelText = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (labelText != null)
        {
            labelText.text = label;
            labelText.alignment = TextAlignmentOptions.MidlineLeft;
            labelText.fontSize = 20f;
            labelText.characterSpacing = 5f;
            labelText.color = textColor;
            labelText.enableWordWrapping = false;

            RectTransform labelRect = labelText.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(34f, 0f);
            labelRect.offsetMax = new Vector2(-24f, 0f);
        }
    }

    private void CreateEdgeShade(RectTransform root, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        if (root.Find(name) != null)
            return;

        GameObject shadeObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform rect = shadeObject.GetComponent<RectTransform>();
        rect.SetParent(root, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

        Image image = shadeObject.GetComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0.22f);
        image.raycastTarget = false;
    }
}
