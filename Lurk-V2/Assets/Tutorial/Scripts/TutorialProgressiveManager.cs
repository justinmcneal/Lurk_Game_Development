using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public enum TutorialObjectiveType
{
    ConfirmContinue,
    MoveDistance,
    LookAmount,
    JumpCount,
    SprintSeconds,
    CrouchSeconds,
    AttackCount,
    PickupCount,
    ThrowCount,
    OpenBackpack,
    StoreToBackpackCount,
    PauseToggleCount,
    InteractTerminal,
    ReachTrigger,
    WaitSeconds,
    CollectOxygenTankCount
}

[Serializable]
public class TutorialStepDefinition
{
    public string id = "step_id";
    public string title = "Step";
    [TextArea(2, 4)] public string description = "Do something.";
    public TutorialObjectiveType objectiveType = TutorialObjectiveType.MoveDistance;
    public float targetValue = 1f;
    public string triggerId = string.Empty;
    public string escalationPhaseName = string.Empty;
    public TutorialActionFlags unlockActionsOnStart = TutorialActionFlags.None;
    public TutorialActionFlags unlockActionsOnComplete = TutorialActionFlags.None;
    [Header("Special Behaviors")]
    [Tooltip("Auto-equips a stored backpack item when this step finishes (tutorial-only).")]
    public bool autoEquipStoredItemOnComplete;
}

[DisallowMultipleComponent]
public class TutorialProgressiveManager : MonoBehaviour
{
    [Header("Setup")]
    [SerializeField] private bool autoBuildDefaultSteps = true;
    [SerializeField] private List<TutorialStepDefinition> steps = new List<TutorialStepDefinition>();
    [SerializeField] private TutorialActionFlags initialUnlockedActions = TutorialActionFlags.None;
    [SerializeField] private bool strictObjectiveGating = true;

    [Header("Persistence")]
    [SerializeField] private bool persistProgress = true;
    [SerializeField] private string saveKey = "tutorial_current_step_index";
    [SerializeField] private bool resetSaveOnPlay;

    [Header("Tutorial Intro")]
    [SerializeField] private bool pauseAtStartInTutorialScene = true;
    [SerializeField] private string tutorialSceneName = "TutorialScene";
    [TextArea(2, 5)] [SerializeField] private string introBody =
        "Mission briefing: complete each objective to unlock controls.\nPress ESC at any time to pause/resume.\nPress ENTER to begin.";

