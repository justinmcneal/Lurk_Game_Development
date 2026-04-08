using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Handles throwing the currently held item.
/// Attach to the Player GameObject. Requires a "HoldPoint" child transform 
/// where picked-up items are parented.
/// </summary>
public class ThrowController : MonoBehaviour
{
    [Header("Throw Settings")]
    [Tooltip("Force applied to the thrown object.")]
    [SerializeField] private float throwForce = 15f;

    [Tooltip("Slight upward arc added to the throw direction.")]
    [SerializeField] private float throwUpwardAngle = 0.2f;

    [Header("References")]
    [Tooltip("Transform where held items sit (child of camera).")]
    [SerializeField] private Transform holdPoint;
    [SerializeField] private bool preserveHeldItemWorldScale = true;

    [Header("Settings Integration")]
    [SerializeField] private bool useKeybindManager = true;

    [Header("Noise")]
    [Tooltip("Noise radius emitted when an item is thrown.")]
    [SerializeField] private float throwNoiseRadius = 15f;
    [SerializeField] private float throwNoiseIntensity = 0.6f;
    [Header("Item Noise Profiles")]
    [SerializeField] private float scrapThrowNoiseRadius = 20f;
    [SerializeField] private float scrapThrowNoiseIntensity = 0.85f;
    [SerializeField] private float remoteThrowNoiseRadius = 10f;
    [SerializeField] private float remoteThrowNoiseIntensity = 0.35f;

    /// <summary>The Rigidbody of the item currently being held (null if empty-handed).</summary>
    private Rigidbody heldItem;

    /// <summary>Invoked when an item is thrown. Other systems can subscribe.</summary>
    public event System.Action<GameObject> OnItemThrown;

    private void Awake()
    {
        EnsureHoldPoint();
    }

    void Update()
    {
        if (!TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Throw))
            return;

        bool throwPressed = false;

        if (useKeybindManager && KeybindManager.Instance != null)
        {
            throwPressed = KeybindManager.Instance.WasPressedThisFrame(KeybindManager.ACTION_THROW);
        }
        else if (Keyboard.current != null)
        {
            throwPressed = Keyboard.current.gKey.wasPressedThisFrame;
        }

