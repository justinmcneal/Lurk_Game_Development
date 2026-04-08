using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using UnityEngine.Audio;

/// <summary>
/// Manages a simple backpack inventory that can be toggled open/closed.
/// Attach to the Player GameObject.
/// Assign a BackpackUI panel in the Inspector to show/hide.
/// </summary>
public class BackpackController : MonoBehaviour
{
    [Header("Backpack Settings")]
    [Tooltip("Maximum number of items the backpack can hold.")]
    [SerializeField] private int maxSlots = 15;

    [Header("UI")]
    [Tooltip("The backpack panel in the HUD Canvas. Will be toggled on/off.")]
    [SerializeField] private GameObject backpackPanel;

    [Tooltip("The default icon used for items if no specific icon is found.")]
    [SerializeField] private Sprite defaultIcon;

    public Sprite DefaultIcon => defaultIcon;

    [Header("Settings Integration")]
    [SerializeField] private bool useKeybindManager = true;
    [SerializeField] private float toggleCooldownSeconds = 0.12f;

    [Header("Audio")]
    [SerializeField] private AudioSource backpackAudioSource;
    [SerializeField] private AudioMixerGroup sfxMixerGroup;
    [SerializeField] private AudioClip openSfx;
    [SerializeField] [Range(0f, 1f)] private float openSfxVolume = 0.85f;

    /// <summary>Items stored in the backpack. Serialized so you can verify contents in the Inspector.</summary>
    [SerializeField] private List<GameObject> items = new List<GameObject>();

    /// <summary>Whether the backpack UI is currently open.</summary>
    public bool IsOpen { get; private set; }
    private float nextToggleAllowedTime;

    /// <summary>Fires when the backpack is opened or closed.</summary>
    public event System.Action<bool> OnBackpackToggled;

    /// <summary>Fires when an item is added or removed.</summary>
    public event System.Action OnInventoryChanged;

    void Start()
    {
        EnsureAudioSource();

        // Auto-find backpack panel if not assigned in Inspector
        if (backpackPanel == null)
        {
            // GameObject.Find doesn't work on inactive objects, so search through all transforms
            BackpackUI backpackUI = FindFirstObjectByType<BackpackUI>(FindObjectsInactive.Include);
            if (backpackUI != null)
            {
                backpackPanel = backpackUI.gameObject;
                LogVerbose("[BackpackController] Auto-found BackpackPanel via BackpackUI component.");
            }
            else
            {
                // Fallback: search all root objects for BackpackPanel
                foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    Transform found = root.transform.Find("BackpackPanel");
                    if (found == null)
                        found = FindInChildren(root.transform, "BackpackPanel");
                    if (found != null)
                    {
                        backpackPanel = found.gameObject;
                        LogVerbose("[BackpackController] Auto-found BackpackPanel in hierarchy.");
                        break;
                    }
                }
            }
            
            if (backpackPanel == null)
                Debug.LogWarning("[BackpackController] BackpackPanel not assigned and not found in scene! Assign it in the Inspector or create a GameObject named 'BackpackPanel'.");
        }

        // Make sure the panel starts closed
        if (backpackPanel != null)
            backpackPanel.SetActive(false);

