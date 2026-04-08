using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Audio;

/// <summary>
/// Handles item pickup from the world into the player's hand (HoldPoint).
/// 
/// • Each frame, casts a ray from the camera centre to detect <see cref="PickableItem"/> objects.
/// • Shows/hides a HUD pickup prompt via the <see cref="OnPromptChanged"/> event.
/// • On E press: snaps the item to HoldPoint via <see cref="ThrowController.HoldItem"/>.
/// • On F press: stores item into backpack (held item has priority over looked-at item).
/// 
/// Attach to the Player GameObject alongside ThrowController and BackpackController.
/// </summary>
public class PickupController : MonoBehaviour
{
    [Header("Detection")]
    [Tooltip("Crosshair raycast range (metres). Item must be roughly centred on screen.")]
    [SerializeField] private float pickupRange = 5f;

    [Tooltip("Layers to include in pickup detection. EXCLUDE your Player layer to avoid self-hits.")]
    [SerializeField] private LayerMask pickupMask = ~0;
    [Tooltip("When false, scan all ray hits and pick the nearest valid PickableItem even if other colliders are hit first.")]
    [SerializeField] private bool requireDirectRayHitForPickup = false;

    [Header("Settings Integration")]
    [SerializeField] private bool useKeybindManager = true;

    [Header("Audio")]
    [SerializeField] private AudioSource pickupAudioSource;
    [SerializeField] private AudioMixerGroup sfxMixerGroup;
    [SerializeField] private AudioClip pickupSfx;
    [SerializeField] [Range(0f, 1f)] private float pickupSfxVolume = 0.85f;

    [Header("Runtime Compatibility")]
    [Tooltip("Re-scan pickable layers at runtime so late-spawned items stay detectable.")]
    [SerializeField] private bool autoRefreshMaskForRuntimePickables = true;
    [SerializeField] private float runtimeMaskRefreshInterval = 1f;
    [SerializeField] private bool scalePickupRangeWithPlayer = true;

    // ── Events ──────────────────────────────────────────────────────
    /// <summary>
    /// Fires with (displayName, show) whenever the pickup prompt should appear or disappear.
    /// Wire this to your HUD to show/hide the "Press E to pick up [Item]" label.
    /// </summary>
    public event System.Action<string, bool> OnPromptChanged;
    public event System.Action<GameObject> OnItemPickedUp;
    public event System.Action<GameObject> OnItemStored;

    // ── Cached refs ─────────────────────────────────────────────────
    private ThrowController    throwCtrl;
    private BackpackController backpack;
    private Camera             playerCamera;

    private PickableItem currentTarget;
    private float nextMaskRefreshTime;

    // ────────────────────────────────────────────────────────────────
    void Start()
    {
        throwCtrl    = GetComponent<ThrowController>();
        backpack     = GetComponent<BackpackController>();
        playerCamera = GetComponentInChildren<Camera>();
        EnsureAudioSource();

        EnsurePickupMaskCanSeePickables();

        if (throwCtrl == null)
            Debug.LogWarning("[PickupController] ThrowController not found on Player!");
        else
            throwCtrl.OnItemThrown += OnItemThrown;

        if (playerCamera == null)
            Debug.LogWarning("[PickupController] No Camera found as child of Player!");
    }

    private void EnsurePickupMaskCanSeePickables()
    {
        PickableItem[] allPickables = FindObjectsByType<PickableItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (allPickables == null || allPickables.Length == 0)
            return;

        int originalMask = pickupMask.value;
        int expandedMask = originalMask;

        for (int i = 0; i < allPickables.Length; i++)
        {
            PickableItem pickable = allPickables[i];
            if (pickable == null)
                continue;

            int pickableLayerBit = 1 << pickable.gameObject.layer;
            expandedMask |= pickableLayerBit;
        }

        if (expandedMask != originalMask)
        {
            pickupMask = expandedMask;
            LogVerbose($"[PickupController] Expanded pickup mask from {originalMask} to {expandedMask} to include pickable layers.");
        }
    }

    void OnDestroy()
    {
        if (throwCtrl != null)
            throwCtrl.OnItemThrown -= OnItemThrown;
    }

