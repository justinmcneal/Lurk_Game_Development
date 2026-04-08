using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runs at game start and populates the player's backpack with items
/// they purchased from the shop (fetched from the backend inventory API).
///
/// Setup:
///   1. Add this component to a persistent GameObject in the game scene
///      (e.g. the GameManager or the Player itself).
///   2. Assign all ShopItemData assets into the "Item Catalog" list.
///   3. The BackpackController is auto-found if not assigned.
///
/// Flow:
///   Start -> fetch /api/inventory -> spawn prefabs -> TryStoreItem into backpack
/// </summary>
public class InventoryPreloader : MonoBehaviour
{
    private const string ItemIdFlashlight = "flashlight";
    private const string ItemIdMedkit = "medkit";
    private const string ItemIdOxygenSmall = "oxygen_small";
    private const string ItemIdBatteryPack = "battery_pack";
    private static bool refreshRequested;

    public static void RequestInventoryRefresh()
    {
        refreshRequested = true;
    }

    [Header("Startup")]
    [Tooltip("How long to wait for AuthService + ShopAPIService to become ready.")]
    [SerializeField] private float dependencyReadyTimeoutSeconds = 8f;

    [Tooltip("How many times to retry loading inventory if the request fails.")]
    [SerializeField] private int inventoryFetchRetries = 3;

    [Tooltip("Delay between inventory fetch retries.")]
    [SerializeField] private float inventoryRetryDelaySeconds = 0.6f;

    [Header("Item Catalog")]
    [Tooltip("Drag all ShopItemData assets here (Item_Flashlight, Item_Medkit, etc.)")]
    [SerializeField] private ShopItemData[] itemCatalog;

    [Header("References")]
    [Tooltip("Player's BackpackController. Auto-found in scene if left blank.")]
    [SerializeField] private BackpackController backpack;

    void Start()
    {
        StartCoroutine(BootstrapAndLoadInventory());
    }

