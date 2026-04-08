using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;

public class PromptUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TextMeshProUGUI promptText;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Settings")]
    [SerializeField] private float fadeSpeed = 5f;

    [Header("Messages")]
    [SerializeField] private string submitPrompt = "Press E to Submit";
    [SerializeField] private string quotaNotMetMessage = "Quota not met!";
    [SerializeField] private string backpackFullMessage = "Backpack full\nPress <b>B</b> to open backpack";
    [SerializeField] private string oxygenPromptMessage = "Press <b>E</b> to collect oxygen tank";

    [Header("Oxygen Prompt Detection")]
    [SerializeField] private float oxygenPromptRayRange = 6f;
    [SerializeField] private LayerMask oxygenPromptMask = ~0;
    [SerializeField] private bool scaleOxygenPromptRangeWithPlayer = true;
    [SerializeField] private bool pollPickupControllerEachFrame = true;

    private OxygenManager oxygen;
    private bool isNearTerminal;
    private float targetAlpha;

    // ── Pickup prompt ────────────────────────────────────────────────
    private bool  isNearPickable;
    private string pickableItemName = string.Empty;
    private PickupController pickupCtrl;

    // ── Oxygen prompt ───────────────────────────────────────────────
    private Camera playerCamera;
    private Transform playerTransform;
    private OxygenTank lookedAtOxygenTank;

    // ── Generic context prompt (lore, doors, etc.) ──────────────────
    private bool isContextPromptVisible;
    private string contextPromptMessage = string.Empty;
    private Color contextPromptColor = Color.white;
    // ─────────────────────────────────────────────────────────────────

    private void Start()
    {
        oxygen = FindFirstObjectByType<OxygenManager>();

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;

        targetAlpha = 0f;

        // Subscribe to PickupController so we get notified automatically
        pickupCtrl = FindFirstObjectByType<PickupController>();
        if (pickupCtrl != null)
            pickupCtrl.OnPromptChanged += HandlePickupPrompt;
        else
            Debug.LogWarning("[PromptUI] No PickupController found — pickup prompts won't show.");

        playerTransform = GameObject.FindGameObjectWithTag("Player")?.transform;
        playerCamera = ResolvePlayerCamera();
    }

    private void OnDestroy()
    {
        if (pickupCtrl != null)
            pickupCtrl.OnPromptChanged -= HandlePickupPrompt;
    }

    // Called by PickupController whenever the player looks at / away from a pickable item
    private void HandlePickupPrompt(string itemName, bool show)
    {
        isNearPickable    = show;
        pickableItemName  = itemName;
    }

    private void Update()
    {
        TryBindPickupController();

        if (pollPickupControllerEachFrame && pickupCtrl != null)
        {
            isNearPickable = pickupCtrl.HasTarget;
            pickableItemName = pickupCtrl.TargetName;
        }

        UpdatePromptText();
        UpdateFade();
    }

    private void LateUpdate()
    {
        DetectOxygenTankTarget();
    }

    private void UpdatePromptText()
    {
        if (promptText == null) return;

        // Pickup prompt takes priority over other prompts
        if (isNearPickable)
        {
            if (pickupCtrl != null && pickupCtrl.IsBackpackFull)
            {
                promptText.text = $"{backpackFullMessage}\n{pickableItemName}";
            }
            else
            {
                promptText.text  = $"Press <b>E</b> to pick up\nPress <b>F</b> to store in backpack\n{pickableItemName}";
            }
            promptText.color = Color.white;
            targetAlpha = 1f;
        }
        else if (isContextPromptVisible)
        {
            promptText.text = contextPromptMessage;
            promptText.color = contextPromptColor;
            targetAlpha = 1f;
        }
        else if (lookedAtOxygenTank != null)
        {
            promptText.text = oxygenPromptMessage;
            promptText.color = Color.cyan;
            targetAlpha = 1f;
        }
        else if (isNearTerminal)
        {
            if (oxygen != null && oxygen.QuotaMet)
            {
                promptText.text  = submitPrompt;
                promptText.color = Color.green;
            }
            else
            {
                promptText.text  = quotaNotMetMessage;
                promptText.color = Color.red;
            }
            targetAlpha = 1f;
        }
        else
        {
            targetAlpha = 0f;
        }
    }

    private void UpdateFade()
    {
        if (canvasGroup == null) return;

        canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, targetAlpha, fadeSpeed * Time.unscaledDeltaTime);
    }

    // Called by TerminalInteract or a trigger zone
    public void ShowPrompt(bool show)
    {
        isNearTerminal = show;
    }

    // Static helper for easy access
    public static void SetNearTerminal(bool near)
    {
        var instance = FindFirstObjectByType<PromptUI>();
        if (instance != null)
            instance.ShowPrompt(near);
    }

    public void ShowContextPrompt(string message, bool show, Color color)
    {
        isContextPromptVisible = show;
        contextPromptMessage = message;
        contextPromptColor = color;
    }

    public static void SetContextPrompt(string message, bool show)
    {
        var instance = FindFirstObjectByType<PromptUI>();
        if (instance != null)
            instance.ShowContextPrompt(message, show, Color.white);
    }

    private void DetectOxygenTankTarget()
    {
        lookedAtOxygenTank = null;

        if (playerTransform == null)
            playerTransform = GameObject.FindGameObjectWithTag("Player")?.transform;

        if (playerCamera == null || !playerCamera.isActiveAndEnabled)
            playerCamera = ResolvePlayerCamera();

        if (playerCamera == null)
            return;

        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float promptRange = GetEffectiveOxygenPromptRange();
        RaycastHit[] hits = Physics.RaycastAll(ray, promptRange, oxygenPromptMask, QueryTriggerInteraction.Collide);
        if (hits == null || hits.Length == 0)
            return;

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        for (int i = 0; i < hits.Length; i++)
        {
            OxygenTank tank = hits[i].collider.GetComponentInParent<OxygenTank>();
            if (tank == null)
                continue;

            if (playerTransform != null)
            {
                float distanceToTank = Vector3.Distance(playerTransform.position, tank.transform.position);
                if (distanceToTank > tank.InteractRange + 1.25f)
                    continue;
            }

            lookedAtOxygenTank = tank;
            return;
        }
    }

    private Camera ResolvePlayerCamera()
    {
        if (playerTransform != null)
        {
            Camera[] camsInPlayer = playerTransform.GetComponentsInChildren<Camera>(true);
            Camera bestPlayerCam = SelectBestGameplayCamera(camsInPlayer);
            if (bestPlayerCam != null)
                return bestPlayerCam;
        }

        Camera main = Camera.main;
        if (IsValidGameplayCamera(main))
            return main;

        Camera[] allCameras = FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Camera bestAny = SelectBestGameplayCamera(allCameras);
        return bestAny;
    }

    private Camera SelectBestGameplayCamera(Camera[] cameras)
    {
        if (cameras == null || cameras.Length == 0)
            return null;

        Camera best = null;
        float bestDepth = float.NegativeInfinity;

        for (int i = 0; i < cameras.Length; i++)
        {
            Camera cam = cameras[i];
            if (!IsValidGameplayCamera(cam))
                continue;

            if (cam.depth > bestDepth)
            {
                best = cam;
                bestDepth = cam.depth;
            }
        }

        return best;
    }

    private bool IsValidGameplayCamera(Camera cam)
    {
        if (cam == null || !cam.isActiveAndEnabled)
            return false;

        if (cam.orthographic)
            return false;

        if (cam.targetTexture != null)
            return false;

        string cameraName = cam.name;
        if (!string.IsNullOrWhiteSpace(cameraName) && cameraName.IndexOf("minimap", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return false;

        return true;
    }

    private float GetEffectiveOxygenPromptRange()
    {
        float baseRange = Mathf.Max(0.1f, oxygenPromptRayRange);
        if (!scaleOxygenPromptRangeWithPlayer || playerTransform == null)
            return baseRange;

        Vector3 lossy = playerTransform.lossyScale;
        float scale = Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z));
        if (scale <= 0.0001f)
            scale = Mathf.Abs(lossy.y);

        return baseRange * Mathf.Max(1f, scale);
    }

    private void TryBindPickupController()
    {
        if (pickupCtrl != null)
            return;

        pickupCtrl = FindFirstObjectByType<PickupController>();
        if (pickupCtrl == null)
            return;

        pickupCtrl.OnPromptChanged -= HandlePickupPrompt;
        pickupCtrl.OnPromptChanged += HandlePickupPrompt;
    }
}