    private void OnItemThrown(GameObject thrownObj)
    {
        PickableItem pi = thrownObj.GetComponent<PickableItem>();
        if (pi != null) pi.IsPickable = true;
    }

    // ────────────────────────────────────────────────────────────────
    void Update()
    {
        if (Time.timeScale == 0f) return;
        if (backpack != null && backpack.IsOpen) return;

        if (autoRefreshMaskForRuntimePickables && Time.unscaledTime >= nextMaskRefreshTime)
        {
            EnsurePickupMaskCanSeePickables();
            nextMaskRefreshTime = Time.unscaledTime + Mathf.Max(0.1f, runtimeMaskRefreshInterval);
        }

        DetectPickable();
        HandlePickupInput();
        HandleStoreInput();
    }

    // ────────────────────────────────────────────────────────────────
    private void DetectPickable()
    {
        PickableItem found = null;
        float effectivePickupRange = GetEffectivePickupRange();

        // ── Crosshair ray ─────────────────────────────────────────────
        // Shoots from screen centre. Exclude your Player layer from pickupMask.
        if (playerCamera != null)
        {
            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (requireDirectRayHitForPickup)
            {
                if (Physics.Raycast(ray, out RaycastHit hit, effectivePickupRange, pickupMask, QueryTriggerInteraction.Ignore))
                {
                    PickableItem pi = hit.collider.GetComponentInParent<PickableItem>();
                    if (pi != null && pi.IsPickable)
                        found = pi;
                }
            }
            else
            {
                RaycastHit[] hits = Physics.RaycastAll(ray, effectivePickupRange, pickupMask, QueryTriggerInteraction.Collide);
                if (hits != null && hits.Length > 0)
                {
                    System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                    for (int i = 0; i < hits.Length; i++)
                    {
                        Collider hitCollider = hits[i].collider;
                        if (hitCollider == null)
                            continue;

                        PickableItem pi = hitCollider.GetComponentInParent<PickableItem>();
                        if (pi == null || !pi.IsPickable || !pi.gameObject.activeInHierarchy)
                            continue;

                        found = pi;
                        break;
                    }
                }
            }
        }

        // ── Prompt ────────────────────────────────────────────────────
        if (found != currentTarget)
        {
            currentTarget = found;
            OnPromptChanged?.Invoke(
                currentTarget != null ? currentTarget.DisplayName : string.Empty,
                currentTarget != null);
        }
    }

    // ────────────────────────────────────────────────────────────────
    /// <summary>E / ACTION_EQUIP — pick up item into hand (HoldPoint).</summary>
    private void HandlePickupInput()
    {
        if (!TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Pickup))
            return;

        if (currentTarget == null) return;

        bool pressed = false;
        if (useKeybindManager && KeybindManager.Instance != null)
            pressed = KeybindManager.Instance.WasPressedThisFrame(KeybindManager.ACTION_EQUIP);
        else if (Keyboard.current != null)
            pressed = Keyboard.current.eKey.wasPressedThisFrame;

        if (!pressed) return;

        Rigidbody rb = currentTarget.GetComponent<Rigidbody>();
        if (rb == null)
        {
            Debug.LogWarning($"[PickupController] {currentTarget.DisplayName} has no Rigidbody — cannot pick up.");
            return;
        }

        // Disable pickable flag so it won't be detected again while held
        currentTarget.IsPickable = false;

        throwCtrl.HoldItem(rb);
        LogVerbose($"[PickupController] Picked up: {currentTarget.DisplayName}");
        PlayPickupSfx();
        OnItemPickedUp?.Invoke(rb.gameObject);