    private IEnumerator BootstrapAndLoadInventory()
    {
        bool shouldRefresh = refreshRequested;

        // Continue/save restore usually uses local saved state and should avoid backend reinjection.
        // Legacy saves (before shop-item logical save support) won't have that data, so allow a
        // backend preload fallback on continue for those cases.
        if (!shouldRefresh && (GameSaveState.ShouldRestoreForActiveScene() || GameSaveState.IsContinueLaunchForActiveScene()))
        {
            if (GameSaveState.HasSavedShopInventoryDataForActiveScene())
                yield break;
        }

        if (!shouldRefresh && GameSaveState.HasPendingSceneTransitionShopInventoryForActiveScene())
            yield break;

        // If refresh is requested during a continue flow (for example after a shop purchase),
        // let save restoration settle first so backend reconciliation adds missing items instead
        // of being immediately overwritten by restore.
        if (shouldRefresh && GameSaveState.ShouldRestoreForActiveScene())
        {
            yield return null;
            yield return null;
        }

        // Services can initialize slightly later than scene object Start().
        float elapsed = 0f;
        while (elapsed < dependencyReadyTimeoutSeconds)
        {
            AuthService auth = AuthService.Instance;
            ShopAPIService shopApi = ShopAPIService.Instance;

            if (auth != null && auth.IsLoggedIn && shopApi != null)
            {
                yield return LoadInventoryIntoBackpack();
                refreshRequested = false;
                yield break;
            }

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        Debug.LogWarning("[InventoryPreloader] Auth/Shop services were not ready in time; skipping inventory preload.");
    }

    private IEnumerator LoadInventoryIntoBackpack()
    {
        if (backpack == null)
            backpack = FindFirstObjectByType<BackpackController>();

        if (backpack == null)
        {
            Debug.LogWarning("[InventoryPreloader] No BackpackController found in scene!");
            yield break;
        }

        if (itemCatalog == null || itemCatalog.Length == 0)
        {
            Debug.LogWarning("[InventoryPreloader] Item Catalog is empty! Drag ShopItemData assets into the list.");
            yield break;
        }

        var lookup = new Dictionary<string, ShopItemData>();
        foreach (ShopItemData data in itemCatalog)
        {
            if (data != null && !string.IsNullOrEmpty(data.itemId))
                lookup[data.itemId] = data;
        }

        List<InventoryItem> inventory = null;
        string lastInventoryError = null;

        for (int attempt = 1; attempt <= Mathf.Max(1, inventoryFetchRetries); attempt++)
        {
            bool done = false;
            lastInventoryError = null;

            ShopAPIService.Instance.GetInventory(
                items =>
                {
                    inventory = items;
                    done = true;
                },
                error =>
                {
                    lastInventoryError = error;
                    done = true;
                }
            );

            yield return new WaitUntil(() => done);

            if (lastInventoryError == null)
                break;

            Debug.LogWarning($"[InventoryPreloader] Inventory fetch attempt {attempt}/{inventoryFetchRetries} failed: {lastInventoryError}");

            if (attempt < inventoryFetchRetries)
                yield return new WaitForSecondsRealtime(Mathf.Max(0f, inventoryRetryDelaySeconds));
        }

        if (lastInventoryError != null)
        {
            Debug.LogWarning("[InventoryPreloader] Falling back to /inventory/owned because /inventory failed.");
            yield return PreloadFromOwnedItemIds(lookup);
            yield break;
        }

        if (inventory == null || inventory.Count == 0)
        {
            Debug.Log("[InventoryPreloader] Inventory is empty - trying owned-item fallback.");
            yield return PreloadFromOwnedItemIds(lookup);
            yield break;
        }

        int spawned = 0;
        Dictionary<string, int> existingCounts = BuildExistingShopItemCounts();

        foreach (InventoryItem invItem in inventory)
        {
            if (!lookup.TryGetValue(invItem.itemId, out ShopItemData data))
            {
                Debug.LogWarning($"[InventoryPreloader] No ShopItemData for itemId: '{invItem.itemId}'. Add it to Item Catalog.");
                continue;
            }

            string normalizedItemId = NormalizeItemId(data.itemId);
            int targetCount = Mathf.Max(1, invItem.quantity);
            int currentCount = existingCounts.TryGetValue(normalizedItemId, out int countInScene) ? countInScene : 0;
            int toSpawn = Mathf.Max(0, targetCount - currentCount);

            for (int i = 0; i < toSpawn; i++)
            {
                if (!backpack.HasRoom)
                {
                    Debug.LogWarning("[InventoryPreloader] Backpack is full - some items could not be loaded.");
                    break;
                }

                GameObject instance = SpawnItemInstance(data);
                if (instance == null)
                {
                    Debug.LogWarning($"[InventoryPreloader] Could not spawn item '{data.itemId}' (no prefab and no fallback).");
                    continue;
                }

                EnsureItemReadyForBackpack(instance, data.itemId);
                if (!backpack.TryStoreItem(instance))
                {
                    Destroy(instance);
                    break;
                }

                if (existingCounts.TryGetValue(normalizedItemId, out int tracked))
                    existingCounts[normalizedItemId] = tracked + 1;
                else
                    existingCounts[normalizedItemId] = 1;

                spawned++;
            }
        }

        Debug.Log($"[InventoryPreloader] Preloaded {spawned} item(s) into backpack.");
    }

    public void RefreshInventory()
    {
        StartCoroutine(LoadInventoryIntoBackpack());
    }

    private IEnumerator PreloadFromOwnedItemIds(Dictionary<string, ShopItemData> lookup)
    {
        List<string> ownedItemIds = null;
        string errorMessage = null;
        bool done = false;

        ShopAPIService.Instance.GetOwnedItemIds(
            ids =>
            {
                ownedItemIds = ids;
                done = true;
            },
            error =>
            {
                errorMessage = error;
                done = true;
            }
        );

        yield return new WaitUntil(() => done);

        if (errorMessage != null)
        {
            Debug.LogWarning($"[InventoryPreloader] Owned-item fallback failed: {errorMessage}");
            yield break;
        }

        if (ownedItemIds == null || ownedItemIds.Count == 0)
        {
            Debug.Log("[InventoryPreloader] No owned items found in fallback.");
            yield break;
        }

        Dictionary<string, int> targetCounts = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < ownedItemIds.Count; i++)
        {
            string itemId = ownedItemIds[i];
            string normalized = NormalizeItemId(itemId);
            if (string.IsNullOrWhiteSpace(normalized))
                continue;

            if (targetCounts.TryGetValue(normalized, out int count))
                targetCounts[normalized] = count + 1;
            else
                targetCounts[normalized] = 1;
        }

        int spawned = 0;
        Dictionary<string, int> existingCounts = BuildExistingShopItemCounts();
        foreach (KeyValuePair<string, int> entry in targetCounts)
        {
            string itemId = entry.Key;
            if (!lookup.TryGetValue(itemId, out ShopItemData data))
            {
                Debug.LogWarning($"[InventoryPreloader] Owned item '{itemId}' is missing from Item Catalog.");
                continue;
            }

            int currentCount = existingCounts.TryGetValue(itemId, out int sceneCount) ? sceneCount : 0;
            int toSpawn = Mathf.Max(0, entry.Value - currentCount);

            for (int i = 0; i < toSpawn; i++)
            {
                if (!backpack.HasRoom)
                {
                    Debug.LogWarning("[InventoryPreloader] Backpack is full - some owned items could not be loaded.");
                    break;
                }

                GameObject instance = SpawnItemInstance(data);
                if (instance == null)
                {
                    Debug.LogWarning($"[InventoryPreloader] Could not spawn item '{data.itemId}' (no prefab and no fallback).");
                    continue;
                }

                EnsureItemReadyForBackpack(instance, data.itemId);
                if (!backpack.TryStoreItem(instance))
                {
                    Destroy(instance);
                    break;
                }

                if (existingCounts.TryGetValue(itemId, out int tracked))
                    existingCounts[itemId] = tracked + 1;
                else
                    existingCounts[itemId] = 1;

                spawned++;
            }
        }

        Debug.Log($"[InventoryPreloader] Fallback preloaded {spawned} owned item(s) into backpack.");
    }

