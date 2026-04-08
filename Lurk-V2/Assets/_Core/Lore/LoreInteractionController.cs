using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class LoreInteractionController : MonoBehaviour
{
    [Header("Detection")]
    [SerializeField] private float interactRange = 3.25f;
    [SerializeField] private LayerMask loreMask = ~0;

    [Tooltip("When enabled, checks all colliders along the center ray and picks the nearest lore placement hit.")]
    [SerializeField] private bool useRaycastAll = true;

    [Header("Input")]
    [SerializeField] private bool useKeybindManager = true;

    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private LoreReaderUI readerUI;

    private LorePlacement currentTarget;
    private bool warnedMissingReaderUI;
    private float loreOpenedTime = -1f;

    private void Start()
    {
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>();

        if (readerUI == null)
            readerUI = FindFirstObjectByType<LoreReaderUI>();

        if (playerCamera == null)
            Debug.LogWarning("[LoreInteractionController] No camera found. Lore interaction disabled.");
    }

    private void Update()
    {
        if (readerUI != null && readerUI.IsOpen)
        {
            bool canCloseFromMouse = Time.unscaledTime - loreOpenedTime > 0.05f;
            bool mouseClosePressed = canCloseFromMouse
                && Mouse.current != null
                && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame);

            if (WasInteractPressed()
                || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                || mouseClosePressed)
            {
                readerUI.Hide();
                PromptUI.SetContextPrompt(string.Empty, false);
            }
            return;
        }

        if (Time.timeScale == 0f)
            return;

        DetectLoreTarget();
        HandleInteractInput();
    }

    private void DetectLoreTarget()
    {
        LorePlacement found = null;

        if (playerCamera != null)
        {
            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

            if (useRaycastAll)
            {
                RaycastHit[] hits = Physics.RaycastAll(ray, interactRange, loreMask);
                if (hits != null && hits.Length > 0)
                {
                    System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                    for (int i = 0; i < hits.Length; i++)
                    {
                        LorePlacement placement = hits[i].collider.GetComponentInParent<LorePlacement>();
                        if (placement != null && placement.CanInteract())
                        {
                            found = placement;
                            break;
                        }
                    }
                }
            }
            else if (Physics.Raycast(ray, out RaycastHit hit, interactRange, loreMask))
            {
                LorePlacement placement = hit.collider.GetComponentInParent<LorePlacement>();
                if (placement != null && placement.CanInteract())
                    found = placement;
            }
        }

        if (found == currentTarget)
            return;

        currentTarget = found;
        if (currentTarget == null)
        {
            PromptUI.SetContextPrompt(string.Empty, false);
            return;
        }

        LorePageSO page = currentTarget.ActivePage;
        string title = page != null && !string.IsNullOrWhiteSpace(page.PageTitle)
            ? page.PageTitle
            : "Recovered Document";

        PromptUI.SetContextPrompt($"Press <b>E</b> to read\n{title}", true);
    }

    private void HandleInteractInput()
    {
        if (currentTarget == null)
            return;

        bool canInteract = TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Interact)
            || TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Pickup)
            || TutorialRuntimeGate.IsAllowed(TutorialActionFlags.StoreToBackpack);

        if (!canInteract)
            return;

        if (!WasInteractPressed())
            return;

        if (readerUI == null)
        {
            if (!warnedMissingReaderUI)
            {
                warnedMissingReaderUI = true;
                Debug.LogWarning("[LoreInteractionController] LoreReaderUI is not assigned/found. Assign a reader UI to display pages.");
            }
            return;
        }

        LorePageSO page = currentTarget.ConsumeReadAndGetPage();
        if (page == null)
            return;

        LoreProgress.MarkDiscovered(page.PageId);
        int readCount = LoreProgress.IncrementReadCount(page.PageId);

        readerUI.ShowPage(page, readCount);
        loreOpenedTime = Time.unscaledTime;

        PromptUI.SetContextPrompt(string.Empty, false);
    }

    private bool WasInteractPressed()
    {
        if (useKeybindManager && KeybindManager.Instance != null)
            return KeybindManager.Instance.WasPressedThisFrame(KeybindManager.ACTION_EQUIP);

        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
    }
}