        IsOpen = false;
        LogVerbose("[BackpackController] Initialized. Panel assigned: " + (backpackPanel != null));
    }
    
    private Transform FindInChildren(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name)
                return child;
            Transform found = FindInChildren(child, name);
            if (found != null)
                return found;
        }
        return null;
    }

    void Update()
    {
        bool backpackActionAllowed = TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Backpack);
        if (!backpackActionAllowed && !IsOpen)
            return;

        bool togglePressed = false;

        if (useKeybindManager && KeybindManager.Instance != null)
        {
            togglePressed = KeybindManager.Instance.WasPressedThisFrame(KeybindManager.ACTION_BACKPACK);
        }
        else if (Keyboard.current != null)
        {
            togglePressed = Keyboard.current.bKey.wasPressedThisFrame;
        }

        if (togglePressed)
        {
            if (Time.unscaledTime < nextToggleAllowedTime)
                return;

            LogVerbose("[BackpackController] Backpack key pressed (B)");
            ToggleBackpack();
        }
    }

    /// <summary>
    /// Toggle the backpack open/closed.
    /// </summary>
    public void ToggleBackpack()
    {
        if (Time.unscaledTime < nextToggleAllowedTime)
            return;

        bool backpackActionAllowed = TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Backpack);
        if (!backpackActionAllowed && !IsOpen)
            return;

        SetBackpackOpen(!IsOpen);
    }

    public void SetBackpackOpen(bool open)
    {
        if (IsOpen == open)
            return;

        IsOpen = open;
        nextToggleAllowedTime = Time.unscaledTime + Mathf.Max(0f, toggleCooldownSeconds);

        if (backpackPanel != null)
        {
            backpackPanel.SetActive(IsOpen);
            LogVerbose($"[BackpackController] Panel SetActive({IsOpen})");
        }
        else
        {
            Debug.LogWarning("[BackpackController] backpackPanel is NULL — cannot show/hide UI! Assign it in the Inspector.");
        }

        // Show/hide cursor when backpack is open
        Cursor.lockState = IsOpen ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = IsOpen;

        OnBackpackToggled?.Invoke(IsOpen);
        if (IsOpen)
            PlayOpenSfx();
        LogVerbose($"[BackpackController] Backpack {(IsOpen ? "OPENED" : "CLOSED")}");
    }

    private void EnsureAudioSource()
    {
        if (backpackAudioSource == null)
            backpackAudioSource = gameObject.AddComponent<AudioSource>();
        
        backpackAudioSource.playOnAwake = false;
        backpackAudioSource.loop = false;
        backpackAudioSource.spatialBlend = 0f;
        backpackAudioSource.dopplerLevel = 0f;

        if (sfxMixerGroup != null)
            backpackAudioSource.outputAudioMixerGroup = sfxMixerGroup;
    }

    private void PlayOpenSfx()
    {
        if (backpackAudioSource == null || openSfx == null)
            return;

        backpackAudioSource.PlayOneShot(openSfx, openSfxVolume);
    }

    /// <summary>
    /// Try to store an item in the backpack. Returns true if successful.
    /// </summary>
    public bool TryStoreItem(GameObject item)
    {
        if (item == null) return false;

        if (items.Count >= maxSlots)
        {
            LogVerbose("[BackpackController] Backpack is full!");
            return false;
        }

        items.Add(item);
        item.SetActive(false); // Hide from world
        LogVerbose($"[BackpackController] Stored: {item.name} ({items.Count}/{maxSlots})");

        OnInventoryChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Remove an item from the backpack by index and return it.
    /// </summary>
    public GameObject RetrieveItem(int index)
    {
        if (index < 0 || index >= items.Count) return null;

        GameObject item = items[index];
        items.RemoveAt(index);

        PickableItem pi = item.GetComponent<PickableItem>();
        if (pi != null)
            GameSaveState.UnmarkInteractableCollected(pi.GetSaveId());

        item.SetActive(true); // Re-enable in world
        LogVerbose($"[BackpackController] Retrieved: {item.name} ({items.Count}/{maxSlots})");

        OnInventoryChanged?.Invoke();
        return item;
    }

    /// <summary>
    /// Remove a specific item from the backpack.
    /// </summary>
    public bool RemoveItem(GameObject item)
    {
        if (items.Remove(item))
        {
            PickableItem pickable = item != null ? item.GetComponent<PickableItem>() : null;
            if (pickable != null)
            {
                pickable.IsPickable = true;
                GameSaveState.UnmarkInteractableCollected(pickable.GetSaveId());
            }

            item.SetActive(true);
            OnInventoryChanged?.Invoke();
            return true;
        }
        return false;
    }

    /// <summary>Current number of items in the backpack.</summary>
    public int ItemCount => items.Count;

    /// <summary>Maximum capacity.</summary>
    public int MaxSlots => maxSlots;

    /// <summary>Whether the backpack has room for more items.</summary>
    public bool HasRoom => items.Count < maxSlots;

    /// <summary>Read-only access to backpack contents.</summary>
    public IReadOnlyList<GameObject> Items => items.AsReadOnly();
    public List<string> GetSavableItemIds()
    {
        List<string> ids = new List<string>();
        for (int i = 0; i < items.Count; i++)
        {
            GameObject item = items[i];
            if (item == null)
                continue;

            PickableItem pickable = item.GetComponent<PickableItem>();
            if (pickable == null)
                continue;

            string id = pickable.GetSaveId();
            if (!string.IsNullOrWhiteSpace(id))
                ids.Add(id);
        }

        return ids;
    }

    public List<string> GetSavableShopItemIds()
    {
        List<string> ids = new List<string>();
        for (int i = 0; i < items.Count; i++)
        {
            GameObject item = items[i];
            if (item == null)
                continue;

            ShopOwnedItemTag tag = item.GetComponent<ShopOwnedItemTag>();
            if (tag == null || string.IsNullOrWhiteSpace(tag.ItemId))
                continue;

            ids.Add(tag.ItemId.Trim().ToLowerInvariant());
        }

        return ids;
    }

    public void RestoreItemsBySaveIds(IReadOnlyList<string> savedIds)
    {
        items.Clear();

        if (savedIds == null || savedIds.Count == 0)
        {
            OnInventoryChanged?.Invoke();
            return;
        }

        PickableItem[] allPickables = FindObjectsByType<PickableItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Dictionary<string, PickableItem> byId = new Dictionary<string, PickableItem>(allPickables.Length, System.StringComparer.Ordinal);

        for (int i = 0; i < allPickables.Length; i++)
        {
            PickableItem pickable = allPickables[i];
            if (pickable == null)
                continue;

            string id = pickable.GetSaveId();
            if (string.IsNullOrWhiteSpace(id) || byId.ContainsKey(id))
                continue;

            byId[id] = pickable;
        }

        HashSet<GameObject> restoredObjects = new HashSet<GameObject>();

        for (int i = 0; i < savedIds.Count; i++)
        {
            if (items.Count >= maxSlots)
                break;

            string id = savedIds[i];
            if (string.IsNullOrWhiteSpace(id))
                continue;

            if (!byId.TryGetValue(id, out PickableItem pickable) || pickable == null)
                continue;

            GameObject go = pickable.gameObject;
            if (go == null || !restoredObjects.Add(go))
                continue;

            pickable.IsPickable = false;
            go.SetActive(false);
            items.Add(go);
        }

        OnInventoryChanged?.Invoke();
    }

    public void RestoreShopItemsByItemIds(IReadOnlyList<string> savedItemIds)
    {
        if (savedItemIds == null || savedItemIds.Count == 0)
            return;

        Dictionary<string, int> targetCounts = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < savedItemIds.Count; i++)
        {
            string id = savedItemIds[i];
            if (string.IsNullOrWhiteSpace(id))
                continue;

            string normalized = id.Trim().ToLowerInvariant();
            if (targetCounts.TryGetValue(normalized, out int count))
                targetCounts[normalized] = count + 1;
            else
                targetCounts[normalized] = 1;
        }

        if (targetCounts.Count == 0)
            return;

        Dictionary<string, int> currentCounts = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < items.Count; i++)
        {
            GameObject item = items[i];
            if (item == null)
                continue;

            ShopOwnedItemTag tag = item.GetComponent<ShopOwnedItemTag>();
            if (tag == null || string.IsNullOrWhiteSpace(tag.ItemId))
                continue;

            string normalized = tag.ItemId.Trim().ToLowerInvariant();
            if (currentCounts.TryGetValue(normalized, out int count))
                currentCounts[normalized] = count + 1;
            else
                currentCounts[normalized] = 1;
        }

        bool changed = false;

        foreach (KeyValuePair<string, int> entry in targetCounts)
        {
            string itemId = entry.Key;
            int targetCount = entry.Value;
            int currentCount = currentCounts.TryGetValue(itemId, out int existing) ? existing : 0;

            while (currentCount < targetCount)
            {
                if (items.Count >= maxSlots)
                    break;

                if (!InventoryPreloader.TrySpawnItemByItemId(itemId, out GameObject instance) || instance == null)
                    break;

                PickableItem pickable = instance.GetComponent<PickableItem>();
                if (pickable != null)
                    pickable.IsPickable = false;

                instance.SetActive(false);
                items.Add(instance);
                currentCount++;
                changed = true;
            }
        }

        if (changed)
            OnInventoryChanged?.Invoke();
    }

    public GameObject RemoveItemBySaveId(string saveId)
    {
        if (string.IsNullOrWhiteSpace(saveId))
            return null;

        for (int i = 0; i < items.Count; i++)
        {
            GameObject item = items[i];
            if (item == null)
                continue;

            PickableItem pickable = item.GetComponent<PickableItem>();
            if (pickable == null)
                continue;

            if (!string.Equals(pickable.GetSaveId(), saveId, System.StringComparison.Ordinal))
                continue;

            items.RemoveAt(i);
            PickableItem returnedPickable = item.GetComponent<PickableItem>();
            if (returnedPickable != null)
            {
                returnedPickable.IsPickable = true;
                GameSaveState.UnmarkInteractableCollected(returnedPickable.GetSaveId());
            }
            item.SetActive(true);
            OnInventoryChanged?.Invoke();
            return item;
        }

        return null;
    }

    public GameObject RemoveItemByShopItemId(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return null;

        string normalized = itemId.Trim().ToLowerInvariant();

        for (int i = 0; i < items.Count; i++)
        {
            GameObject item = items[i];
            if (item == null)
                continue;

            ShopOwnedItemTag tag = item.GetComponent<ShopOwnedItemTag>();
            if (tag == null || string.IsNullOrWhiteSpace(tag.ItemId))
                continue;

            if (!string.Equals(tag.ItemId.Trim(), normalized, System.StringComparison.OrdinalIgnoreCase))
                continue;

            items.RemoveAt(i);
            PickableItem returnedPickable = item.GetComponent<PickableItem>();
            if (returnedPickable != null)
            {
                returnedPickable.IsPickable = true;
                GameSaveState.UnmarkInteractableCollected(returnedPickable.GetSaveId());
            }
            item.SetActive(true);
            OnInventoryChanged?.Invoke();
            return item;
        }

        return null;
    }

    // ── Equip integration ────────────────────────────────────────────

    /// <summary>
    /// Retrieve an item from the backpack by slot index and equip it to the
    /// player's hand via <see cref="ThrowController"/>.
    /// 
    /// Call this from your backpack UI slot button's OnClick handler.
    /// </summary>
    public void EquipFromBackpack(int slotIndex)
    {
        GameObject item = RetrieveItem(slotIndex); // re-enables the GameObject
        if (item == null)
        {
            Debug.LogWarning($"[BackpackController] EquipFromBackpack: invalid index {slotIndex}.");
            return;
        }

        // Re-allow world pickup detection now that it's out of the backpack
        PickableItem pi = item.GetComponent<PickableItem>();
        if (pi != null) pi.IsPickable = false; // still held in hand, not free in world

        // Hand off to ThrowController so it becomes a held item at HoldPoint
        ThrowController throwCtrl = GetComponent<ThrowController>();
        if (throwCtrl != null)
        {
            Rigidbody rb = item.GetComponent<Rigidbody>();
            if (rb != null)
            {
                throwCtrl.HoldItem(rb);
                LogVerbose($"[BackpackController] Equipped {item.name} from backpack to hand.");
            }
            else
            {
                Debug.LogWarning($"[BackpackController] {item.name} has no Rigidbody — placed in world instead.");
                item.transform.position = transform.position + transform.forward * 1f;
            }
        }
        else
        {
            Debug.LogWarning("[BackpackController] No ThrowController on Player — item placed in world.");
            item.transform.position = transform.position + transform.forward * 1f;
        }

        // Close backpack after equipping
        if (IsOpen) SetBackpackOpen(false);
    }
    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    private static void LogVerbose(string message)
    {
        Debug.Log(message);
    }
}