    public static GameObject SpawnItemInstance(ShopItemData data)
    {
        if (data == null)
            return null;

        if (data.itemPrefab != null)
            return UnityEngine.Object.Instantiate(data.itemPrefab, Vector3.zero, Quaternion.identity);

        return CreateFallbackItemInstance(data.itemId);
    }

    private void EnsureSavedRuntimeItemsExist()
    {
        if (itemCatalog == null || itemCatalog.Length == 0)
            return;

        Dictionary<string, ShopItemData> lookup = BuildCatalogLookup();
        if (lookup.Count == 0)
            return;

        List<string> savedIds = new List<string>();
        if (GameSaveState.TryGetSavedBackpackItemIds(out List<string> backpackIds) && backpackIds != null)
            savedIds.AddRange(backpackIds);

        if (GameSaveState.TryGetSavedHeldItemId(out string heldItemId) && !string.IsNullOrWhiteSpace(heldItemId))
            savedIds.Add(heldItemId);

        if (savedIds.Count == 0)
            return;

        for (int i = 0; i < savedIds.Count; i++)
        {
            string saveId = savedIds[i];
            if (string.IsNullOrWhiteSpace(saveId) || HasPickableWithSaveId(saveId))
                continue;

            if (!TryInferItemIdFromSaveId(saveId, out string itemId))
                continue;

            if (!lookup.TryGetValue(itemId, out ShopItemData data) || data == null)
                continue;

            GameObject instance = SpawnItemInstance(data);
            if (instance == null)
                continue;

            EnsureItemReadyForBackpack(instance, itemId);

            PickableItem pickable = instance.GetComponent<PickableItem>();
            if (pickable != null && TryExtractPersistentId(saveId, out string persistentId))
                pickable.AssignPersistentId(persistentId);
        }
    }

    private Dictionary<string, ShopItemData> BuildCatalogLookup()
    {
        Dictionary<string, ShopItemData> lookup = new Dictionary<string, ShopItemData>(System.StringComparer.OrdinalIgnoreCase);

        if (itemCatalog == null)
            return lookup;

        for (int i = 0; i < itemCatalog.Length; i++)
        {
            ShopItemData data = itemCatalog[i];
            if (data == null || string.IsNullOrWhiteSpace(data.itemId))
                continue;

            lookup[data.itemId] = data;
        }

        return lookup;
    }