        if (throwPressed)
        {
            LogVerbose("[ThrowController] Throw key pressed (G)");

            if (heldItem != null)
            {
                ThrowHeldItem();
            }
            else
            {
                LogVerbose("[ThrowController] No item held - nothing to throw.");
            }
        }
    }

    /// <summary>
    /// Call this from your pickup system when the player picks up a Rigidbody object.
    /// </summary>
    public void HoldItem(Rigidbody item)
    {
        if (item == null) return;
        EnsureHoldPoint();

        // Drop anything currently held
        if (heldItem != null)
            ReleaseHeldItem();

        heldItem = item;

        // Parent to hold point, disable physics while held
        heldItem.linearVelocity = Vector3.zero;
        heldItem.angularVelocity = Vector3.zero;
        heldItem.isKinematic = true;
        SnapHeldItemToHoldPoint();

        LogVerbose($"[ThrowController] Now holding: {item.gameObject.name}");
    }

    /// <summary>
    /// Throws the currently held item forward.
    /// </summary>
    public void ThrowHeldItem()
    {
        if (heldItem == null) return;

        GameObject thrownObj = heldItem.gameObject;

        // Un-parent and re-enable physics
        heldItem.transform.SetParent(null, true);
        heldItem.isKinematic = false;
        heldItem.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        heldItem.interpolation = RigidbodyInterpolation.Interpolate;
        heldItem.linearVelocity = Vector3.zero;
        heldItem.angularVelocity = Vector3.zero;

        // Calculate throw direction (camera forward + slight upward)
        Camera cam = GetComponentInChildren<Camera>();
        Vector3 throwDir = cam != null ? cam.transform.forward : transform.forward;
        throwDir = (throwDir + Vector3.up * throwUpwardAngle).normalized;

        heldItem.AddForce(throwDir * throwForce, ForceMode.VelocityChange);

        LogVerbose($"[ThrowController] Threw: {thrownObj.name}");

        PickableItem pickable = thrownObj.GetComponent<PickableItem>();
        if (pickable != null)
        {
            pickable.IsPickable = true;
            GameSaveState.UnmarkInteractableCollected(pickable.GetSaveId());
        }

        // Emit noise
        ResolveThrowNoiseProfile(thrownObj, out float noiseRadius, out float noiseIntensity, out string noiseSource);
        NoiseBus.Emit(transform.position, noiseRadius, noiseIntensity, noiseSource);

        OnItemThrown?.Invoke(thrownObj);
        heldItem = null;
    }

    /// <summary>
    /// Gently release the item without throwing (e.g., when swapping items).
    /// </summary>
    public void ReleaseHeldItem()
    {
        if (heldItem == null) return;

        // Re-enable pickup detection for the released item
        PickableItem pi = heldItem.GetComponent<PickableItem>();
        if (pi != null)
        {
            pi.IsPickable = true;
            GameSaveState.UnmarkInteractableCollected(pi.GetSaveId());
        }

        heldItem.transform.SetParent(null, true);
        heldItem.isKinematic = false;
        heldItem.collisionDetectionMode = CollisionDetectionMode.Continuous;
        heldItem.interpolation = RigidbodyInterpolation.Interpolate;
        heldItem = null;
    }

    private void LateUpdate()
    {
        if (heldItem == null)
            return;

        EnsureHoldPoint();
        if (holdPoint == null)
            return;

        bool corrected = false;

        if (!heldItem.gameObject.activeSelf)
        {
            heldItem.gameObject.SetActive(true);
            corrected = true;
        }

        if (heldItem.transform.parent != holdPoint)
        {
            heldItem.transform.SetParent(holdPoint, preserveHeldItemWorldScale);
            corrected = true;
        }

        if (!heldItem.isKinematic)
        {
            heldItem.isKinematic = true;
            corrected = true;
        }

        if ((heldItem.transform.position - holdPoint.position).sqrMagnitude > 0.000001f ||
            Quaternion.Angle(heldItem.transform.rotation, holdPoint.rotation) > 0.01f)
        {
            heldItem.transform.position = holdPoint.position;
            heldItem.transform.rotation = holdPoint.rotation;
            corrected = true;
        }

        if (corrected)
            LogVerbose($"[ThrowController] Corrected held item state: {heldItem.gameObject.name}");
    }

    /// <summary>
    /// Whether the player is currently holding an item.
    /// </summary>
    public bool IsHoldingItem => heldItem != null;

    /// <summary>
    /// The currently held item's GameObject (null if empty-handed).
    /// </summary>
    public GameObject HeldItemObject => heldItem != null ? heldItem.gameObject : null;

    public string GetHeldItemSaveId()
    {
        if (heldItem == null)
            return string.Empty;

        PickableItem pickable = heldItem.GetComponent<PickableItem>();
        return pickable != null ? pickable.GetSaveId() : string.Empty;
    }

    public string GetHeldShopItemId()
    {
        if (heldItem == null)
            return string.Empty;

        ShopOwnedItemTag tag = heldItem.GetComponent<ShopOwnedItemTag>();
        if (tag == null || string.IsNullOrWhiteSpace(tag.ItemId))
            return string.Empty;

        return tag.ItemId.Trim().ToLowerInvariant();
    }

    public bool TryHoldItemBySaveId(string saveId)
    {
        if (string.IsNullOrWhiteSpace(saveId))
            return false;

        PickableItem[] allPickables = FindObjectsByType<PickableItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allPickables.Length; i++)
        {
            PickableItem pickable = allPickables[i];
            if (pickable == null)
                continue;

            if (!string.Equals(pickable.GetSaveId(), saveId, System.StringComparison.Ordinal))
                continue;

            Rigidbody rb = pickable.GetComponent<Rigidbody>();
            if (rb == null)
                return false;

            pickable.gameObject.SetActive(true);
            pickable.IsPickable = false;
            HoldItem(rb);
            return true;
        }

        return false;
    }

    private void SnapHeldItemToHoldPoint()
    {
        if (heldItem == null || holdPoint == null)
            return;

        heldItem.gameObject.SetActive(true);
        heldItem.transform.SetParent(holdPoint, preserveHeldItemWorldScale);
        heldItem.transform.position = holdPoint.position;
        heldItem.transform.rotation = holdPoint.rotation;
    }

    private void EnsureHoldPoint()
    {
        if (holdPoint != null)
            return;

        Camera cam = GetComponentInChildren<Camera>(true);
        if (cam != null)
            holdPoint = cam.transform;
    }

    private void ResolveThrowNoiseProfile(GameObject item, out float radius, out float intensity, out string source)
    {
        radius = throwNoiseRadius;
        intensity = throwNoiseIntensity;
        source = "Throw";

        if (item == null)
            return;

        string label = item.name;
        PickableItem pickable = item.GetComponent<PickableItem>();
        if (pickable != null && !string.IsNullOrWhiteSpace(pickable.DisplayName))
            label = pickable.DisplayName;

        if (string.IsNullOrWhiteSpace(label))
            return;

        string normalized = label.ToLowerInvariant();
        if (normalized.Contains("scrap"))
        {
            radius = scrapThrowNoiseRadius;
            intensity = scrapThrowNoiseIntensity;
            source = "Throw_Scrap";
            return;
        }

        if (normalized.Contains("remote"))
        {
            radius = remoteThrowNoiseRadius;
            intensity = remoteThrowNoiseIntensity;
            source = "Throw_Remote";
        }
    }
    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    private static void LogVerbose(string message)
    {
        Debug.Log(message);
    }
}
