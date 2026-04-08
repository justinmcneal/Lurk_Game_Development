using UnityEngine;
using UnityEngine.InputSystem;

public class TerminalInteract : MonoBehaviour
{
    [SerializeField] private OxygenManager oxygen;
    [SerializeField] private bool useRangeFallback = true;
    [SerializeField] private float interactRange = 3f;
    [SerializeField] private bool useKeybindManager = true;

    private bool playerInside;
    private Transform playerTransform;
    private bool promptShown;
    public event System.Action<bool> OnTerminalUsed;

    private void Awake()
    {
        if (oxygen == null)
            oxygen = FindFirstObjectByType<OxygenManager>();

        playerTransform = GameObject.FindGameObjectWithTag("Player")?.transform;
    }

    private void Update()
    {
        bool nearTerminal = playerInside || (useRangeFallback && IsPlayerInRange());
        SetPromptVisible(nearTerminal);
        if (!nearTerminal) return;
        if (!TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Interact)) return;

        if (WasInteractPressedThisFrame())
        {
            if (oxygen != null && oxygen.QuotaMet)
            {
                Debug.Log("[RUN] Terminal used: QUOTA MET -> WIN");
                OnTerminalUsed?.Invoke(true);
                FindFirstObjectByType<RunStateManager>()?.OnPlayerWon();
            }
            else
            {
                Debug.Log("[RUN] Terminal used: quota NOT met");
                OnTerminalUsed?.Invoke(false);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playerInside = true;
            SetPromptVisible(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playerInside = false;
            SetPromptVisible(useRangeFallback && IsPlayerInRange());
        }
    }

    private bool IsPlayerInRange()
    {
        if (playerTransform == null)
            playerTransform = GameObject.FindGameObjectWithTag("Player")?.transform;

        if (playerTransform == null)
            return false;

        float sqrDistance = (playerTransform.position - transform.position).sqrMagnitude;
        float range = Mathf.Max(0.1f, interactRange);
        return sqrDistance <= range * range;
    }

    private bool WasInteractPressedThisFrame()
    {
        if (useKeybindManager && KeybindManager.Instance != null)
            return KeybindManager.Instance.WasPressedThisFrame(KeybindManager.ACTION_EQUIP);

        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
    }

    private void SetPromptVisible(bool visible)
    {
        if (promptShown == visible)
            return;

        promptShown = visible;
        PromptUI.SetNearTerminal(visible);
    }
}