    private static bool HasPickableWithSaveId(string saveId)
    {
        PickableItem[] allPickables = UnityEngine.Object.FindObjectsByType<PickableItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allPickables.Length; i++)
        {
            PickableItem pickable = allPickables[i];
            if (pickable == null)
                continue;

            if (string.Equals(pickable.GetSaveId(), saveId, System.StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool TryExtractPersistentId(string saveId, out string persistentId)
    {
        persistentId = string.Empty;
        if (string.IsNullOrWhiteSpace(saveId))
            return false;

        int markerIndex = saveId.IndexOf(":pickable:", System.StringComparison.Ordinal);
        if (markerIndex < 0)
            return false;

        persistentId = saveId.Substring(markerIndex + 10);
        return !string.IsNullOrWhiteSpace(persistentId);
    }

    private static bool TryInferItemIdFromSaveId(string saveId, out string itemId)
    {
        itemId = string.Empty;
        if (string.IsNullOrWhiteSpace(saveId))
            return false;

        string normalized = saveId.ToLowerInvariant();
        if (normalized.Contains("flashlight"))
        {
            itemId = ItemIdFlashlight;
            return true;
        }

        if (normalized.Contains("medkit"))
        {
            itemId = ItemIdMedkit;
            return true;
        }

        if (normalized.Contains("oxygen"))
        {
            itemId = ItemIdOxygenSmall;
            return true;
        }

        if (normalized.Contains("battery"))
        {
            itemId = ItemIdBatteryPack;
            return true;
        }

        return false;
    }

    public static void EnsureItemReadyForBackpack(GameObject instance, string itemId)
    {
        if (instance == null)
            return;

        Rigidbody rb = instance.GetComponent<Rigidbody>();
        if (rb == null)
            rb = instance.AddComponent<Rigidbody>();
        rb.mass = Mathf.Max(0.1f, rb.mass);

        PickableItem pickable = instance.GetComponent<PickableItem>();
        if (pickable == null)
            pickable = instance.AddComponent<PickableItem>();

        if (string.IsNullOrWhiteSpace(pickable.DisplayName) || string.Equals(pickable.DisplayName, "Item", System.StringComparison.OrdinalIgnoreCase))
            pickable.DisplayName = GetDisplayNameForItemId(itemId);

        if (!string.IsNullOrWhiteSpace(itemId))
        {
            ShopOwnedItemTag tag = instance.GetComponent<ShopOwnedItemTag>();
            if (tag == null)
                tag = instance.AddComponent<ShopOwnedItemTag>();

            tag.SetItemId(itemId);
        }
    }

    public static bool TrySpawnItemByItemId(string itemId, out GameObject instance)
    {
        instance = null;
        if (string.IsNullOrWhiteSpace(itemId))
            return false;

        if (!TryResolveItemDataById(itemId, out ShopItemData data) || data == null)
            return false;

        instance = SpawnItemInstance(data);
        if (instance == null)
            return false;

        EnsureItemReadyForBackpack(instance, itemId);
        return true;
    }

    private static bool TryResolveItemDataById(string itemId, out ShopItemData data)
    {
        data = null;
        string normalized = itemId.Trim();

        // Use the scene's InventoryPreloader catalog as the runtime source of truth.
        InventoryPreloader[] preloaders = UnityEngine.Object.FindObjectsByType<InventoryPreloader>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int p = 0; p < preloaders.Length; p++)
        {
            InventoryPreloader preloader = preloaders[p];
            if (preloader == null || preloader.itemCatalog == null)
                continue;

            for (int i = 0; i < preloader.itemCatalog.Length; i++)
            {
                ShopItemData candidate = preloader.itemCatalog[i];
                if (candidate == null || string.IsNullOrWhiteSpace(candidate.itemId))
                    continue;

                if (string.Equals(candidate.itemId, normalized, System.StringComparison.OrdinalIgnoreCase))
                {
                    data = candidate;
                    return true;
                }
            }
        }

        ShopItemRegistry[] registries = Resources.FindObjectsOfTypeAll<ShopItemRegistry>();
        for (int r = 0; r < registries.Length; r++)
        {
            ShopItemRegistry registry = registries[r];
            if (registry == null || registry.items == null)
                continue;

            for (int i = 0; i < registry.items.Length; i++)
            {
                ShopItemData candidate = registry.items[i];
                if (candidate == null || string.IsNullOrWhiteSpace(candidate.itemId))
                    continue;

                if (string.Equals(candidate.itemId, normalized, System.StringComparison.OrdinalIgnoreCase))
                {
                    data = candidate;
                    return true;
                }
            }
        }

        ShopItemData[] loadedItems = Resources.FindObjectsOfTypeAll<ShopItemData>();
        for (int i = 0; i < loadedItems.Length; i++)
        {
            ShopItemData candidate = loadedItems[i];
            if (candidate == null || string.IsNullOrWhiteSpace(candidate.itemId))
                continue;

            if (string.Equals(candidate.itemId, normalized, System.StringComparison.OrdinalIgnoreCase))
            {
                data = candidate;
                return true;
            }
        }

        return false;
    }

    private static GameObject CreateFallbackItemInstance(string itemId)
    {
        switch (itemId)
        {
            case ItemIdMedkit:
                return CreateConsumableFallback(itemId, "Medkit", new Color(0.8f, 0.2f, 0.2f), ShopConsumableItem.ConsumableEffectType.Heal, 35f);

            case ItemIdOxygenSmall:
                return CreateConsumableFallback(itemId, "Small Oxygen", new Color(0.25f, 0.75f, 1f), ShopConsumableItem.ConsumableEffectType.RestoreOxygen, 45f);

            case ItemIdBatteryPack:
                return CreateConsumableFallback(itemId, "Battery Pack", new Color(0.95f, 0.75f, 0.2f), ShopConsumableItem.ConsumableEffectType.BoostSpeed, 12f);

            default:
                return null;
        }
    }

    private static GameObject CreateConsumableFallback(
        string itemId,
        string displayName,
        Color tint,
        ShopConsumableItem.ConsumableEffectType effectType,
        float amount)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = $"Shop_{itemId}";
        go.transform.position = Vector3.zero;
        go.transform.localScale = new Vector3(0.22f, 0.22f, 0.22f);

        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer != null && renderer.material != null)
            renderer.material.color = tint;

        Rigidbody rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.5f;

        PickableItem pickable = go.AddComponent<PickableItem>();
        pickable.DisplayName = displayName;
        pickable.IsPickable = true;

        ShopConsumableItem consumable = go.AddComponent<ShopConsumableItem>();
        consumable.Configure(effectType, amount);

        return go;
    }

