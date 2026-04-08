using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class DeathFailWinUI : MonoBehaviour
{
    [Serializable]
    private class OutcomeStyle
    {
        public string header = "SYSTEM STATE";
        [TextArea] public string title = "RUN COMPLETE.";
        [TextArea] public string detail = "Facility ledger synchronized.";
        public Color accentColor = new Color(0.55f, 0.68f, 0.56f, 1f);
    }

    [Header("Core References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Image fullscreenOverlay;
    [SerializeField] private Image centerPanel;
    [SerializeField] private Image optionalVignette;
    [SerializeField] private Image optionalNoise;
    [SerializeField] private TextMeshProUGUI headerText;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI detailText;
    [SerializeField] private Image dividerImage;
    [SerializeField] private CanvasGroup winButtonGroup;
    [SerializeField] private CanvasGroup loseButtonGroup;
    [SerializeField] private Button nextLevelButton;
    [SerializeField] private Button saveAndQuitButton;
    [SerializeField] private Button tryAgainButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private RunStateManager runStateManager;
    [SerializeField] private GameObject hudCanvasRoot;

    [Header("Visual Styling")]
    [SerializeField] private Color textColor = new Color(0.91f, 0.89f, 0.84f, 1f);
    [SerializeField] private Color dimTextColor = new Color(0.76f, 0.74f, 0.7f, 0.76f);
    [SerializeField] private Color overlayColor = new Color(0.03f, 0.035f, 0.035f, 0.94f);
    [SerializeField] private Color panelColor = new Color(0.08f, 0.09f, 0.09f, 0.9f);
    [SerializeField] private Color buttonFillColor = new Color(0.1f, 0.11f, 0.11f, 0.92f);
    [SerializeField] private Color buttonHighlightTint = new Color(0.92f, 0.95f, 0.92f, 1f);
    [SerializeField] private Color buttonPressedTint = new Color(0.8f, 0.84f, 0.8f, 1f);
    [SerializeField] private Color buttonDisabledTint = new Color(0.55f, 0.55f, 0.55f, 0.55f);
    [SerializeField, Range(0f, 1f)] private float vignetteAlpha = 0.45f;
    [SerializeField, Range(0f, 1f)] private float noiseAlpha = 0.05f;

    [Header("Button Labels")]
    [SerializeField] private string nextLevelLabel = "> PROCEED TO NEXT TRANSFER";
    [SerializeField] private string saveAndQuitLabel = "> SAVE LOG AND EXIT";
    [SerializeField] private string tryAgainLabel = "> RESTART EXPEDITION";
    [SerializeField] private string quitLabel = "> TERMINATE SESSION";

    [Header("Outcome Styles")]
    [SerializeField] private OutcomeStyle winStyle = new OutcomeStyle
    {
        header = "QUOTA VERIFIED",
        title = "QUOTA COMPLETE.\nRUN SUCCESSFUL.",
        detail = "Facility ledger synchronized. Surviving crew may proceed to the next transfer route.",
        accentColor = new Color(0.55f, 0.68f, 0.56f, 1f)
    };
    [SerializeField] private OutcomeStyle deathStyle = new OutcomeStyle
    {
        header = "VITALS TERMINATED",
        title = "YOU WERE KILLED.\nRUN FAILED.",
        detail = "Vital telemetry terminated. Expedition record archived under contamination protocol.",
        accentColor = new Color(0.65f, 0.34f, 0.34f, 1f)
    };
    [SerializeField] private OutcomeStyle failStyle = new OutcomeStyle
    {
        header = "SIGNAL LOST",
        title = "RUN FAILED.",
        detail = "Mission state corrupted. Return to transfer route and attempt recovery.",
        accentColor = new Color(0.65f, 0.34f, 0.34f, 1f)
    };

    [Header("Reveal Animation")]
    [SerializeField] private float canvasFadeDuration = 0.28f;
    [SerializeField] private float contentFadeDuration = 0.24f;
    [SerializeField] private float buttonsRevealDelay = 0.18f;
    [SerializeField] private bool useTextFlicker = true;
    [SerializeField] private int flickerBursts = 3;
    [SerializeField] private float flickerDuration = 0.04f;
    [SerializeField] private float flickerOffset = 1.5f;

    [Header("HUD Handling")]
    [SerializeField] private bool autoFindHudCanvasByName = true;
    [SerializeField] private string hudCanvasName = "HUD Canvas";

    [Header("Scene Flow")]
    [SerializeField] private string nextLevelSceneName = "PlayerSceneLevel2";
    [SerializeField] private string menuSceneName = "StartScene";
    [SerializeField] private bool disableRunStateAutoSceneLoad = true;

    private Coroutine revealRoutine;
    private Coroutine flickerRoutine;
    private bool resolvedOutcome;
    private Vector2 originalTitlePosition;
    private bool hasInspectorPresentation;

    private enum OutcomeKind
    {
        Win,
        Death,
        Fail
    }

    private void Awake()
    {
        AutoBindReferencesIfNeeded();
        hasInspectorPresentation = HasInspectorPresentation();
        if (hasInspectorPresentation)
            HideLegacySceneChildren();
        ApplyBaseVisuals();
        CacheRuntimeValues();
        Hide();

        if (nextLevelButton != null) nextLevelButton.onClick.AddListener(OnNextLevelClicked);
        if (saveAndQuitButton != null) saveAndQuitButton.onClick.AddListener(OnSaveAndQuitClicked);
        if (tryAgainButton != null) tryAgainButton.onClick.AddListener(OnTryAgainClicked);
        if (quitButton != null) quitButton.onClick.AddListener(OnQuitClicked);
    }

    private void Start()
    {
        if (runStateManager == null)
            runStateManager = FindFirstObjectByType<RunStateManager>();

        if (hudCanvasRoot == null && autoFindHudCanvasByName)
        {
            GameObject foundHud = GameObject.Find(hudCanvasName);
            if (foundHud != null && foundHud != gameObject)
                hudCanvasRoot = foundHud;
        }

        if (runStateManager == null)
            return;

        if (disableRunStateAutoSceneLoad)
            runStateManager.SetAutoLoadStartSceneOnEnd(false);

        runStateManager.OnRunStateChanged += OnRunStateChanged;

        if (runStateManager.State != RunStateManager.RunState.Playing)
            OnRunStateChanged(runStateManager.State);
    }

    private void OnDestroy()
    {
        if (runStateManager != null)
            runStateManager.OnRunStateChanged -= OnRunStateChanged;

        if (nextLevelButton != null) nextLevelButton.onClick.RemoveListener(OnNextLevelClicked);
        if (saveAndQuitButton != null) saveAndQuitButton.onClick.RemoveListener(OnSaveAndQuitClicked);
        if (tryAgainButton != null) tryAgainButton.onClick.RemoveListener(OnTryAgainClicked);
        if (quitButton != null) quitButton.onClick.RemoveListener(OnQuitClicked);
    }

    public void ShowWin()
    {
        ShowOutcome(winStyle, OutcomeKind.Win);
    }

    public void ShowDeath()
    {
        ShowOutcome(deathStyle, OutcomeKind.Death);
    }

    public void ShowFail()
    {
        ShowOutcome(failStyle, OutcomeKind.Fail);
    }

    public void Hide()
    {
        StopAnimations();
        SetCanvasGroup(canvasGroup, 0f, false, false, true);
        SetCanvasGroup(winButtonGroup, 0f, false, false, false);
        SetCanvasGroup(loseButtonGroup, 0f, false, false, false);
    }

    private void OnRunStateChanged(RunStateManager.RunState state)
    {
        if (resolvedOutcome || state == RunStateManager.RunState.Playing)
            return;

        resolvedOutcome = true;
        SetHudVisible(false);
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (state == RunStateManager.RunState.Won)
        {
            ShowWin();
            return;
        }

        ShowDeath();
    }

    private void ShowOutcome(OutcomeStyle style, OutcomeKind kind)
    {
        StopAnimations();
        ApplyStyle(style);
        ApplyButtonLabels();

        bool showWinButtons = kind == OutcomeKind.Win;
        SetCanvasGroup(winButtonGroup, 0f, false, false, showWinButtons);
        SetCanvasGroup(loseButtonGroup, 0f, false, false, !showWinButtons);

        revealRoutine = StartCoroutine(RevealRoutine(showWinButtons ? winButtonGroup : loseButtonGroup));
    }

    private IEnumerator RevealRoutine(CanvasGroup activeButtons)
    {
        SetCanvasGroup(canvasGroup, 0f, false, false, true);
        yield return FadeCanvasGroup(canvasGroup, 0f, 1f, canvasFadeDuration, true);

        if (useTextFlicker && titleText != null)
            flickerRoutine = StartCoroutine(TitleFlickerRoutine());

        if (buttonsRevealDelay > 0f)
            yield return new WaitForSecondsRealtime(buttonsRevealDelay);

        if (activeButtons != null)
            yield return FadeCanvasGroup(activeButtons, 0f, 1f, contentFadeDuration, true);

        revealRoutine = null;
    }

    private IEnumerator TitleFlickerRoutine()
    {
        if (titleText == null)
            yield break;

        Color baseColor = titleText.color;
        for (int i = 0; i < Mathf.Max(1, flickerBursts); i++)
        {
            titleText.rectTransform.anchoredPosition = originalTitlePosition + new Vector2(
                UnityEngine.Random.Range(-flickerOffset, flickerOffset),
                UnityEngine.Random.Range(-flickerOffset * 0.35f, flickerOffset * 0.35f));
            titleText.color = new Color(baseColor.r, baseColor.g, baseColor.b, UnityEngine.Random.Range(0.68f, 0.94f));
            yield return new WaitForSecondsRealtime(Mathf.Max(0.01f, flickerDuration));
            titleText.rectTransform.anchoredPosition = originalTitlePosition;
            titleText.color = baseColor;
            yield return new WaitForSecondsRealtime(Mathf.Max(0.01f, flickerDuration * 0.8f));
        }

        titleText.rectTransform.anchoredPosition = originalTitlePosition;
        titleText.color = baseColor;
        flickerRoutine = null;
    }

    private void ApplyStyle(OutcomeStyle style)
    {
        if (headerText != null)
        {
            headerText.text = style.header;
            headerText.color = style.accentColor;
        }

        if (titleText != null)
        {
            titleText.text = style.title;
            titleText.color = textColor;
        }

        if (detailText != null)
        {
            detailText.text = style.detail;
            detailText.color = dimTextColor;
        }

        if (dividerImage != null)
            dividerImage.color = style.accentColor;

        StyleButton(nextLevelButton, style.accentColor);
        StyleButton(saveAndQuitButton, style.accentColor);
        StyleButton(tryAgainButton, style.accentColor);
        StyleButton(quitButton, style.accentColor);
    }

    private void ApplyBaseVisuals()
    {
        if (fullscreenOverlay != null)
            fullscreenOverlay.color = overlayColor;

        if (centerPanel != null)
            centerPanel.color = panelColor;

        if (optionalVignette != null)
            optionalVignette.color = new Color(0f, 0f, 0f, vignetteAlpha);

        if (optionalNoise != null)
            optionalNoise.color = new Color(1f, 1f, 1f, noiseAlpha);

        if (titleText != null)
            titleText.color = textColor;

        if (detailText != null)
            detailText.color = dimTextColor;
    }

    private void ApplyButtonLabels()
    {
        SetButtonLabel(nextLevelButton, nextLevelLabel);
        SetButtonLabel(saveAndQuitButton, saveAndQuitLabel);
        SetButtonLabel(tryAgainButton, tryAgainLabel);
        SetButtonLabel(quitButton, quitLabel);
    }

    private void StyleButton(Button button, Color accentColor)
    {
        if (button == null)
            return;

        Image image = button.GetComponent<Image>();
        if (image != null)
            image.color = buttonFillColor;

        Outline outline = button.GetComponent<Outline>() ?? button.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(accentColor.r, accentColor.g, accentColor.b, 0.32f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = buttonHighlightTint;
        colors.selectedColor = buttonHighlightTint;
        colors.pressedColor = buttonPressedTint;
        colors.disabledColor = buttonDisabledTint;
        button.transition = Selectable.Transition.ColorTint;
        button.colors = colors;

        TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
            label.color = textColor;
    }

    private void SetButtonLabel(Button button, string text)
    {
        if (button == null)
            return;

        TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label == null)
            return;

        label.text = text;
    }

    private void OnNextLevelClicked()
    {
        RestoreGameFlow();
        GameSaveState.ClearSave();
        GameSaveState.SetLaunchModeNewGame();
        GameSaveState.PrepareShopInventoryCarryover(nextLevelSceneName);
        SceneManager.LoadScene(nextLevelSceneName);
    }

    private void OnSaveAndQuitClicked()
    {
        SaveNextLevelCheckpoint(nextLevelSceneName);
        GameSaveState.PrepareShopInventoryCarryover(nextLevelSceneName);
        RestoreGameFlow();
        SceneManager.LoadScene(menuSceneName);
    }

    private void OnTryAgainClicked()
    {
        PrepareCurrentSceneContinueReload();
        RestoreGameFlow();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void OnQuitClicked()
    {
        GameSaveState.ClearSave();
        RestoreGameFlow();
        SceneManager.LoadScene(menuSceneName);
    }

    private static void PrepareCurrentSceneContinueReload()
    {
        string activeSceneName = SceneManager.GetActiveScene().name;
        if (!GameSaveState.IsSceneSavable(activeSceneName))
        {
            GameSaveState.ClearSave();
            GameSaveState.SetLaunchModeNewGame();
            return;
        }

        GameSaveState.MarkCurrentSceneAsSave();
        GameSaveState.CaptureRuntimeState();
        GameSaveState.CommitUnsavedSessionChanges();
        GameSaveState.SetLaunchModeContinue();
    }

    private static void SaveNextLevelCheckpoint(string nextSceneName)
    {
        if (string.IsNullOrWhiteSpace(nextSceneName) || !GameSaveState.IsSceneSavable(nextSceneName))
            return;

        GameSaveState.ClearSave();
        PlayerPrefs.SetInt(GameSaveState.SaveExistsKey, 1);
        PlayerPrefs.SetString(GameSaveState.SaveSceneKey, nextSceneName);
        PlayerPrefs.Save();
    }

    private void RestoreGameFlow()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SetHudVisible(true);
    }

    private void SetHudVisible(bool visible)
    {
        if (hudCanvasRoot != null)
            hudCanvasRoot.SetActive(visible);
    }

    private void AutoBindReferencesIfNeeded()
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (fullscreenOverlay == null)
            fullscreenOverlay = FindImage("FullscreenOverlay") ?? FindImage("FadeImage");
        if (centerPanel == null)
            centerPanel = FindImage("CenterPanel");
        if (optionalVignette == null)
            optionalVignette = FindImage("OptionalVignette");
        if (optionalNoise == null)
            optionalNoise = FindImage("OptionalNoise");

        if (headerText == null)
            headerText = FindText("HeaderText");
        if (titleText == null)
            titleText = FindText("TitleText") ?? FindText("MessageText");
        if (detailText == null)
            detailText = FindText("DetailText");

        if (dividerImage == null)
            dividerImage = FindImage("Divider");

        if (winButtonGroup == null)
            winButtonGroup = FindCanvasGroup("WinButtons") ?? FindCanvasGroup("Win");
        if (loseButtonGroup == null)
            loseButtonGroup = FindCanvasGroup("LoseButtons") ?? FindCanvasGroup("Lose");

        if (nextLevelButton == null)
            nextLevelButton = FindButton("NextLevelButton");
        if (saveAndQuitButton == null)
            saveAndQuitButton = FindButton("SaveAndQuitButton");
        if (tryAgainButton == null)
            tryAgainButton = FindButton("TryAgainButton");
        if (quitButton == null)
            quitButton = FindButton("QuitButton");
    }

    private void HideLegacySceneChildren()
    {
        HideChildIfPresent("MessageText");
        HideChildIfPresent("Win");
        HideChildIfPresent("Lose");
    }

    private bool HasInspectorPresentation()
    {
        bool hasTextStack = headerText != null && titleText != null && detailText != null;
        bool hasButtonStacks = winButtonGroup != null && loseButtonGroup != null;
        return hasTextStack && hasButtonStacks;
    }

    private void HideChildIfPresent(string objectName)
    {
        Transform child = transform.Find(objectName);
        if (child != null)
            child.gameObject.SetActive(false);
    }

    private void CacheRuntimeValues()
    {
        if (titleText != null)
            originalTitlePosition = titleText.rectTransform.anchoredPosition;
    }

    private IEnumerator FadeCanvasGroup(CanvasGroup target, float from, float to, float duration, bool interactableAtEnd)
    {
        if (target == null)
            yield break;

        target.gameObject.SetActive(true);
        target.alpha = from;
        target.interactable = false;
        target.blocksRaycasts = false;

        float elapsed = 0f;
        float fadeDuration = Mathf.Max(0.01f, duration);
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float n = Mathf.Clamp01(elapsed / fadeDuration);
            target.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, n));
            yield return null;
        }

        target.alpha = to;
        target.interactable = interactableAtEnd;
        target.blocksRaycasts = interactableAtEnd;
    }

    private void SetCanvasGroup(CanvasGroup target, float alpha, bool interactable, bool blocksRaycasts, bool active)
    {
        if (target == null)
            return;

        target.gameObject.SetActive(active);
        target.alpha = alpha;
        target.interactable = interactable;
        target.blocksRaycasts = blocksRaycasts;
    }

    private void StopAnimations()
    {
        if (revealRoutine != null)
        {
            StopCoroutine(revealRoutine);
            revealRoutine = null;
        }

        if (flickerRoutine != null)
        {
            StopCoroutine(flickerRoutine);
            flickerRoutine = null;
        }
    }

    private Image FindImage(string objectName)
    {
        Transform target = FindChildByName(objectName);
        return target != null ? target.GetComponent<Image>() : null;
    }

    private TextMeshProUGUI FindText(string objectName)
    {
        Transform target = FindChildByName(objectName);
        return target != null ? target.GetComponent<TextMeshProUGUI>() : null;
    }

    private Button FindButton(string objectName)
    {
        Transform target = FindChildByName(objectName);
        return target != null ? target.GetComponent<Button>() : null;
    }

    private CanvasGroup FindCanvasGroup(string objectName)
    {
        Transform target = FindChildByName(objectName);
        if (target == null)
            return null;

        return target.GetComponent<CanvasGroup>() ?? target.gameObject.AddComponent<CanvasGroup>();
    }

    private Transform FindChildByName(string objectName)
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (string.Equals(children[i].name, objectName, StringComparison.Ordinal))
                return children[i];
        }

        return null;
    }
}