        OnPromptChanged?.Invoke(string.Empty, false);
        currentTarget = null;
    }

    // ────────────────────────────────────────────────────────────────
    /// <summary>F / ACTION_PICKUP — store item into backpack. Prioritizes held item over looked-at item.</summary>
    private void HandleStoreInput()
    {
        if (!TutorialRuntimeGate.IsAllowed(TutorialActionFlags.StoreToBackpack))
            return;

        if (backpack == null) return;

        bool pressed = false;
        if (useKeybindManager && KeybindManager.Instance != null)
            pressed = KeybindManager.Instance.WasPressedThisFrame(KeybindManager.ACTION_PICKUP);
        else if (Keyboard.current != null)
            pressed = Keyboard.current.fKey.wasPressedThisFrame;

        if (!pressed) return;

        // Priority 1: Store held item if holding something
        if (throwCtrl != null && throwCtrl.IsHoldingItem)
        {
            GameObject heldObj = throwCtrl.HeldItemObject;
            
            // Release from hand first
            throwCtrl.ReleaseHeldItem();
            
            PickableItem pi = heldObj.GetComponent<PickableItem>();
            if (pi != null) pi.IsPickable = false;
            
            bool stored = backpack.TryStoreItem(heldObj);
            if (!stored)
            {
                // Backpack full — drop item back in world
                if (pi != null) pi.IsPickable = true;
                LogVerbose("[PickupController] Backpack full - held item dropped.");
            }
            else
            {
                LogVerbose($"[PickupController] Stored held item {heldObj.name} in backpack.");
                if (pi != null)
                    GameSaveState.MarkInteractableCollected(pi.GetSaveId());
                OnItemStored?.Invoke(heldObj);
            }
            return;
        }

        // Priority 2: Store looked-at item if not holding anything
        if (currentTarget == null) return;

        GameObject itemObj = currentTarget.gameObject;

        // Disable pickable flag
        currentTarget.IsPickable = false;

        bool storedTarget = backpack.TryStoreItem(itemObj);
        if (!storedTarget)
        {
            // Backpack full — keep item in world
            currentTarget.IsPickable = true;
            LogVerbose("[PickupController] Backpack full - cannot store item.");
        }
        else
        {
            LogVerbose($"[PickupController] Stored {itemObj.name} directly in backpack.");
            GameSaveState.MarkInteractableCollected(currentTarget.GetSaveId());
            OnItemStored?.Invoke(itemObj);
            OnPromptChanged?.Invoke(string.Empty, false);
            currentTarget = null;
        }
    }

    // ────────────────────────────────────────────────────────────────
    /// <summary>
    /// Whether the player is currently looking at a pickable item.
    /// Can be polled by HUD scripts.
    /// </summary>
    public bool HasTarget => currentTarget != null;

    /// <summary>Display name of the item being looked at, or empty string.</summary>
    public string TargetName => currentTarget != null ? currentTarget.DisplayName : string.Empty;

    /// <summary>Whether backpack exists and has no free slots.</summary>
    public bool IsBackpackFull => backpack != null && !backpack.HasRoom;

    /// <summary>
    /// Re-evaluates pickup layers immediately (used by runtime spawn systems).
    /// </summary>
    public void RefreshPickupMaskForRuntimePickables()
    {
        EnsurePickupMaskCanSeePickables();
        nextMaskRefreshTime = Time.unscaledTime + Mathf.Max(0.1f, runtimeMaskRefreshInterval);
    }

    private float GetEffectivePickupRange()
    {
        float baseRange = Mathf.Max(0.1f, pickupRange);
        if (!scalePickupRangeWithPlayer)
            return baseRange;

        float scale = GetHorizontalScale(transform);
        return baseRange * scale;
    }

    private static float GetHorizontalScale(Transform t)
    {
        if (t == null)
            return 1f;

        Vector3 lossy = t.lossyScale;
        float scale = Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z));
        if (scale <= 0.0001f)
            scale = Mathf.Abs(lossy.y);

        return Mathf.Max(1f, scale);
    }

    private void EnsureAudioSource()
    {
        if (pickupAudioSource == null)
            pickupAudioSource = gameObject.AddComponent<AudioSource>();
        
        pickupAudioSource.playOnAwake = false;
        pickupAudioSource.loop = false;
        pickupAudioSource.spatialBlend = 0f;
        pickupAudioSource.dopplerLevel = 0f;

        if (sfxMixerGroup != null)
            pickupAudioSource.outputAudioMixerGroup = sfxMixerGroup;
    }

    private void PlayPickupSfx()
    {
        if (pickupAudioSource == null || pickupSfx == null)
            return;

        pickupAudioSource.PlayOneShot(pickupSfx, pickupSfxVolume);
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    private static void LogVerbose(string message)
    {
        Debug.Log(message);
    }
}