    private static string GetDisplayNameForItemId(string itemId)
    {
        switch (itemId)
        {
            case ItemIdFlashlight:
                return "Flashlight";
            case ItemIdMedkit:
                return "Medkit";
            case ItemIdOxygenSmall:
                return "Small Oxygen";
            case ItemIdBatteryPack:
                return "Battery Pack";
            default:
                return string.IsNullOrWhiteSpace(itemId) ? "Item" : itemId;
        }
    }

    private static Dictionary<string, int> BuildExistingShopItemCounts()
    {
        Dictionary<string, int> counts = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
        ShopOwnedItemTag[] taggedItems = UnityEngine.Object.FindObjectsByType<ShopOwnedItemTag>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < taggedItems.Length; i++)
        {
            ShopOwnedItemTag tag = taggedItems[i];
            if (tag == null || string.IsNullOrWhiteSpace(tag.ItemId))
                continue;

            string normalized = NormalizeItemId(tag.ItemId);
            if (string.IsNullOrWhiteSpace(normalized))
                continue;

            if (counts.TryGetValue(normalized, out int current))
                counts[normalized] = current + 1;
            else
                counts[normalized] = 1;
        }

        return counts;
    }

    private static string NormalizeItemId(string itemId)
    {
        return string.IsNullOrWhiteSpace(itemId)
            ? string.Empty
            : itemId.Trim().ToLowerInvariant();
    }
}