    [Header("References")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private PlayerInputReader inputReader;
    [SerializeField] private PlayerLocomotionState locomotionState;
    [SerializeField] private PlayerMotor playerMotor;
    [SerializeField] private AttackController attackController;
    [SerializeField] private PickupController pickupController;
    [SerializeField] private ThrowController throwController;
    [SerializeField] private BackpackController backpackController;
    [SerializeField] private PauseMenuUI pauseMenuUI;
    [SerializeField] private TerminalInteract terminalInteract;
    [SerializeField] private EscalationManager escalationManager;
    [SerializeField] private OxygenManager oxygenManager;

    [Header("UI (Optional - auto-created if empty)")]
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI bodyText;
    [SerializeField] private TextMeshProUGUI progressText;

    private int currentStepIndex;
    private float stepProgress;
    private bool tutorialCompleted;
    private TutorialActionFlags unlockedActions;
    private Vector3 lastPlayerPosition;
    private Vector3 stepStartPosition;
    private bool introActive;
    private bool backpackOpenedThisStep;
    private PlayerHealth playerHealth;
    private readonly HashSet<string> reachedTriggerIds = new HashSet<string>();

    public int CurrentStepIndex => currentStepIndex;
    public bool IsCompleted => tutorialCompleted;

    private void Awake()
    {
        if (autoBuildDefaultSteps && steps.Count == 0)
            BuildDefaultSteps();

        ResolveReferences();
        EnsureUI();

        if (resetSaveOnPlay && persistProgress)
            PlayerPrefs.DeleteKey(saveKey);

        currentStepIndex = persistProgress ? PlayerPrefs.GetInt(saveKey, 0) : 0;
        currentStepIndex = Mathf.Clamp(currentStepIndex, 0, steps.Count);

        unlockedActions = CalculateUnlockedActionsFromHistory(currentStepIndex);

        if (ShouldPauseOnIntro())
        {
            introActive = true;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            TutorialRuntimeGate.Enable(TutorialActionFlags.None);
            ShowIntroUI();
        }
        else
        {
            ActivateStep(currentStepIndex, resetProgress: true);
        }
    }

    private void OnEnable()
    {
        SubscribeGameplayEvents();
    }

    private void OnDisable()
    {
        UnsubscribeGameplayEvents();
        TutorialRuntimeGate.Disable();
        if (introActive)
            Time.timeScale = 1f;
    }

    private void Update()
    {
        if (introActive)
        {
            HandleIntroInput();
            return;
        }

        if (tutorialCompleted || currentStepIndex < 0 || currentStepIndex >= steps.Count)
            return;

        EvaluateFrameProgress();
        UpdateUI();
    }

    public void NotifyTriggerReached(string triggerId)
    {
        if (string.IsNullOrWhiteSpace(triggerId))
            return;

        reachedTriggerIds.Add(triggerId);
        TryCompleteCurrentStep();
    }

    [ContextMenu("Reset Tutorial Save")]
    public void ResetSavedProgress()
    {
        PlayerPrefs.DeleteKey(saveKey);
        PlayerPrefs.Save();
    }

    private void EvaluateFrameProgress()
    {
        TutorialStepDefinition step = steps[currentStepIndex];

        switch (step.objectiveType)
        {
            case TutorialObjectiveType.ConfirmContinue:
                TrackContinueConfirm();
                break;
            case TutorialObjectiveType.MoveDistance:
                TrackMoveDistance();
                break;
            case TutorialObjectiveType.LookAmount:
                TrackLookAmount();
                break;
            case TutorialObjectiveType.JumpCount:
                break;
            case TutorialObjectiveType.SprintSeconds:
                if (locomotionState != null && locomotionState.IsSprinting)
                    stepProgress += Time.deltaTime;
                break;
            case TutorialObjectiveType.CrouchSeconds:
                if (locomotionState != null && locomotionState.IsCrouching)
                    stepProgress += Time.deltaTime;
                break;
            case TutorialObjectiveType.WaitSeconds:
                stepProgress += Time.deltaTime;
                break;
            case TutorialObjectiveType.PauseToggleCount:
                break;
            case TutorialObjectiveType.ReachTrigger:
                if (!string.IsNullOrWhiteSpace(step.triggerId) && reachedTriggerIds.Contains(step.triggerId))
                    stepProgress = step.targetValue;
                break;
            case TutorialObjectiveType.CollectOxygenTankCount:
                if (oxygenManager != null)
                    stepProgress = Mathf.Max(stepProgress, oxygenManager.TanksCollected);
                break;
        }

        TryCompleteCurrentStep();
    }

    private void TrackMoveDistance()
    {
        if (playerTransform == null)
            return;

        Vector3 current = playerTransform.position;
        Vector3 flatDelta = current - lastPlayerPosition;
        flatDelta.y = 0f;
        stepProgress += flatDelta.magnitude;
        lastPlayerPosition = current;
    }

    private void TrackLookAmount()
    {
        if (inputReader == null)
            return;

        stepProgress += inputReader.LookDelta.magnitude;
    }

    private void HandleJumpPerformed()
    {
        if (!IsCurrentObjective(TutorialObjectiveType.JumpCount))
            return;

        stepProgress += 1f;
        TryCompleteCurrentStep();
    }

    private void HandleAttackPerformed()
    {
        if (!IsCurrentObjective(TutorialObjectiveType.AttackCount))
            return;

        stepProgress += 1f;
        TryCompleteCurrentStep();
    }

    private void HandleItemPickedUp(GameObject _)
    {
        if (!IsCurrentObjective(TutorialObjectiveType.PickupCount))
            return;

        stepProgress += 1f;
        TryCompleteCurrentStep();
    }

    private void HandleItemThrown(GameObject _)
    {
        if (!IsCurrentObjective(TutorialObjectiveType.ThrowCount))
            return;

        stepProgress += 1f;
        TryCompleteCurrentStep();
    }

    private void HandleItemStored(GameObject _)
    {
        if (!IsCurrentObjective(TutorialObjectiveType.StoreToBackpackCount))
            return;

        stepProgress += 1f;
        TryCompleteCurrentStep();
    }

    private void HandleBackpackToggled(bool isOpen)
    {
        if (!IsCurrentObjective(TutorialObjectiveType.OpenBackpack))
            return;

        if (isOpen)
        {
            backpackOpenedThisStep = true;
            return;
        }

        if (!backpackOpenedThisStep)
            return;

        stepProgress += 1f;
        TryCompleteCurrentStep();
    }

    private void HandleTerminalUsed(bool _)
    {
        if (!IsCurrentObjective(TutorialObjectiveType.InteractTerminal))
            return;

        stepProgress += 1f;
        TryCompleteCurrentStep();
    }

    private void TrackContinueConfirm()
    {
        bool confirmed = false;

        if (Keyboard.current != null)
            confirmed = Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame;

        if (!confirmed && Mouse.current != null)
            confirmed = Mouse.current.leftButton.wasPressedThisFrame;

        if (confirmed)
            stepProgress += 1f;
    }

    private void HandlePauseStateChanged(bool _)
    {
        if (!IsCurrentObjective(TutorialObjectiveType.PauseToggleCount))
            return;

        stepProgress += 1f;
        TryCompleteCurrentStep();
    }

    private void TryCompleteCurrentStep()
    {
        if (tutorialCompleted || currentStepIndex < 0 || currentStepIndex >= steps.Count)
            return;

        TutorialStepDefinition step = steps[currentStepIndex];
        if (stepProgress < step.targetValue)
            return;

        stepProgress = step.targetValue;
        unlockedActions |= step.unlockActionsOnComplete;

        if (step.autoEquipStoredItemOnComplete)
            AutoEquipStoredItemFromBackpack();

        ActivateStep(currentStepIndex + 1, resetProgress: true);
    }

    private void AutoEquipStoredItemFromBackpack()
    {
        if (backpackController == null)
            return;

        if (backpackController.ItemCount == 0)
            return;

        int slotIndex = backpackController.ItemCount - 1;
        backpackController.EquipFromBackpack(slotIndex);
        Debug.Log("[Tutorial] Auto-equipped stored item from backpack.");
    }

    private void ActivateStep(int nextStepIndex, bool resetProgress)
    {
        currentStepIndex = Mathf.Clamp(nextStepIndex, 0, steps.Count);
        SaveProgress();

        if (currentStepIndex >= steps.Count)
        {
            tutorialCompleted = true;
            TutorialRuntimeGate.Disable();
            escalationManager?.ClearForcedPhase();
            ShowCompletionUI();
            return;
        }

        tutorialCompleted = false;

        TutorialStepDefinition step = steps[currentStepIndex];
        unlockedActions |= step.unlockActionsOnStart;
        ApplyEscalationDirective(step);

        TutorialActionFlags activeAllowedActions = strictObjectiveGating
            ? GetStrictAllowedActionsForStep(step)
            : unlockedActions;

        // During Escalate and Chaos phases all movement is always available so the
        // player can navigate freely regardless of which specific objective is active.
        if (!string.IsNullOrEmpty(step.escalationPhaseName) &&
            (string.Equals(step.escalationPhaseName, "Escalate", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(step.escalationPhaseName, "Chaos", StringComparison.OrdinalIgnoreCase)))
        {
            activeAllowedActions |= TutorialActionFlags.Move | TutorialActionFlags.Look
                | TutorialActionFlags.Jump | TutorialActionFlags.Sprint | TutorialActionFlags.Crouch;
        }

        TutorialRuntimeGate.Enable(activeAllowedActions);

        if (resetProgress)
        {
            stepProgress = 0f;
            backpackOpenedThisStep = false;
        }

        if (playerTransform != null)
        {
            lastPlayerPosition = playerTransform.position;
            stepStartPosition = playerTransform.position;
        }

        UpdateUI();
    }

    private bool IsCurrentObjective(TutorialObjectiveType objectiveType)
    {
        if (tutorialCompleted || currentStepIndex < 0 || currentStepIndex >= steps.Count)
            return false;

        return steps[currentStepIndex].objectiveType == objectiveType;
    }

    private void UpdateUI()
    {
        if (titleText == null || bodyText == null || progressText == null || panelCanvasGroup == null)
            return;

        if (tutorialCompleted)
        {
            ShowCompletionUI();
            return;
        }

        TutorialStepDefinition step = steps[currentStepIndex];
        float target = Mathf.Max(0.0001f, step.targetValue);
        float normalized = Mathf.Clamp01(stepProgress / target);

        panelCanvasGroup.alpha = 1f;
        titleText.text = $"Step {currentStepIndex + 1}/{steps.Count}: {step.title}";
        bodyText.text = step.description;
        progressText.text = $"{Mathf.Clamp(stepProgress, 0f, target):0.##}/{target:0.##} ({Mathf.RoundToInt(normalized * 100f)}%)";
    }

    private void ShowCompletionUI()
    {
        if (titleText == null || bodyText == null || progressText == null || panelCanvasGroup == null)
            return;

        panelCanvasGroup.alpha = 1f;
        titleText.text = "Tutorial Complete";
        bodyText.text = "All core controls and gameplay actions are unlocked.";
        progressText.text = string.Empty;
    }

    private void ShowIntroUI()
    {
        if (titleText == null || bodyText == null || progressText == null || panelCanvasGroup == null)
            return;

        panelCanvasGroup.alpha = 1f;
        titleText.text = "Tutorial Briefing";
        bodyText.text = introBody;
        progressText.text = "Press ENTER to start";
    }

    private void ResolveReferences()
    {
        if (playerTransform == null)
            playerTransform = GameObject.FindGameObjectWithTag("Player")?.transform;

        if (playerTransform != null)
        {
            if (inputReader == null) inputReader = playerTransform.GetComponent<PlayerInputReader>();
            if (locomotionState == null) locomotionState = playerTransform.GetComponent<PlayerLocomotionState>();
            if (playerMotor == null) playerMotor = playerTransform.GetComponent<PlayerMotor>();
            if (attackController == null) attackController = playerTransform.GetComponent<AttackController>();
            if (pickupController == null) pickupController = playerTransform.GetComponent<PickupController>();
            if (throwController == null) throwController = playerTransform.GetComponent<ThrowController>();
            if (backpackController == null) backpackController = playerTransform.GetComponent<BackpackController>();
        }

        if (pauseMenuUI == null)
            pauseMenuUI = FindFirstObjectByType<PauseMenuUI>();

        if (terminalInteract == null)
            terminalInteract = FindFirstObjectByType<TerminalInteract>();

        if (escalationManager == null)
            escalationManager = FindFirstObjectByType<EscalationManager>();

        if (oxygenManager == null)
            oxygenManager = FindFirstObjectByType<OxygenManager>();

        if (playerTransform != null && playerHealth == null)
            playerHealth = playerTransform.GetComponent<PlayerHealth>();
    }

    private void SubscribeGameplayEvents()
    {
        if (playerMotor != null) playerMotor.OnJumpPerformed += HandleJumpPerformed;
        if (attackController != null) attackController.OnAttackPerformed += HandleAttackPerformed;
        if (pickupController != null) pickupController.OnItemPickedUp += HandleItemPickedUp;
        if (pickupController != null) pickupController.OnItemStored += HandleItemStored;
        if (throwController != null) throwController.OnItemThrown += HandleItemThrown;
        if (backpackController != null) backpackController.OnBackpackToggled += HandleBackpackToggled;
        if (pauseMenuUI != null) pauseMenuUI.OnPauseStateChanged += HandlePauseStateChanged;
        if (terminalInteract != null) terminalInteract.OnTerminalUsed += HandleTerminalUsed;
        if (playerHealth != null) playerHealth.OnDied += HandlePlayerDied;
    }

    private void UnsubscribeGameplayEvents()
    {
        if (playerMotor != null) playerMotor.OnJumpPerformed -= HandleJumpPerformed;
        if (attackController != null) attackController.OnAttackPerformed -= HandleAttackPerformed;
        if (pickupController != null) pickupController.OnItemPickedUp -= HandleItemPickedUp;
        if (pickupController != null) pickupController.OnItemStored -= HandleItemStored;
        if (throwController != null) throwController.OnItemThrown -= HandleItemThrown;
        if (backpackController != null) backpackController.OnBackpackToggled -= HandleBackpackToggled;
        if (pauseMenuUI != null) pauseMenuUI.OnPauseStateChanged -= HandlePauseStateChanged;
        if (terminalInteract != null) terminalInteract.OnTerminalUsed -= HandleTerminalUsed;
        if (playerHealth != null) playerHealth.OnDied -= HandlePlayerDied;
    }

    private bool ShouldPauseOnIntro()
    {
        if (!pauseAtStartInTutorialScene)
            return false;

        if (tutorialCompleted || currentStepIndex >= steps.Count)
            return false;

        if (currentStepIndex > 0)
            return false;

        return string.Equals(SceneManager.GetActiveScene().name, tutorialSceneName, StringComparison.OrdinalIgnoreCase);
    }

    private void HandleIntroInput()
    {
        bool startPressed = false;

        if (Keyboard.current != null)
            startPressed = Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame;

        if (!startPressed && Mouse.current != null)
            startPressed = Mouse.current.leftButton.wasPressedThisFrame;

        if (!startPressed)
            return;

        introActive = false;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        ActivateStep(currentStepIndex, resetProgress: true);
    }

    private TutorialActionFlags GetStrictAllowedActionsForStep(TutorialStepDefinition step)
    {
        switch (step.objectiveType)
        {
            case TutorialObjectiveType.ConfirmContinue:
                return TutorialActionFlags.None;
            case TutorialObjectiveType.MoveDistance:
                return TutorialActionFlags.Move;
            case TutorialObjectiveType.LookAmount:
                return TutorialActionFlags.Look;
            case TutorialObjectiveType.JumpCount:
                return TutorialActionFlags.Move | TutorialActionFlags.Look | TutorialActionFlags.Jump;
            case TutorialObjectiveType.SprintSeconds:
                return TutorialActionFlags.Move | TutorialActionFlags.Look | TutorialActionFlags.Sprint;
            case TutorialObjectiveType.CrouchSeconds:
                return TutorialActionFlags.Move | TutorialActionFlags.Look | TutorialActionFlags.Crouch;
            case TutorialObjectiveType.AttackCount:
                return TutorialActionFlags.Move | TutorialActionFlags.Look | TutorialActionFlags.Attack;
            case TutorialObjectiveType.PickupCount:
                return TutorialActionFlags.Move | TutorialActionFlags.Look | TutorialActionFlags.Pickup;
            case TutorialObjectiveType.ThrowCount:
                return TutorialActionFlags.Move | TutorialActionFlags.Look | TutorialActionFlags.Throw;
            case TutorialObjectiveType.StoreToBackpackCount:
                return TutorialActionFlags.Move | TutorialActionFlags.Look | TutorialActionFlags.StoreToBackpack;
            case TutorialObjectiveType.OpenBackpack:
                return TutorialActionFlags.Backpack;
            case TutorialObjectiveType.InteractTerminal:
                return TutorialActionFlags.Move | TutorialActionFlags.Look | TutorialActionFlags.Interact;
            case TutorialObjectiveType.ReachTrigger:
                return TutorialActionFlags.Move | TutorialActionFlags.Look;
            case TutorialObjectiveType.WaitSeconds:
                return TutorialActionFlags.None;
            case TutorialObjectiveType.PauseToggleCount:
                return TutorialActionFlags.None;
            case TutorialObjectiveType.CollectOxygenTankCount:
                return TutorialActionFlags.Move | TutorialActionFlags.Look | TutorialActionFlags.Interact | TutorialActionFlags.Pickup;
            default:
                return TutorialActionFlags.None;
        }
    }

    private void HandlePlayerDied()
    {
        if (tutorialCompleted)
            return;

        Debug.Log("[Tutorial] Player died — restarting current step.");

        // Revive the player
        if (playerHealth != null)
            playerHealth.Respawn();

        // Teleport back to where the step started
        if (playerTransform != null)
            playerTransform.position = stepStartPosition;

        // Re-activate the same step from scratch
        ActivateStep(currentStepIndex, resetProgress: true);
    }

    private void ApplyEscalationDirective(TutorialStepDefinition step)
    {
        if (escalationManager == null || step == null)
            return;

        if (string.IsNullOrWhiteSpace(step.escalationPhaseName))
            return;

        escalationManager.ForcePhaseByName(step.escalationPhaseName);
    }

    private void SaveProgress()
    {
        if (!persistProgress)
            return;

        PlayerPrefs.SetInt(saveKey, currentStepIndex);
        PlayerPrefs.Save();
    }

    private TutorialActionFlags CalculateUnlockedActionsFromHistory(int index)
    {
        TutorialActionFlags flags = initialUnlockedActions;
        int clamped = Mathf.Clamp(index, 0, steps.Count);

        for (int i = 0; i < clamped; i++)
        {
            flags |= steps[i].unlockActionsOnStart;
            flags |= steps[i].unlockActionsOnComplete;
        }

        return flags;
    }

    private void EnsureUI()
    {
        if (panelCanvasGroup != null && titleText != null && bodyText != null && progressText != null)
            return;

        GameObject canvasObj = new GameObject("TutorialUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject panelObj = new GameObject("TutorialPanel", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        panelObj.transform.SetParent(canvasObj.transform, false);
        RectTransform panelRect = panelObj.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 1f);
        panelRect.anchorMax = new Vector2(0.5f, 1f);
        panelRect.pivot = new Vector2(0.5f, 1f);
        panelRect.anchoredPosition = new Vector2(0f, -24f);
        panelRect.sizeDelta = new Vector2(860f, 190f);
        panelObj.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);
        panelCanvasGroup = panelObj.GetComponent<CanvasGroup>();

        titleText = CreateTMP(panelObj.transform, "Title", new Vector2(20f, -18f), 34f, 30, FontStyles.Bold);
        bodyText = CreateTMP(panelObj.transform, "Body", new Vector2(20f, -62f), 34f, 24, FontStyles.Normal);
        progressText = CreateTMP(panelObj.transform, "Progress", new Vector2(20f, -144f), 34f, 22, FontStyles.Italic);
    }

    private TextMeshProUGUI CreateTMP(Transform parent, string label, Vector2 anchoredPos, float topInset, int fontSize, FontStyles style)
    {
        GameObject go = new GameObject(label, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(16f, -topInset - 48f);
        rect.offsetMax = new Vector2(-16f, -topInset);
        rect.anchoredPosition = anchoredPos;

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Left;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.color = Color.white;
        text.text = string.Empty;
        return text;
    }

    private void BuildDefaultSteps()
    {
        steps.Clear();

        steps.Add(new TutorialStepDefinition
        {
            id = "move_basic",
            title = "Move",
            description = "Use W A S D to walk 6 meters.",
            objectiveType = TutorialObjectiveType.MoveDistance,
            targetValue = 6f,
            unlockActionsOnStart = TutorialActionFlags.Move
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "look",
            title = "Look Around",
            description = "Move the mouse to scan your surroundings.",
            objectiveType = TutorialObjectiveType.LookAmount,
            targetValue = 500f,
            unlockActionsOnStart = TutorialActionFlags.Look
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "jump",
            title = "Jump",
            description = "Press Space to jump once.",
            objectiveType = TutorialObjectiveType.JumpCount,
            targetValue = 1f,
            unlockActionsOnStart = TutorialActionFlags.Jump
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "sprint",
            title = "Sprint",
            description = "Hold Left Shift while moving for 2 seconds.",
            objectiveType = TutorialObjectiveType.SprintSeconds,
            targetValue = 2f,
            unlockActionsOnStart = TutorialActionFlags.Sprint
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "crouch",
            title = "Crouch",
            description = "Hold Left Ctrl to crouch for 1.5 seconds.",
            objectiveType = TutorialObjectiveType.CrouchSeconds,
            targetValue = 1.5f,
            unlockActionsOnStart = TutorialActionFlags.Crouch
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "pause",
            title = "Pause",
            description = "Press ESC to pause, then press ESC again to resume.",
            objectiveType = TutorialObjectiveType.PauseToggleCount,
            targetValue = 2f
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "scout_intro",
            title = "Scout Phase",
            description = "Phase set to SCOUT.\nLow threat. Explore quietly and gather resources.\nPress ENTER to continue.",
            objectiveType = TutorialObjectiveType.ConfirmContinue,
            targetValue = 1f,
            escalationPhaseName = "Scout"
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "scout_pickup",
            title = "Scout Task",
            description = "In Scout, pick up an item with E.",
            objectiveType = TutorialObjectiveType.PickupCount,
            targetValue = 1f,
            unlockActionsOnStart = TutorialActionFlags.Pickup,
            escalationPhaseName = "Scout"
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "scout_store",
            title = "Scout Task",
            description = "Store an item directly to backpack with F.",
            objectiveType = TutorialObjectiveType.StoreToBackpackCount,
            targetValue = 1f,
            unlockActionsOnStart = TutorialActionFlags.StoreToBackpack,
            escalationPhaseName = "Scout"
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "scout_backpack",
            title = "Scout Task",
            description = "Open then close backpack (B) to view your items.",
            objectiveType = TutorialObjectiveType.OpenBackpack,
            targetValue = 1f,
            unlockActionsOnStart = TutorialActionFlags.Backpack,
            autoEquipStoredItemOnComplete = true,
            escalationPhaseName = "Scout"
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "escalate_intro",
            title = "Escalate Phase",
            description = "Phase set to ESCALATE.\nLarry is listening now; loud actions are risky.\nPress ENTER to continue.",
            objectiveType = TutorialObjectiveType.ConfirmContinue,
            targetValue = 1f,
            escalationPhaseName = "Escalate"
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "escalate_throw",
            title = "Escalate Task",
            description = "Create noise: throw an item with G.",
            objectiveType = TutorialObjectiveType.ThrowCount,
            targetValue = 1f,
            unlockActionsOnStart = TutorialActionFlags.Throw,
            escalationPhaseName = "Escalate"
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "escalate_sprint",
            title = "Escalate Task",
            description = "Sprint for 2 seconds and observe pressure increase.",
            objectiveType = TutorialObjectiveType.SprintSeconds,
            targetValue = 2f,
            escalationPhaseName = "Escalate"
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "chaos_intro",
            title = "Chaos Phase",
            description = "Phase set to CHAOS.\nHigh danger. Survival first.\nPress ENTER to continue.",
            objectiveType = TutorialObjectiveType.ConfirmContinue,
            targetValue = 1f,
            escalationPhaseName = "Chaos"
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "chaos_attack",
            title = "Chaos Task",
            description = "Attack once (LMB) under chaos pressure.",
            objectiveType = TutorialObjectiveType.AttackCount,
            targetValue = 1f,
            unlockActionsOnStart = TutorialActionFlags.Attack,
            escalationPhaseName = "Chaos"
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "chaos_oxygen",
            title = "Collect Oxygen",
            description = "Chaos is rising. Collect 5 oxygen tanks before you suffocate.",
            objectiveType = TutorialObjectiveType.CollectOxygenTankCount,
            targetValue = 5f,
            unlockActionsOnStart = TutorialActionFlags.Interact,
            escalationPhaseName = "Chaos"
        });

        steps.Add(new TutorialStepDefinition
        {
            id = "chaos_terminal",
            title = "Final Task",
            description = "Oxygen secured. Reach the terminal and press E to finish.",
            objectiveType = TutorialObjectiveType.InteractTerminal,
            targetValue = 1f,
            unlockActionsOnStart = TutorialActionFlags.Interact,
            escalationPhaseName = "Chaos"
        });
    }
}
