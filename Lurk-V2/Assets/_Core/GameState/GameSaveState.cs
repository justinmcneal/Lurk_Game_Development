using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public static class GameSaveState
{
    public const string SaveExistsKey = "Game_SaveExists";
    public const string SaveSceneKey = "Game_SaveScene";
    private const string LaunchModeKey = "Game_LaunchMode";
    private const int LaunchModeUnknown = 0;
    private const int LaunchModeNewGame = 1;
    private const int LaunchModeContinue = 2;
    private const int LaunchModeTutorial = 3;
    private const string SavePlayerPosXKey = "Game_Save_PlayerPosX";
    private const string SavePlayerPosYKey = "Game_Save_PlayerPosY";
    private const string SavePlayerPosZKey = "Game_Save_PlayerPosZ";
    private const string SavePlayerYawKey = "Game_Save_PlayerYaw";
    private const string SaveOxygenCurrentKey = "Game_Save_OxygenCurrent";
    private const string SaveOxygenMaxKey = "Game_Save_OxygenMax";
    private const string SaveOxygenTanksKey = "Game_Save_OxygenTanks";
    private const string SaveHasRuntimeStateKey = "Game_Save_HasRuntimeState";
    private const string SaveCollectedTankIdsKey = "Game_Save_CollectedTankIds";
    private const string SaveCollectedInteractableIdsKey = "Game_Save_CollectedInteractableIds";
    private const string SaveBackpackItemIdsKey = "Game_Save_BackpackItemIds";
    private const string SaveBackpackShopItemIdsKey = "Game_Save_BackpackShopItemIds";
    private const string SaveWorldPickablePosesKey = "Game_Save_WorldPickablePoses";
    private const string SaveHeldItemIdKey = "Game_Save_HeldItemId";
    private const string SaveHeldShopItemIdKey = "Game_Save_HeldShopItemId";
    private const string TransitionSceneKey = "Game_TransitionScene";
    private const string TransitionBackpackShopItemIdsKey = "Game_Transition_BackpackShopItemIds";
    private const string TransitionHeldShopItemIdKey = "Game_Transition_HeldShopItemId";
    private const string RuntimeGuardSnapshotKey = "Game_RuntimeGuardSnapshot";
    private const string RuntimeGuardActiveKey = "Game_RuntimeGuardActive";
    private const string TutorialSceneName = "TutorialScene";
    private const float MinSavableWorldY = -25f;
    private static bool suppressAutoSaveOnQuit;

    [System.Serializable]
    private class SavedPickablePose
    {
        public int version;
        public string id;
        public string shopItemId;
        public string objectName;
        public string displayName;
        public bool active;
        public bool pickable;
        public bool kinematic;
        public float px;
        public float py;
        public float pz;
        public float rx;
        public float ry;
        public float rz;
        public float rw;
    }

    [System.Serializable]
    private class SavedPickablePoseCollection
    {
        public List<SavedPickablePose> items = new List<SavedPickablePose>();
    }

    [System.Serializable]
    private class RuntimeSaveSnapshot
    {
        public bool hasSaveExists;
        public int saveExists;
        public bool hasLaunchMode;
        public int launchMode;
        public bool hasSaveScene;
        public string saveScene;
        public bool hasPlayerPosX;
        public float playerPosX;
        public bool hasPlayerPosY;
        public float playerPosY;
        public bool hasPlayerPosZ;
        public float playerPosZ;
        public bool hasPlayerYaw;
        public float playerYaw;
        public bool hasOxygenCurrent;
        public float oxygenCurrent;
        public bool hasOxygenMax;
        public float oxygenMax;
        public bool hasOxygenTanks;
        public int oxygenTanks;
        public bool hasRuntimeState;
        public int runtimeState;
        public bool hasCollectedTankIds;
        public string collectedTankIds;
        public bool hasCollectedInteractableIds;
        public string collectedInteractableIds;
        public bool hasBackpackItemIds;
        public string backpackItemIds;
        public bool hasBackpackShopItemIds;
        public string backpackShopItemIds;
        public bool hasWorldPickablePoses;
        public string worldPickablePoses;
        public bool hasHeldItemId;
        public string heldItemId;
        public bool hasHeldShopItemId;
        public string heldShopItemId;
    }

    public static void MarkCurrentSceneAsSave()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (!IsSceneSavable(sceneName))
            return;

        PlayerPrefs.SetInt(SaveExistsKey, 1);
        PlayerPrefs.SetString(SaveSceneKey, sceneName);
        PlayerPrefs.Save();
    }

    public static void SetLaunchModeNewGame()
    {
        suppressAutoSaveOnQuit = false;
        PlayerPrefs.SetInt(LaunchModeKey, LaunchModeNewGame);
        PlayerPrefs.Save();
    }

    public static void SetLaunchModeContinue()
    {
        suppressAutoSaveOnQuit = false;
        PlayerPrefs.SetInt(LaunchModeKey, LaunchModeContinue);
        PlayerPrefs.Save();
    }

    public static void SetLaunchModeTutorial()
    {
        suppressAutoSaveOnQuit = false;
        PlayerPrefs.SetInt(LaunchModeKey, LaunchModeTutorial);
        PlayerPrefs.Save();
    }

    public static void SuppressAutoSaveOnQuit()
    {
        suppressAutoSaveOnQuit = true;
    }

    public static void AllowAutoSaveOnQuit()
    {
        suppressAutoSaveOnQuit = false;
    }

    public static bool IsAutoSaveOnQuitSuppressed()
    {
        return suppressAutoSaveOnQuit;
    }

    public static void BeginUnsavedSessionGuard()
    {
        if (!HasSave())
            return;

        // Always refresh guard snapshot for the new session.
        // This avoids stale rollback state if the previous session exited unexpectedly.
        RuntimeSaveSnapshot snapshot = CreateRuntimeSnapshot();
        PlayerPrefs.SetString(RuntimeGuardSnapshotKey, JsonUtility.ToJson(snapshot));
        PlayerPrefs.SetInt(RuntimeGuardActiveKey, 1);
        PlayerPrefs.Save();
    }

    public static void CommitUnsavedSessionChanges()
    {
        PlayerPrefs.DeleteKey(RuntimeGuardSnapshotKey);
        PlayerPrefs.DeleteKey(RuntimeGuardActiveKey);
        PlayerPrefs.Save();
    }

    public static void DiscardUnsavedSessionChanges()
    {
        if (PlayerPrefs.GetInt(RuntimeGuardActiveKey, 0) != 1)
            return;

        string raw = PlayerPrefs.GetString(RuntimeGuardSnapshotKey, string.Empty);
        if (string.IsNullOrWhiteSpace(raw))
        {
            CommitUnsavedSessionChanges();
            return;
        }

        RuntimeSaveSnapshot snapshot;
        try
        {
            snapshot = JsonUtility.FromJson<RuntimeSaveSnapshot>(raw);
        }
        catch
        {
            CommitUnsavedSessionChanges();
            return;
        }

        if (snapshot == null)
        {
            CommitUnsavedSessionChanges();
            return;
        }

        RestoreRuntimeSnapshot(snapshot);
        CommitUnsavedSessionChanges();
    }

    public static void CaptureRuntimeState()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (!IsSceneSavable(sceneName))
            return;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            Vector3 p = player.transform.position;
            PlayerPrefs.SetFloat(SavePlayerPosXKey, p.x);
            PlayerPrefs.SetFloat(SavePlayerPosYKey, p.y);
            PlayerPrefs.SetFloat(SavePlayerPosZKey, p.z);
            PlayerPrefs.SetFloat(SavePlayerYawKey, player.transform.eulerAngles.y);
        }

        OxygenManager oxygen = Object.FindFirstObjectByType<OxygenManager>();
        if (oxygen != null)
        {
            PlayerPrefs.SetFloat(SaveOxygenCurrentKey, oxygen.CurrentOxygen);
            PlayerPrefs.SetFloat(SaveOxygenMaxKey, oxygen.MaxOxygen);
            PlayerPrefs.SetInt(SaveOxygenTanksKey, oxygen.TanksCollected);
        }

        BackpackController backpack = player != null ? player.GetComponent<BackpackController>() : null;
        if (backpack != null)
        {
            SaveBackpackItemIds(backpack.GetSavableItemIds());
            SaveBackpackShopItemIds(backpack.GetSavableShopItemIds());
        }
        else
        {
            PlayerPrefs.DeleteKey(SaveBackpackItemIdsKey);
            PlayerPrefs.DeleteKey(SaveBackpackShopItemIdsKey);
        }

        ThrowController throwController = player != null ? player.GetComponent<ThrowController>() : null;
        string heldItemSaveId = throwController != null ? throwController.GetHeldItemSaveId() : string.Empty;
        if (string.IsNullOrWhiteSpace(heldItemSaveId))
            PlayerPrefs.DeleteKey(SaveHeldItemIdKey);
        else
            PlayerPrefs.SetString(SaveHeldItemIdKey, heldItemSaveId);

        string heldShopItemId = throwController != null ? throwController.GetHeldShopItemId() : string.Empty;
        if (string.IsNullOrWhiteSpace(heldShopItemId))
            PlayerPrefs.DeleteKey(SaveHeldShopItemIdKey);
        else
            PlayerPrefs.SetString(SaveHeldShopItemIdKey, heldShopItemId);

        SaveWorldPickablePoses(backpack, throwController);

        PlayerPrefs.SetInt(SaveHasRuntimeStateKey, 1);
        PlayerPrefs.Save();
    }

    public static void ClearSave()
    {
        PlayerPrefs.SetInt(SaveExistsKey, 0);
        PlayerPrefs.SetInt(LaunchModeKey, LaunchModeUnknown);
        PlayerPrefs.DeleteKey(SaveSceneKey);
        PlayerPrefs.DeleteKey(SavePlayerPosXKey);
        PlayerPrefs.DeleteKey(SavePlayerPosYKey);
        PlayerPrefs.DeleteKey(SavePlayerPosZKey);
        PlayerPrefs.DeleteKey(SavePlayerYawKey);
        PlayerPrefs.DeleteKey(SaveOxygenCurrentKey);
        PlayerPrefs.DeleteKey(SaveOxygenMaxKey);
        PlayerPrefs.DeleteKey(SaveOxygenTanksKey);
        PlayerPrefs.DeleteKey(SaveHasRuntimeStateKey);
        PlayerPrefs.DeleteKey(SaveCollectedTankIdsKey);
        PlayerPrefs.DeleteKey(SaveCollectedInteractableIdsKey);
        PlayerPrefs.DeleteKey(SaveBackpackItemIdsKey);
        PlayerPrefs.DeleteKey(SaveBackpackShopItemIdsKey);
        PlayerPrefs.DeleteKey(SaveWorldPickablePosesKey);
        PlayerPrefs.DeleteKey(SaveHeldItemIdKey);
        PlayerPrefs.DeleteKey(SaveHeldShopItemIdKey);
        ClearPendingSceneTransitionShopInventory();
        PlayerPrefs.Save();
    }

    public static void PrepareShopInventoryCarryover(string targetSceneName)
    {
        ClearPendingSceneTransitionShopInventory();

        if (string.IsNullOrWhiteSpace(targetSceneName) || !IsSceneSavable(targetSceneName))
        {
            PlayerPrefs.Save();
            return;
        }

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        BackpackController backpack = player != null ? player.GetComponent<BackpackController>() : null;
        ThrowController throwController = player != null ? player.GetComponent<ThrowController>() : null;

        List<string> backpackShopItemIds = backpack != null
            ? backpack.GetSavableShopItemIds()
            : null;

        string heldShopItemId = throwController != null
            ? throwController.GetHeldShopItemId()
            : string.Empty;

        bool hasBackpackItems = backpackShopItemIds != null && backpackShopItemIds.Count > 0;
        bool hasHeldItem = !string.IsNullOrWhiteSpace(heldShopItemId);
        if (!hasBackpackItems && !hasHeldItem)
        {
            PlayerPrefs.Save();
            return;
        }

        PlayerPrefs.SetString(TransitionSceneKey, targetSceneName);

        if (hasBackpackItems)
            PlayerPrefs.SetString(TransitionBackpackShopItemIdsKey, string.Join("|", backpackShopItemIds));

        if (hasHeldItem)
            PlayerPrefs.SetString(TransitionHeldShopItemIdKey, heldShopItemId.Trim().ToLowerInvariant());

        PlayerPrefs.Save();
    }

    public static bool HasSave()
    {
        return PlayerPrefs.GetInt(SaveExistsKey, 0) == 1;
    }

    public static string GetSavedScene(string fallbackScene)
    {
        string saved = PlayerPrefs.GetString(SaveSceneKey, string.Empty);
        if (string.IsNullOrWhiteSpace(saved))
            return fallbackScene;

        if (!IsSceneSavable(saved))
            return fallbackScene;

        return Application.CanStreamedLevelBeLoaded(saved) ? saved : fallbackScene;
    }

    public static bool ShouldRestoreForActiveScene()
    {
        if (!HasSave())
            return false;

        if (PlayerPrefs.GetInt(LaunchModeKey, LaunchModeUnknown) != LaunchModeContinue)
            return false;

        if (PlayerPrefs.GetInt(SaveHasRuntimeStateKey, 0) != 1)
            return false;

        string savedScene = PlayerPrefs.GetString(SaveSceneKey, string.Empty);
        if (string.IsNullOrWhiteSpace(savedScene))
            return false;

        if (!IsSceneSavable(savedScene))
            return false;

        return string.Equals(SceneManager.GetActiveScene().name, savedScene, System.StringComparison.OrdinalIgnoreCase);
    }

    public static string GetRestoreDebugSummaryForActiveScene()
    {
        string activeScene = SceneManager.GetActiveScene().name;
        bool hasSave = HasSave();
        int launchMode = PlayerPrefs.GetInt(LaunchModeKey, LaunchModeUnknown);
        int hasRuntimeState = PlayerPrefs.GetInt(SaveHasRuntimeStateKey, 0);
        string savedScene = PlayerPrefs.GetString(SaveSceneKey, string.Empty);
        bool savedSceneIsSavable = IsSceneSavable(savedScene);
        bool sceneMatches = !string.IsNullOrWhiteSpace(savedScene) &&
            string.Equals(activeScene, savedScene, System.StringComparison.OrdinalIgnoreCase);

        return $"hasSave={hasSave}, launchMode={launchMode}, hasRuntimeState={hasRuntimeState}, " +
               $"activeScene='{activeScene}', savedScene='{savedScene}', " +
               $"savedSceneSavable={savedSceneIsSavable}, sceneMatches={sceneMatches}, " +
               $"shouldRestore={ShouldRestoreForActiveScene()}";
    }

    public static bool IsContinueLaunchForActiveScene()
    {
        if (!HasSave())
            return false;

        if (PlayerPrefs.GetInt(LaunchModeKey, LaunchModeUnknown) != LaunchModeContinue)
            return false;

        string savedScene = PlayerPrefs.GetString(SaveSceneKey, string.Empty);
        if (string.IsNullOrWhiteSpace(savedScene))
            return false;

        if (!IsSceneSavable(savedScene))
            return false;

        return string.Equals(SceneManager.GetActiveScene().name, savedScene, System.StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryGetSavedPlayerPose(out Vector3 position, out float yaw)
    {
        position = Vector3.zero;
        yaw = 0f;

        if (!ShouldRestoreForActiveScene())
            return false;

        if (!PlayerPrefs.HasKey(SavePlayerPosXKey) || !PlayerPrefs.HasKey(SavePlayerPosYKey) || !PlayerPrefs.HasKey(SavePlayerPosZKey))
            return false;

        position = new Vector3(
            PlayerPrefs.GetFloat(SavePlayerPosXKey),
            PlayerPrefs.GetFloat(SavePlayerPosYKey),
            PlayerPrefs.GetFloat(SavePlayerPosZKey));
        yaw = PlayerPrefs.GetFloat(SavePlayerYawKey, 0f);
        return true;
    }

    public static bool TryGetSavedOxygen(out float current, out float max, out int tanksCollected)
    {
        current = 0f;
        max = 0f;
        tanksCollected = 0;

        if (!ShouldRestoreForActiveScene())
            return false;

        if (!PlayerPrefs.HasKey(SaveOxygenCurrentKey))
            return false;

        current = PlayerPrefs.GetFloat(SaveOxygenCurrentKey, 0f);
        max = PlayerPrefs.GetFloat(SaveOxygenMaxKey, current);
        tanksCollected = PlayerPrefs.GetInt(SaveOxygenTanksKey, 0);
        return true;
    }

    public static bool TryGetSavedBackpackItemIds(out List<string> itemIds)
    {
        itemIds = null;
        if (!ShouldRestoreForActiveScene())
            return false;

        string raw = PlayerPrefs.GetString(SaveBackpackItemIdsKey, string.Empty);
        if (string.IsNullOrWhiteSpace(raw))
        {
            itemIds = new List<string>();
            return true;
        }

        string[] parts = raw.Split('|');
        itemIds = new List<string>(parts.Length);
        for (int i = 0; i < parts.Length; i++)
        {
            string id = parts[i];
            if (!string.IsNullOrWhiteSpace(id))
                itemIds.Add(id);
        }

        return true;
    }

    public static bool TryGetSavedHeldItemId(out string heldItemSaveId)
    {
        heldItemSaveId = string.Empty;
        if (!ShouldRestoreForActiveScene())
            return false;

        heldItemSaveId = PlayerPrefs.GetString(SaveHeldItemIdKey, string.Empty);
        return true;
    }

    public static bool TryGetSavedBackpackShopItemIds(out List<string> itemIds)
    {
        itemIds = null;
        if (!ShouldRestoreForActiveScene())
            return false;

        string raw = PlayerPrefs.GetString(SaveBackpackShopItemIdsKey, string.Empty);
        if (string.IsNullOrWhiteSpace(raw))
        {
            itemIds = new List<string>();
            return true;
        }

        string[] parts = raw.Split('|');
        itemIds = new List<string>(parts.Length);
        for (int i = 0; i < parts.Length; i++)
        {
            string id = parts[i];
            if (!string.IsNullOrWhiteSpace(id))
                itemIds.Add(id.Trim().ToLowerInvariant());
        }

        return true;
    }

    public static bool TryGetSavedHeldShopItemId(out string heldShopItemId)
    {
        heldShopItemId = string.Empty;
        if (!ShouldRestoreForActiveScene())
            return false;

        heldShopItemId = PlayerPrefs.GetString(SaveHeldShopItemIdKey, string.Empty);
        return true;
    }

    public static bool HasSavedShopInventoryDataForActiveScene()
    {
        if (!ShouldRestoreForActiveScene())
            return false;

        return PlayerPrefs.HasKey(SaveBackpackShopItemIdsKey)
            || PlayerPrefs.HasKey(SaveHeldShopItemIdKey)
            || PlayerPrefs.HasKey(SaveWorldPickablePosesKey);
    }

    public static bool HasPendingSceneTransitionShopInventoryForActiveScene()
    {
        string targetScene = PlayerPrefs.GetString(TransitionSceneKey, string.Empty);
        if (string.IsNullOrWhiteSpace(targetScene))
            return false;

        if (!string.Equals(SceneManager.GetActiveScene().name, targetScene, System.StringComparison.OrdinalIgnoreCase))
            return false;

        return PlayerPrefs.HasKey(TransitionBackpackShopItemIdsKey)
            || PlayerPrefs.HasKey(TransitionHeldShopItemIdKey);
    }

    public static bool TryGetPendingSceneTransitionBackpackShopItemIdsForActiveScene(out List<string> itemIds)
    {
        itemIds = null;
        if (!HasPendingSceneTransitionShopInventoryForActiveScene())
            return false;

        string raw = PlayerPrefs.GetString(TransitionBackpackShopItemIdsKey, string.Empty);
        if (string.IsNullOrWhiteSpace(raw))
        {
            itemIds = new List<string>();
            return true;
        }

        string[] parts = raw.Split('|');
        itemIds = new List<string>(parts.Length);
        for (int i = 0; i < parts.Length; i++)
        {
            string id = parts[i];
            if (!string.IsNullOrWhiteSpace(id))
                itemIds.Add(id.Trim().ToLowerInvariant());
        }

        return true;
    }

    public static bool TryGetPendingSceneTransitionHeldShopItemIdForActiveScene(out string heldShopItemId)
    {
        heldShopItemId = string.Empty;
        if (!HasPendingSceneTransitionShopInventoryForActiveScene())
            return false;

        heldShopItemId = PlayerPrefs.GetString(TransitionHeldShopItemIdKey, string.Empty);
        return true;
    }

    public static void ClearPendingSceneTransitionShopInventory()
    {
        PlayerPrefs.DeleteKey(TransitionSceneKey);
        PlayerPrefs.DeleteKey(TransitionBackpackShopItemIdsKey);
        PlayerPrefs.DeleteKey(TransitionHeldShopItemIdKey);
    }

    public static void RestoreSavedWorldPickablePoses()
    {
        if (!ShouldRestoreForActiveScene())
            return;

        string raw = PlayerPrefs.GetString(SaveWorldPickablePosesKey, string.Empty);
        if (string.IsNullOrWhiteSpace(raw))
            return;

        SavedPickablePoseCollection saved;
        try
        {
            saved = JsonUtility.FromJson<SavedPickablePoseCollection>(raw);
        }
        catch
        {
            return;
        }

        if (saved == null || saved.items == null || saved.items.Count == 0)
            return;

        BackpackController backpack = Object.FindFirstObjectByType<BackpackController>(FindObjectsInactive.Include);
        HashSet<GameObject> backpackItems = CollectBackpackItemObjects(backpack);
        ThrowController throwController = Object.FindFirstObjectByType<ThrowController>();
        GameObject heldObject = throwController != null ? throwController.HeldItemObject : null;

        PickableItem[] allPickables = Object.FindObjectsByType<PickableItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Dictionary<string, List<PickableItem>> byId = new Dictionary<string, List<PickableItem>>(System.StringComparer.Ordinal);
        Dictionary<string, List<PickableItem>> byShopItemId = new Dictionary<string, List<PickableItem>>(System.StringComparer.OrdinalIgnoreCase);
        Dictionary<string, List<PickableItem>> byObjectName = new Dictionary<string, List<PickableItem>>(System.StringComparer.OrdinalIgnoreCase);
        Dictionary<string, List<PickableItem>> byDisplayName = new Dictionary<string, List<PickableItem>>(System.StringComparer.OrdinalIgnoreCase);
        HashSet<PickableItem> consumed = new HashSet<PickableItem>();
        int matchedById = 0;
        int matchedByShopItem = 0;
        int matchedByObjectName = 0;
        int matchedByDisplayName = 0;
        int matchedByNearest = 0;
        int unmatched = 0;

        for (int i = 0; i < allPickables.Length; i++)
        {
            PickableItem pickable = allPickables[i];
            if (pickable == null)
                continue;

            string id = pickable.GetSaveId();
            if (!string.IsNullOrWhiteSpace(id))
            {
                if (!byId.TryGetValue(id, out List<PickableItem> byIdList))
                {
                    byIdList = new List<PickableItem>();
                    byId[id] = byIdList;
                }

                byIdList.Add(pickable);
            }

            ShopOwnedItemTag tag = pickable.GetComponent<ShopOwnedItemTag>();
            if (tag != null && !string.IsNullOrWhiteSpace(tag.ItemId))
            {
                string key = tag.ItemId.Trim().ToLowerInvariant();
                if (!byShopItemId.TryGetValue(key, out List<PickableItem> shopList))
                {
                    shopList = new List<PickableItem>();
                    byShopItemId[key] = shopList;
                }

                shopList.Add(pickable);
            }

            string objectName = pickable.gameObject != null ? pickable.gameObject.name : string.Empty;
            if (!string.IsNullOrWhiteSpace(objectName))
            {
                if (!byObjectName.TryGetValue(objectName, out List<PickableItem> namedList))
                {
                    namedList = new List<PickableItem>();
                    byObjectName[objectName] = namedList;
                }

                namedList.Add(pickable);
            }

            string displayName = pickable.DisplayName;
            if (!string.IsNullOrWhiteSpace(displayName))
            {
                if (!byDisplayName.TryGetValue(displayName.Trim(), out List<PickableItem> displayList))
                {
                    displayList = new List<PickableItem>();
                    byDisplayName[displayName.Trim()] = displayList;
                }

                displayList.Add(pickable);
            }
        }

        for (int i = 0; i < saved.items.Count; i++)
        {
            SavedPickablePose pose = saved.items[i];
            if (pose == null || string.IsNullOrWhiteSpace(pose.id))
                continue;

            PickableItem pickable = null;
            string matchReason = string.Empty;
            if (byId.TryGetValue(pose.id, out List<PickableItem> idCandidates) &&
                idCandidates != null &&
                idCandidates.Count > 0)
            {
                pickable = SelectBestAvailableCandidateByPose(
                    idCandidates,
                    pose,
                    backpackItems,
                    heldObject,
                    consumed);

                if (pickable != null)
                    matchReason = "id";
            }

            if (pickable == null)
            {
                if (!string.IsNullOrWhiteSpace(pose.shopItemId))
                {
                    string shopKey = pose.shopItemId.Trim().ToLowerInvariant();
                    if (byShopItemId.TryGetValue(shopKey, out List<PickableItem> existingList) && existingList.Count > 0)
                    {
                        pickable = TakeFirstAvailable(existingList, consumed);
                        if (pickable != null)
                            matchReason = "shop";
                    }
                    else if (InventoryPreloader.TrySpawnItemByItemId(shopKey, out GameObject spawned) && spawned != null)
                    {
                        pickable = spawned.GetComponent<PickableItem>();
                        if (pickable != null)
                            matchReason = "shop_spawn";
                    }
                }
            }

            if (pickable == null)
            {
                string nameHint = pose.objectName;
                if (string.IsNullOrWhiteSpace(nameHint))
                    TryExtractObjectNameHintFromSaveId(pose.id, out nameHint);

                if (!string.IsNullOrWhiteSpace(nameHint) &&
                    byObjectName.TryGetValue(nameHint, out List<PickableItem> namedList))
                {
                    pickable = TakeFirstAvailable(namedList, consumed);
                    if (pickable != null)
                        matchReason = "object_name";
                }
            }

            if (pickable == null && !string.IsNullOrWhiteSpace(pose.displayName))
            {
                string displayKey = pose.displayName.Trim();
                if (byDisplayName.TryGetValue(displayKey, out List<PickableItem> displayList))
                {
                    pickable = TakeFirstAvailable(displayList, consumed);
                    if (pickable != null)
                        matchReason = "display_name";
                }
            }

            if (pickable == null)
            {
                pickable = FindClosestActiveUnconsumedPickable(
                    allPickables,
                    consumed,
                    new Vector3(pose.px, pose.py, pose.pz),
                    pose.objectName,
                    pose.displayName);
                if (pickable != null)
                    matchReason = "nearest";
            }

            if (pickable == null)
            {
                unmatched++;
                LogSaveTrace($"[GameSaveState] Unmatched world pose id='{pose.id}' object='{pose.objectName}' display='{pose.displayName}'.");
                continue;
            }

            switch (matchReason)
            {
                case "id":
                    matchedById++;
                    break;
                case "shop":
                case "shop_spawn":
                    matchedByShopItem++;
                    break;
                case "object_name":
                    matchedByObjectName++;
                    break;
                case "display_name":
                    matchedByDisplayName++;
                    break;
                case "nearest":
                    matchedByNearest++;
                    break;
            }

            GameObject go = pickable.gameObject;
            if (go == null)
                continue;

            ApplySavedPoseToPickable(pickable, pose, forcePickable: true);
            UnmarkInteractableCollected(pose.id);
            consumed.Add(pickable);

            LogSaveTrace(
                $"[GameSaveState] RestorePose id='{pose.id}' -> '{go.name}' via={matchReason} " +
                $"pickable={pickable.IsPickable} active={go.activeSelf} " +
                $"pos=({go.transform.position.x:F2},{go.transform.position.y:F2},{go.transform.position.z:F2})");
        }

        LogSaveTrace(
            $"[GameSaveState] Restored world pickables: total={saved.items.Count}, " +
            $"id={matchedById}, shop={matchedByShopItem}, object={matchedByObjectName}, " +
            $"display={matchedByDisplayName}, nearest={matchedByNearest}, unmatched={unmatched}.");

        EnforceSavedWorldPickablesById(saved, allPickables, backpackItems, heldObject);

        int activeNotPickable = 0;
        for (int i = 0; i < allPickables.Length; i++)
        {
            PickableItem item = allPickables[i];
            if (item == null || item.gameObject == null || !item.gameObject.activeInHierarchy)
                continue;

            if (item.gameObject == heldObject)
                continue;

            if (backpackItems.Contains(item.gameObject))
                continue;

            EnsurePickupDetectionCompatibility(item.gameObject);

            if (item.IsPickable)
                continue;

            item.IsPickable = true;
            activeNotPickable++;
            LogSaveTrace(
                $"[GameSaveState] ActiveButNotPickable id='{item.GetSaveId()}' name='{item.gameObject.name}' " +
                $"pos=({item.transform.position.x:F2},{item.transform.position.y:F2},{item.transform.position.z:F2})");
        }

        if (activeNotPickable > 0)
            LogSaveTrace($"[GameSaveState] Active-but-not-pickable count={activeNotPickable}");

        // On continue-launch, PickableItem.Start() skips the collected-check,
        // so items that belong in the backpack (marked collected) may still be
        // active. Deactivate them now that world poses have been restored.
        HashSet<string> savedWorldIds = new HashSet<string>(System.StringComparer.Ordinal);
        for (int i = 0; i < saved.items.Count; i++)
        {
            SavedPickablePose pose = saved.items[i];
            if (pose != null && !string.IsNullOrWhiteSpace(pose.id))
                savedWorldIds.Add(pose.id);
        }

        int collectedDeactivated = 0;
        for (int i = 0; i < allPickables.Length; i++)
        {
            PickableItem item = allPickables[i];
            if (item == null || item.gameObject == null || !item.gameObject.activeInHierarchy)
                continue;
            if (item.gameObject == heldObject)
                continue;
            if (backpackItems.Contains(item.gameObject))
                continue;

            string itemId = item.GetSaveId();
            if (string.IsNullOrWhiteSpace(itemId))
                continue;

            // If this item was NOT saved as a world pickable and IS marked
            // collected, it belongs in the backpack — deactivate it.
            if (!savedWorldIds.Contains(itemId) && IsInteractableCollected(itemId))
            {
                item.gameObject.SetActive(false);
                collectedDeactivated++;
                LogSaveTrace(
                    $"[GameSaveState] DeactivatedCollected id='{itemId}' name='{item.gameObject.name}'");
            }
        }

        if (collectedDeactivated > 0)
            LogSaveTrace($"[GameSaveState] Deactivated collected items count={collectedDeactivated}");
    }

    public static bool IsTankCollected(string tankId)
    {
        // Treat collected tank IDs as full runtime-restore state only.
        // This prevents stale collected tank flags from hiding tanks when a valid
        // runtime save is not being restored.
        if (!ShouldRestoreForActiveScene())
            return false;

        return IsCollectedFromStore(SaveCollectedTankIdsKey, tankId);
    }

    public static void MarkTankCollected(string tankId)
    {
        MarkCollectedInStore(SaveCollectedTankIdsKey, tankId);
    }

    public static bool IsInteractableCollected(string interactableId)
    {
        return IsCollectedFromStore(SaveCollectedInteractableIdsKey, interactableId);
    }

    public static void MarkInteractableCollected(string interactableId)
    {
        MarkCollectedInStore(SaveCollectedInteractableIdsKey, interactableId);
    }

    public static void UnmarkInteractableCollected(string interactableId)
    {
        if (string.IsNullOrWhiteSpace(interactableId))
            return;

        HashSet<string> ids = GetCollectedIds(SaveCollectedInteractableIdsKey);
        if (!ids.Remove(interactableId))
            return;

        SaveCollectedIds(SaveCollectedInteractableIdsKey, ids);
    }

    private static bool IsCollectedFromStore(string storeKey, string objectId)
    {
        if (string.IsNullOrWhiteSpace(objectId))
            return false;

        HashSet<string> ids = GetCollectedIds(storeKey);
        return ids.Contains(objectId);
    }

    private static void MarkCollectedInStore(string storeKey, string objectId)
    {
        if (string.IsNullOrWhiteSpace(objectId))
            return;

        HashSet<string> ids = GetCollectedIds(storeKey);
        if (!ids.Add(objectId))
            return;

        SaveCollectedIds(storeKey, ids);
    }

    private static HashSet<string> GetCollectedIds(string storeKey)
    {
        string raw = PlayerPrefs.GetString(storeKey, string.Empty);
        HashSet<string> ids = new HashSet<string>(System.StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(raw))
            return ids;

        string[] parts = raw.Split('|');
        for (int i = 0; i < parts.Length; i++)
        {
            string id = parts[i];
            if (!string.IsNullOrWhiteSpace(id))
                ids.Add(id);
        }

        return ids;
    }

    private static void SaveCollectedIds(string storeKey, HashSet<string> ids)
    {
        if (ids == null || ids.Count == 0)
        {
            PlayerPrefs.DeleteKey(storeKey);
            PlayerPrefs.Save();
            return;
        }

        string[] array = new string[ids.Count];
        ids.CopyTo(array);
        string packed = string.Join("|", array);
        PlayerPrefs.SetString(storeKey, packed);
        PlayerPrefs.Save();
    }

    private static void SaveBackpackItemIds(List<string> itemIds)
    {
        if (itemIds == null || itemIds.Count == 0)
        {
            PlayerPrefs.DeleteKey(SaveBackpackItemIdsKey);
            return;
        }

        string packed = string.Join("|", itemIds);
        PlayerPrefs.SetString(SaveBackpackItemIdsKey, packed);
    }

    private static void SaveBackpackShopItemIds(List<string> itemIds)
    {
        if (itemIds == null || itemIds.Count == 0)
        {
            PlayerPrefs.DeleteKey(SaveBackpackShopItemIdsKey);
            return;
        }

        string packed = string.Join("|", itemIds);
        PlayerPrefs.SetString(SaveBackpackShopItemIdsKey, packed);
    }

    private static RuntimeSaveSnapshot CreateRuntimeSnapshot()
    {
        RuntimeSaveSnapshot s = new RuntimeSaveSnapshot();

        s.hasSaveExists = PlayerPrefs.HasKey(SaveExistsKey);
        s.saveExists = PlayerPrefs.GetInt(SaveExistsKey, 0);
        s.hasLaunchMode = PlayerPrefs.HasKey(LaunchModeKey);
        s.launchMode = PlayerPrefs.GetInt(LaunchModeKey, 0);
        s.hasSaveScene = PlayerPrefs.HasKey(SaveSceneKey);
        s.saveScene = PlayerPrefs.GetString(SaveSceneKey, string.Empty);
        s.hasPlayerPosX = PlayerPrefs.HasKey(SavePlayerPosXKey);
        s.playerPosX = PlayerPrefs.GetFloat(SavePlayerPosXKey, 0f);
        s.hasPlayerPosY = PlayerPrefs.HasKey(SavePlayerPosYKey);
        s.playerPosY = PlayerPrefs.GetFloat(SavePlayerPosYKey, 0f);
        s.hasPlayerPosZ = PlayerPrefs.HasKey(SavePlayerPosZKey);
        s.playerPosZ = PlayerPrefs.GetFloat(SavePlayerPosZKey, 0f);
        s.hasPlayerYaw = PlayerPrefs.HasKey(SavePlayerYawKey);
        s.playerYaw = PlayerPrefs.GetFloat(SavePlayerYawKey, 0f);
        s.hasOxygenCurrent = PlayerPrefs.HasKey(SaveOxygenCurrentKey);
        s.oxygenCurrent = PlayerPrefs.GetFloat(SaveOxygenCurrentKey, 0f);
        s.hasOxygenMax = PlayerPrefs.HasKey(SaveOxygenMaxKey);
        s.oxygenMax = PlayerPrefs.GetFloat(SaveOxygenMaxKey, 0f);
        s.hasOxygenTanks = PlayerPrefs.HasKey(SaveOxygenTanksKey);
        s.oxygenTanks = PlayerPrefs.GetInt(SaveOxygenTanksKey, 0);
        s.hasRuntimeState = PlayerPrefs.HasKey(SaveHasRuntimeStateKey);
        s.runtimeState = PlayerPrefs.GetInt(SaveHasRuntimeStateKey, 0);
        s.hasCollectedTankIds = PlayerPrefs.HasKey(SaveCollectedTankIdsKey);
        s.collectedTankIds = PlayerPrefs.GetString(SaveCollectedTankIdsKey, string.Empty);
        s.hasCollectedInteractableIds = PlayerPrefs.HasKey(SaveCollectedInteractableIdsKey);
        s.collectedInteractableIds = PlayerPrefs.GetString(SaveCollectedInteractableIdsKey, string.Empty);
        s.hasBackpackItemIds = PlayerPrefs.HasKey(SaveBackpackItemIdsKey);
        s.backpackItemIds = PlayerPrefs.GetString(SaveBackpackItemIdsKey, string.Empty);
        s.hasBackpackShopItemIds = PlayerPrefs.HasKey(SaveBackpackShopItemIdsKey);
        s.backpackShopItemIds = PlayerPrefs.GetString(SaveBackpackShopItemIdsKey, string.Empty);
        s.hasWorldPickablePoses = PlayerPrefs.HasKey(SaveWorldPickablePosesKey);
        s.worldPickablePoses = PlayerPrefs.GetString(SaveWorldPickablePosesKey, string.Empty);
        s.hasHeldItemId = PlayerPrefs.HasKey(SaveHeldItemIdKey);
        s.heldItemId = PlayerPrefs.GetString(SaveHeldItemIdKey, string.Empty);
        s.hasHeldShopItemId = PlayerPrefs.HasKey(SaveHeldShopItemIdKey);
        s.heldShopItemId = PlayerPrefs.GetString(SaveHeldShopItemIdKey, string.Empty);

        return s;
    }

    private static void RestoreRuntimeSnapshot(RuntimeSaveSnapshot s)
    {
        SetIntOrDelete(SaveExistsKey, s.hasSaveExists, s.saveExists);
        SetIntOrDelete(LaunchModeKey, s.hasLaunchMode, s.launchMode);
        SetStringOrDelete(SaveSceneKey, s.hasSaveScene, s.saveScene);
        SetFloatOrDelete(SavePlayerPosXKey, s.hasPlayerPosX, s.playerPosX);
        SetFloatOrDelete(SavePlayerPosYKey, s.hasPlayerPosY, s.playerPosY);
        SetFloatOrDelete(SavePlayerPosZKey, s.hasPlayerPosZ, s.playerPosZ);
        SetFloatOrDelete(SavePlayerYawKey, s.hasPlayerYaw, s.playerYaw);
        SetFloatOrDelete(SaveOxygenCurrentKey, s.hasOxygenCurrent, s.oxygenCurrent);
        SetFloatOrDelete(SaveOxygenMaxKey, s.hasOxygenMax, s.oxygenMax);
        SetIntOrDelete(SaveOxygenTanksKey, s.hasOxygenTanks, s.oxygenTanks);
        SetIntOrDelete(SaveHasRuntimeStateKey, s.hasRuntimeState, s.runtimeState);
        SetStringOrDelete(SaveCollectedTankIdsKey, s.hasCollectedTankIds, s.collectedTankIds);
        SetStringOrDelete(SaveCollectedInteractableIdsKey, s.hasCollectedInteractableIds, s.collectedInteractableIds);
        SetStringOrDelete(SaveBackpackItemIdsKey, s.hasBackpackItemIds, s.backpackItemIds);
        SetStringOrDelete(SaveBackpackShopItemIdsKey, s.hasBackpackShopItemIds, s.backpackShopItemIds);
        SetStringOrDelete(SaveWorldPickablePosesKey, s.hasWorldPickablePoses, s.worldPickablePoses);
        SetStringOrDelete(SaveHeldItemIdKey, s.hasHeldItemId, s.heldItemId);
        SetStringOrDelete(SaveHeldShopItemIdKey, s.hasHeldShopItemId, s.heldShopItemId);

        PlayerPrefs.Save();
    }

    private static void SetStringOrDelete(string key, bool hasValue, string value)
    {
        if (hasValue)
            PlayerPrefs.SetString(key, value ?? string.Empty);
        else
            PlayerPrefs.DeleteKey(key);
    }

    private static void SetIntOrDelete(string key, bool hasValue, int value)
    {
        if (hasValue)
            PlayerPrefs.SetInt(key, value);
        else
            PlayerPrefs.DeleteKey(key);
    }

    private static void SetFloatOrDelete(string key, bool hasValue, float value)
    {
        if (hasValue)
            PlayerPrefs.SetFloat(key, value);
        else
            PlayerPrefs.DeleteKey(key);
    }

    private static void SaveWorldPickablePoses(BackpackController backpack, ThrowController throwController)
    {
        Physics.SyncTransforms();

        PickableItem[] allPickables = Object.FindObjectsByType<PickableItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (allPickables == null || allPickables.Length == 0)
        {
            PlayerPrefs.DeleteKey(SaveWorldPickablePosesKey);
            return;
        }

        HashSet<GameObject> backpackItems = new HashSet<GameObject>();
        if (backpack != null)
        {
            IReadOnlyList<GameObject> stored = backpack.Items;
            for (int i = 0; i < stored.Count; i++)
            {
                if (stored[i] != null)
                    backpackItems.Add(stored[i]);
            }
        }

        GameObject heldObject = throwController != null ? throwController.HeldItemObject : null;
        SavedPickablePoseCollection payload = new SavedPickablePoseCollection();
        HashSet<string> worldIds = new HashSet<string>(System.StringComparer.Ordinal);
        int skippedInvalidPoseCount = 0;

        for (int i = 0; i < allPickables.Length; i++)
        {
            PickableItem pickable = allPickables[i];
            if (pickable == null)
                continue;

            GameObject go = pickable.gameObject;
            if (go == null || !go.activeInHierarchy)
                continue;

            if (heldObject == go || backpackItems.Contains(go))
                continue;

            string id = pickable.GetSaveId();
            if (string.IsNullOrWhiteSpace(id))
                continue;

            Vector3 p = go.transform.position;
            Quaternion r = go.transform.rotation;

            // Ignore clearly invalid/fallen-through-world poses so we don't persist broken locations.
            if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) || p.y < MinSavableWorldY)
            {
                skippedInvalidPoseCount++;
                LogSaveTrace(
                    $"[GameSaveState] SkipSavePose id='{id}' name='{go.name}' invalidPos=({p.x:F2},{p.y:F2},{p.z:F2})");
                continue;
            }

            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb != null)
            {
                // Keep rigidbody aligned to current rendered transform before serializing.
                rb.position = p;
                rb.rotation = r;
            }

            ShopOwnedItemTag tag = go.GetComponent<ShopOwnedItemTag>();
            payload.items.Add(new SavedPickablePose
            {
                version = 2,
                id = id,
                shopItemId = tag != null ? tag.ItemId : string.Empty,
                objectName = go.name,
                displayName = pickable.DisplayName,
                active = go.activeSelf,
                pickable = pickable.IsPickable,
                kinematic = rb != null && rb.isKinematic,
                px = p.x,
                py = p.y,
                pz = p.z,
                rx = r.x,
                ry = r.y,
                rz = r.z,
                rw = r.w
            });

            worldIds.Add(id);
            UnmarkInteractableCollected(id);

            LogSaveTrace(
                $"[GameSaveState] SavePose id='{id}' name='{go.name}' display='{pickable.DisplayName}' " +
                $"pickable={pickable.IsPickable} pos=({p.x:F2},{p.y:F2},{p.z:F2})");
        }

        if (backpackItems.Count > 0)
        {
            foreach (GameObject stored in backpackItems)
            {
                if (stored == null)
                    continue;

                PickableItem pickable = stored.GetComponent<PickableItem>();
                if (pickable == null)
                    continue;

                string id = pickable.GetSaveId();
                if (string.IsNullOrWhiteSpace(id))
                    continue;

                if (!worldIds.Contains(id))
                    MarkInteractableCollected(id);
            }
        }

        if (heldObject != null)
        {
            PickableItem heldPickable = heldObject.GetComponent<PickableItem>();
            if (heldPickable != null)
            {
                string heldId = heldPickable.GetSaveId();
                if (!string.IsNullOrWhiteSpace(heldId))
                    UnmarkInteractableCollected(heldId);
            }
        }

        if (payload.items.Count == 0)
        {
            PlayerPrefs.DeleteKey(SaveWorldPickablePosesKey);
            LogSaveTrace("[GameSaveState] Saved world pickables: total=0");
            return;
        }

        PlayerPrefs.SetString(SaveWorldPickablePosesKey, JsonUtility.ToJson(payload));
        LogSaveTrace($"[GameSaveState] Saved world pickables: total={payload.items.Count}, skippedInvalid={skippedInvalidPoseCount}");
    }

    private static PickableItem TakeFirstAvailable(List<PickableItem> list, HashSet<PickableItem> consumed)
    {
        if (list == null || list.Count == 0)
            return null;

        while (list.Count > 0)
        {
            PickableItem candidate = list[0];
            list.RemoveAt(0);

            if (candidate == null || consumed.Contains(candidate))
                continue;

            return candidate;
        }

        return null;
    }

    private static HashSet<GameObject> CollectBackpackItemObjects(BackpackController backpack)
    {
        HashSet<GameObject> objects = new HashSet<GameObject>();
        if (backpack == null)
            return objects;

        IReadOnlyList<GameObject> items = backpack.Items;
        for (int i = 0; i < items.Count; i++)
        {
            GameObject item = items[i];
            if (item != null)
                objects.Add(item);
        }

        return objects;
    }

    private static void ApplySavedPoseToPickable(PickableItem pickable, SavedPickablePose pose, bool forcePickable)
    {
        if (pickable == null || pose == null || pickable.gameObject == null)
            return;

        GameObject go = pickable.gameObject;
        Vector3 restoredPosition = new Vector3(pose.px, pose.py, pose.pz);
        Quaternion restoredRotation = new Quaternion(pose.rx, pose.ry, pose.rz, pose.rw);
        bool hasExplicitState = pose.version >= 2;
        bool shouldBeActive = hasExplicitState ? pose.active : true;
        bool shouldBePickable = forcePickable || (hasExplicitState ? pose.pickable : true);
        bool shouldBeKinematic = hasExplicitState && pose.kinematic;
        if (forcePickable)
            shouldBeKinematic = false;

        Rigidbody rb = go.GetComponent<Rigidbody>();
        if (rb != null)
        {
            if (go.transform.parent != null)
                go.transform.SetParent(null, true);

            go.transform.SetPositionAndRotation(restoredPosition, restoredRotation);
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = shouldBeKinematic;
            rb.detectCollisions = true;
            rb.useGravity = true;
            rb.position = restoredPosition;
            rb.rotation = restoredRotation;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.Sleep();
        }
        else
        {
            go.transform.SetPositionAndRotation(restoredPosition, restoredRotation);
        }

        if (go.activeSelf != shouldBeActive)
            go.SetActive(shouldBeActive);

        pickable.IsPickable = shouldBePickable;

        if (go.activeInHierarchy)
            EnsurePickupDetectionCompatibility(go);

        Physics.SyncTransforms();
    }

    private static PickableItem SelectBestAvailableCandidateByPose(
        List<PickableItem> candidates,
        SavedPickablePose pose,
        HashSet<GameObject> backpackItems,
        GameObject heldObject,
        HashSet<PickableItem> consumed)
    {
        if (candidates == null || candidates.Count == 0 || pose == null)
            return null;

        PickableItem best = null;
        float bestScore = float.NegativeInfinity;
        Vector3 target = new Vector3(pose.px, pose.py, pose.pz);

        for (int i = 0; i < candidates.Count; i++)
        {
            PickableItem candidate = candidates[i];
            if (candidate == null || candidate.gameObject == null)
                continue;

            if (consumed != null && consumed.Contains(candidate))
                continue;

            GameObject go = candidate.gameObject;
            if (go == heldObject)
                continue;

            if (backpackItems != null && backpackItems.Contains(go))
                continue;

            float score = 0f;
            if (go.activeInHierarchy)
                score += 1000f;
            if (candidate.IsPickable)
                score += 10f;

            float distancePenalty = (go.transform.position - target).sqrMagnitude;
            score -= distancePenalty;

            if (score <= bestScore)
                continue;

            bestScore = score;
            best = candidate;
        }

        return best;
    }

    private static void EnforceSavedWorldPickablesById(
        SavedPickablePoseCollection saved,
        PickableItem[] allPickables,
        HashSet<GameObject> backpackItems,
        GameObject heldObject)
    {
        if (saved == null || saved.items == null || saved.items.Count == 0 || allPickables == null || allPickables.Length == 0)
            return;

        Dictionary<string, List<PickableItem>> byId = new Dictionary<string, List<PickableItem>>(System.StringComparer.Ordinal);
        for (int i = 0; i < allPickables.Length; i++)
        {
            PickableItem pickable = allPickables[i];
            if (pickable == null || pickable.gameObject == null)
                continue;

            string id = pickable.GetSaveId();
            if (string.IsNullOrWhiteSpace(id))
                continue;

            if (!byId.TryGetValue(id, out List<PickableItem> list))
            {
                list = new List<PickableItem>();
                byId[id] = list;
            }

            list.Add(pickable);
        }

        int enforced = 0;
        int duplicatesDeactivated = 0;

        for (int i = 0; i < saved.items.Count; i++)
        {
            SavedPickablePose pose = saved.items[i];
            if (pose == null || string.IsNullOrWhiteSpace(pose.id))
                continue;

            if (!byId.TryGetValue(pose.id, out List<PickableItem> candidates) || candidates == null || candidates.Count == 0)
                continue;

            PickableItem chosen = SelectBestWorldCandidateByPose(candidates, pose, backpackItems, heldObject);
            if (chosen == null)
                continue;

            ApplySavedPoseToPickable(chosen, pose, forcePickable: true);
            UnmarkInteractableCollected(pose.id);
            enforced++;

            for (int c = 0; c < candidates.Count; c++)
            {
                PickableItem candidate = candidates[c];
                if (candidate == null || candidate == chosen || candidate.gameObject == null)
                    continue;

                GameObject go = candidate.gameObject;
                if (go == heldObject)
                    continue;

                if (backpackItems != null && backpackItems.Contains(go))
                    continue;

                if (!go.activeSelf)
                    continue;

                go.SetActive(false);
                duplicatesDeactivated++;
            }
        }

        if (duplicatesDeactivated > 0)
        {
            LogSaveTrace(
                $"[GameSaveState] Enforced saved world IDs: repaired={enforced}, deactivatedDuplicates={duplicatesDeactivated}");
        }
    }

    private static PickableItem SelectBestWorldCandidateByPose(
        List<PickableItem> candidates,
        SavedPickablePose pose,
        HashSet<GameObject> backpackItems,
        GameObject heldObject)
    {
        if (candidates == null || candidates.Count == 0 || pose == null)
            return null;

        Vector3 target = new Vector3(pose.px, pose.py, pose.pz);
        PickableItem best = null;
        float bestScore = float.NegativeInfinity;

        for (int i = 0; i < candidates.Count; i++)
        {
            PickableItem candidate = candidates[i];
            if (candidate == null || candidate.gameObject == null)
                continue;

            GameObject go = candidate.gameObject;
            if (go == heldObject)
                continue;

            if (backpackItems != null && backpackItems.Contains(go))
                continue;

            float score = 0f;
            if (go.activeInHierarchy)
                score += 1000f;
            if (candidate.IsPickable)
                score += 10f;

            float distancePenalty = (go.transform.position - target).sqrMagnitude;
            score -= distancePenalty;

            if (score <= bestScore)
                continue;

            bestScore = score;
            best = candidate;
        }

        return best;
    }

    private static void EnsurePickupDetectionCompatibility(GameObject go)
    {
        if (go == null)
            return;

        if (go.layer == 2) // Ignore Raycast
            go.layer = 0; // Default

        Collider[] colliders = go.GetComponentsInChildren<Collider>(true);
        bool hasUsableCollider = false;

        for (int i = 0; i < colliders.Length; i++)
        {
            Collider col = colliders[i];
            if (col == null)
                continue;

            if (!col.enabled)
                col.enabled = true;

            if (col.isTrigger)
                col.isTrigger = false;

            if (col.enabled && !col.isTrigger)
                hasUsableCollider = true;
        }

        if (!hasUsableCollider)
        {
            SphereCollider fallback = go.GetComponent<SphereCollider>();
            if (fallback == null)
                fallback = go.AddComponent<SphereCollider>();
            fallback.enabled = true;
            fallback.isTrigger = false;
            fallback.radius = Mathf.Max(0.15f, fallback.radius);
        }
    }

    private static bool TryExtractObjectNameHintFromSaveId(string saveId, out string objectName)
    {
        objectName = string.Empty;
        if (string.IsNullOrWhiteSpace(saveId))
            return false;

        int markerIndex = saveId.IndexOf(":pickable:", System.StringComparison.Ordinal);
        if (markerIndex < 0 || markerIndex + 10 >= saveId.Length)
            return false;

        string persistent = saveId.Substring(markerIndex + 10);
        if (string.IsNullOrWhiteSpace(persistent))
            return false;

        int lastUnderscore = persistent.LastIndexOf('_');
        if (lastUnderscore <= 0)
            return false;

        int middleUnderscore = persistent.LastIndexOf('_', lastUnderscore - 1);
        if (middleUnderscore <= 0)
            return false;

        int firstUnderscore = persistent.LastIndexOf('_', middleUnderscore - 1);
        if (firstUnderscore <= 0)
            return false;

        string sx = persistent.Substring(firstUnderscore + 1, middleUnderscore - firstUnderscore - 1);
        string sy = persistent.Substring(middleUnderscore + 1, lastUnderscore - middleUnderscore - 1);
        string sz = persistent.Substring(lastUnderscore + 1);
        if (!int.TryParse(sx, out _) || !int.TryParse(sy, out _) || !int.TryParse(sz, out _))
            return false;

        objectName = persistent.Substring(0, firstUnderscore).Trim();
        return !string.IsNullOrWhiteSpace(objectName);
    }

    private static PickableItem FindClosestActiveUnconsumedPickable(
        PickableItem[] allPickables,
        HashSet<PickableItem> consumed,
        Vector3 targetPosition,
        string objectNameHint,
        string displayNameHint)
    {
        if (allPickables == null || allPickables.Length == 0)
            return null;

        string normalizedObjectName = NormalizeHint(objectNameHint);
        string normalizedDisplayName = NormalizeHint(displayNameHint);

        PickableItem best = null;
        float bestDistanceSq = float.MaxValue;

        for (int i = 0; i < allPickables.Length; i++)
        {
            PickableItem candidate = allPickables[i];
            if (candidate == null || consumed.Contains(candidate))
                continue;

            GameObject go = candidate.gameObject;
            if (go == null || !go.activeInHierarchy)
                continue;

            if (!IsLooseNameMatch(go.name, candidate.DisplayName, normalizedObjectName, normalizedDisplayName))
                continue;

            float distanceSq = (go.transform.position - targetPosition).sqrMagnitude;
            if (distanceSq >= bestDistanceSq)
                continue;

            bestDistanceSq = distanceSq;
            best = candidate;
        }

        return best;
    }

    private static string NormalizeHint(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        return value.Trim().ToLowerInvariant();
    }

    private static bool IsLooseNameMatch(
        string objectName,
        string displayName,
        string normalizedObjectHint,
        string normalizedDisplayHint)
    {
        if (string.IsNullOrWhiteSpace(normalizedObjectHint) && string.IsNullOrWhiteSpace(normalizedDisplayHint))
            return true;

        string normalizedObjectName = NormalizeHint(objectName);
        string normalizedDisplayName = NormalizeHint(displayName);

        if (!string.IsNullOrWhiteSpace(normalizedObjectHint))
        {
            if (normalizedObjectName == normalizedObjectHint)
                return true;

            if (!string.IsNullOrWhiteSpace(normalizedDisplayName) && normalizedDisplayName == normalizedObjectHint)
                return true;

            if (normalizedObjectName.Contains(normalizedObjectHint))
                return true;
        }

        if (!string.IsNullOrWhiteSpace(normalizedDisplayHint))
        {
            if (normalizedDisplayName == normalizedDisplayHint)
                return true;

            if (!string.IsNullOrWhiteSpace(normalizedObjectName) && normalizedObjectName == normalizedDisplayHint)
                return true;

            if (normalizedObjectName.Contains(normalizedDisplayHint))
                return true;
        }

        return false;
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    private static void LogSaveTrace(string message)
    {
        Debug.Log(message);
    }

    public static bool IsSceneSavable(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return false;

        if (string.Equals(sceneName, TutorialSceneName, System.StringComparison.OrdinalIgnoreCase))
            return false;

        return
            string.Equals(sceneName, "PlayerScene", System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(sceneName, "PlayerSceneLevel2", System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(sceneName, "PlayerSceneLevel3", System.StringComparison.OrdinalIgnoreCase);
    }

}
