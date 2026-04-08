using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-500)]
[DisallowMultipleComponent]
public class Map1PickableBootstrap : MonoBehaviour
{
    private const string DefaultSceneName = "PlayerScene";
    private const string RuntimePickableRootName = "Map1RuntimePickables";
    private const string SpawnSeedKeyPrefix = "Map1PickableSeed_";
    private const string DefaultRandomizerName = "ItemSpawnRandomizer";
    private const string DefaultSpawnChildPrefix = "Spawn";

    private const int ScrapPickableCount = 10;
    private const int RemotePickableCount = 7;
    private const float SpawnYOffset = 0.05f;

    private const string ScrapPrefabPath = "Assets/Prefabs/Objects/scrap_metal.prefab";
    private const string RemotePrefabPath = "Assets/Prefabs/Objects/remote_control.prefab";
    private const string RemoteWeaponDataPath = "Assets/WeaponData/RemoteWeaponData.asset";

    [Header("Scene Gate")]
    [SerializeField] private string targetSceneName = DefaultSceneName;

    [Header("Optional Runtime References")]
    [SerializeField] private GameObject scrapPrefab;
    [SerializeField] private GameObject remotePrefab;
    [SerializeField] private WeaponData remoteWeaponData;
    [SerializeField] private Transform itemSpawnRandomizer;
    [SerializeField] private string itemSpawnRandomizerName = DefaultRandomizerName;
    [SerializeField] private string spawnChildPrefix = DefaultSpawnChildPrefix;

    [Header("Compatibility")]
    [SerializeField] private bool disableLegacyRandomizers = true;

    private void Awake()
    {
        if (!IsTargetScene())
            return;

        ResolveAssetsIfMissing();

        if (disableLegacyRandomizers)
            DisableLegacyRandomizers();

        int spawnSeed = GetOrCreateSpawnSeed();
        SpawnMap1PickablesIfNeeded(spawnSeed);
        GameSaveState.RestoreSavedWorldPickablePoses();
    }

    private bool IsTargetScene()
    {
        string activeSceneName = SceneManager.GetActiveScene().name;
        return string.Equals(activeSceneName, targetSceneName, System.StringComparison.OrdinalIgnoreCase);
    }

    private void ResolveAssetsIfMissing()
    {
        if (scrapPrefab == null)
            scrapPrefab = LoadAssetAtPath<GameObject>(ScrapPrefabPath);
        if (remotePrefab == null)
            remotePrefab = LoadAssetAtPath<GameObject>(RemotePrefabPath);
        if (remoteWeaponData == null)
            remoteWeaponData = LoadAssetAtPath<WeaponData>(RemoteWeaponDataPath);
    }

    private void DisableLegacyRandomizers()
    {
        InteractableRandomizer[] randomizers = FindObjectsByType<InteractableRandomizer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < randomizers.Length; i++)
        {
            InteractableRandomizer randomizer = randomizers[i];
            if (randomizer == null || !randomizer.enabled)
                continue;
            randomizer.enabled = false;
        }
    }

    private void SpawnMap1PickablesIfNeeded(int spawnSeed)
    {
        if (HasRuntimeSpawnedPickables())
            return;

        if (scrapPrefab == null || remotePrefab == null)
        {
            Debug.LogWarning("[Map1Bootstrap] Missing prefab references for map1 pickable spawning.");
            return;
        }

        int scrapToSpawn = ScrapPickableCount;
        int remoteToSpawn = RemotePickableCount;
        int totalToSpawn = scrapToSpawn + remoteToSpawn;

        if (totalToSpawn <= 0)
        {
            Debug.Log("[Map1Bootstrap] Runtime pickable target count is zero. No spawn needed.");
            return;
        }

        Transform spawnPoint = FindSpawnPoint();
        Transform randomizerRoot = ResolveItemSpawnRandomizerRoot();
        List<Transform> anchors = CollectOrderedAnchors(spawnPoint, randomizerRoot);
        if (anchors.Count == 0)
        {
            Debug.LogWarning("[Map1Bootstrap] No valid Spawn* children found under assigned ItemSpawnRandomizer. Spawn skipped.");
            return;
        }

        List<Pose> spawnPoses = BuildSpawnPoses(spawnPoint, anchors, totalToSpawn, spawnSeed);
        if (spawnPoses.Count == 0)
        {
            Debug.LogWarning("[Map1Bootstrap] Could not create deterministic spawn poses from ItemSpawnRandomizer children.");
            return;
        }

        int spawnCount = Mathf.Min(totalToSpawn, spawnPoses.Count);
        int requestedScrapToSpawn = scrapToSpawn;
        int requestedRemoteToSpawn = remoteToSpawn;
        if (spawnCount < totalToSpawn)
        {
            float remoteRatio = totalToSpawn > 0 ? (float)remoteToSpawn / totalToSpawn : 0f;
            int remoteBudget = Mathf.Clamp(Mathf.RoundToInt(spawnCount * remoteRatio), 0, remoteToSpawn);
            int scrapBudget = Mathf.Min(scrapToSpawn, spawnCount - remoteBudget);
            int remaining = spawnCount - (scrapBudget + remoteBudget);

            while (remaining > 0 && scrapBudget < scrapToSpawn)
            {
                scrapBudget++;
                remaining--;
            }

            while (remaining > 0 && remoteBudget < remoteToSpawn)
            {
                remoteBudget++;
                remaining--;
            }

            scrapToSpawn = scrapBudget;
            remoteToSpawn = remoteBudget;
            spawnCount = scrapToSpawn + remoteToSpawn;
        }

        GameObject root = GetOrCreatePickableRoot();

        int scrapIndex = 0;
        int remoteIndex = 0;
        WeaponData resolvedRemoteData = remoteWeaponData;

        for (int i = 0; i < spawnCount; i++)
        {
            bool isRemote = i >= scrapToSpawn && remoteToSpawn > 0;
            Pose pose = spawnPoses[i];
            GameObject sourcePrefab = isRemote ? remotePrefab : scrapPrefab;
            GameObject instance = Instantiate(sourcePrefab, pose.position, pose.rotation, root.transform);

            if (isRemote)
            {
                remoteIndex++;
                instance.name = $"Map1Remote_{remoteIndex:00}";
            }
            else
            {
                scrapIndex++;
                instance.name = $"Map1Scrap_{scrapIndex:00}";
            }

            PickableItem pickable = instance.GetComponent<PickableItem>();
            if (pickable == null)
                pickable = instance.AddComponent<PickableItem>();
            pickable.DisplayName = isRemote ? "Remote?" : "Scrap Metal";
            pickable.IsPickable = true;
            pickable.AssignPersistentId(isRemote
                ? $"map1_remote_{remoteIndex:00}"
                : $"map1_scrap_{scrapIndex:00}");

            EnsureDynamicRigidbody(instance);
            EnsureDynamicColliderCompatibility(instance);
            EnsurePickupDetectionCompatibility(instance);

            if (isRemote)
            {
                WeaponItem weapon = instance.GetComponent<WeaponItem>();
                if (weapon == null)
                    weapon = instance.AddComponent<WeaponItem>();

                if (resolvedRemoteData == null)
                    resolvedRemoteData = weapon.CurrentWeaponData;
                if (resolvedRemoteData == null)
                    resolvedRemoteData = remoteWeaponData;

                if (resolvedRemoteData != null)
                    weapon.ConfigureRuntimeWeaponData(resolvedRemoteData);
            }
            else
            {
                WeaponItem weapon = instance.GetComponent<WeaponItem>();
                if (resolvedRemoteData == null && weapon != null)
                    resolvedRemoteData = weapon.CurrentWeaponData;
            }
        }

        if (spawnCount < totalToSpawn)
            Debug.LogWarning($"[Map1Bootstrap] Requested {requestedScrapToSpawn} scrap + {requestedRemoteToSpawn} remote, but only {spawnCount} anchor slots found under ItemSpawnRandomizer.");

        RefreshPickupControllers();
        Debug.Log($"[Map1Bootstrap] Spawned {scrapToSpawn} scrap + {remoteToSpawn} remote (anchors: {anchors.Count}, seed: {spawnSeed}).");
    }

    private static bool HasRuntimeSpawnedPickables()
    {
        GameObject root = GameObject.Find(RuntimePickableRootName);
        if (root == null)
            return false;

        PickableItem[] runtimeItems = root.GetComponentsInChildren<PickableItem>(true);
        return runtimeItems != null && runtimeItems.Length > 0;
    }

    private static List<PickableItem> GetActiveWorldPickables()
    {
        PickableItem[] existing = FindObjectsByType<PickableItem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        List<PickableItem> active = new List<PickableItem>();
        for (int i = 0; i < existing.Length; i++)
        {
            PickableItem item = existing[i];
            if (item == null || !item.gameObject.activeInHierarchy)
                continue;
            active.Add(item);
        }
        return active;
    }

    private static bool LooksLikeRemote(PickableItem item)
    {
        if (item == null)
            return false;

        string display = item.DisplayName ?? string.Empty;
        if (display.IndexOf("remote", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        string objectName = item.gameObject != null ? item.gameObject.name : string.Empty;
        if (objectName.IndexOf("remote", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        WeaponItem weapon = item.GetComponent<WeaponItem>();
        return weapon != null;
    }

    private static Transform FindSpawnPoint()
    {
        Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform t = allTransforms[i];
            if (t == null)
                continue;
            if (string.Equals(t.name, "SpawnPoint", System.StringComparison.OrdinalIgnoreCase))
                return t;
        }
        return null;
    }

    private int GetOrCreateSpawnSeed()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        string key = $"{SpawnSeedKeyPrefix}{sceneName}";

        if (GameSaveState.IsContinueLaunchForActiveScene() && PlayerPrefs.HasKey(key))
            return PlayerPrefs.GetInt(key);

        int seed = System.Guid.NewGuid().GetHashCode();
        PlayerPrefs.SetInt(key, seed);
        PlayerPrefs.Save();
        return seed;
    }

    private Transform ResolveItemSpawnRandomizerRoot()
    {
        if (itemSpawnRandomizer != null)
            return itemSpawnRandomizer;

        if (string.IsNullOrWhiteSpace(itemSpawnRandomizerName))
            return null;

        Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform t = allTransforms[i];
            if (t == null)
                continue;

            if (string.Equals(t.name, itemSpawnRandomizerName, System.StringComparison.OrdinalIgnoreCase))
            {
                itemSpawnRandomizer = t;
                break;
            }
        }

        return itemSpawnRandomizer;
    }

    private List<Transform> CollectOrderedAnchors(Transform spawnPoint, Transform randomizerRoot)
    {
        List<Transform> anchors = new List<Transform>();

        if (randomizerRoot == null)
            return anchors;

        int childCount = randomizerRoot.childCount;
        for (int c = 0; c < childCount; c++)
        {
            Transform child = randomizerRoot.GetChild(c);
            if (child == null || !IsSpawnAnchorName(child.name))
                continue;
            anchors.Add(child);
        }

        anchors.Sort((a, b) =>
        {
            int numberCompare = ParseSpawnNumber(a.name).CompareTo(ParseSpawnNumber(b.name));
            if (numberCompare != 0)
                return numberCompare;

            int xCompare = a.position.x.CompareTo(b.position.x);
            if (xCompare != 0)
                return xCompare;

            int zCompare = a.position.z.CompareTo(b.position.z);
            if (zCompare != 0)
                return zCompare;

            int yCompare = a.position.y.CompareTo(b.position.y);
            if (yCompare != 0)
                return yCompare;

            return string.Compare(a.name, b.name, System.StringComparison.Ordinal);
        });

        HashSet<int> seen = new HashSet<int>();
        List<Transform> unique = new List<Transform>(anchors.Count);
        for (int i = 0; i < anchors.Count; i++)
        {
            Transform anchor = anchors[i];
            if (anchor == null)
                continue;
            if (spawnPoint != null && anchor.GetInstanceID() == spawnPoint.GetInstanceID())
                continue;
            if (!seen.Add(anchor.GetInstanceID()))
                continue;
            unique.Add(anchor);
        }

        return unique;
    }

    private bool IsSpawnAnchorName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        if (string.Equals(value, "SpawnPoint", System.StringComparison.OrdinalIgnoreCase))
            return false;

        string prefix = string.IsNullOrWhiteSpace(spawnChildPrefix) ? DefaultSpawnChildPrefix : spawnChildPrefix;
        return value.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase);
    }

    private int ParseSpawnNumber(string value)
    {
        string prefix = string.IsNullOrWhiteSpace(spawnChildPrefix) ? DefaultSpawnChildPrefix : spawnChildPrefix;
        if (string.IsNullOrWhiteSpace(value) || !value.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
            return int.MaxValue;

        string tail = value.Substring(prefix.Length).Trim();
        if (int.TryParse(tail, out int parsed))
            return parsed;

        return int.MaxValue;
    }

    private static void ShuffleAnchors(List<Transform> anchors, int seed)
    {
        System.Random rng = new System.Random(seed);
        for (int i = anchors.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            Transform temp = anchors[i];
            anchors[i] = anchors[j];
            anchors[j] = temp;
        }
    }

    private static List<Pose> BuildSpawnPoses(Transform spawnPoint, List<Transform> anchors, int targetCount, int seed)
    {
        List<Pose> poses = new List<Pose>(targetCount);

        List<Transform> shuffled = new List<Transform>(anchors.Count);
        for (int i = 0; i < anchors.Count; i++)
        {
            Transform anchor = anchors[i];
            if (anchor == null)
                continue;
            shuffled.Add(anchor);
        }

        if (shuffled.Count > 1)
            ShuffleAnchors(shuffled, seed);

        for (int i = 0; i < shuffled.Count && poses.Count < targetCount; i++)
        {
            Transform anchor = shuffled[i];
            Vector3 position = anchor.position + Vector3.up * SpawnYOffset;
            poses.Add(new Pose(position, anchor.rotation));
        }

        return poses;
    }

    private static void EnsureDynamicRigidbody(GameObject go)
    {
        if (go == null)
            return;

        Rigidbody rb = go.GetComponent<Rigidbody>();
        if (rb == null)
            rb = go.AddComponent<Rigidbody>();

        rb.mass = 1f;
        rb.linearDamping = 0f;
        rb.angularDamping = 0.05f;
        rb.useGravity = true;
        rb.isKinematic = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
    }

    private static void EnsureDynamicColliderCompatibility(GameObject go)
    {
        if (go == null)
            return;

        Collider[] colliders = go.GetComponentsInChildren<Collider>(true);
        if (colliders == null || colliders.Length == 0)
        {
            go.AddComponent<SphereCollider>();
            return;
        }

        for (int i = 0; i < colliders.Length; i++)
        {
            MeshCollider meshCollider = colliders[i] as MeshCollider;
            if (meshCollider == null || meshCollider.convex)
                continue;

            meshCollider.convex = true;
        }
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

    private static void RefreshPickupControllers()
    {
        PickupController[] pickupControllers = FindObjectsByType<PickupController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < pickupControllers.Length; i++)
        {
            PickupController pickup = pickupControllers[i];
            if (pickup == null)
                continue;

            pickup.RefreshPickupMaskForRuntimePickables();
        }
    }

    private static GameObject GetOrCreatePickableRoot()
    {
        GameObject root = GameObject.Find(RuntimePickableRootName);
        if (root != null)
            return root;

        root = new GameObject(RuntimePickableRootName);
        Scene scene = SceneManager.GetActiveScene();
        if (root.scene != scene)
            SceneManager.MoveGameObjectToScene(root, scene);

        return root;
    }

    private static T LoadAssetAtPath<T>(string assetPath) where T : UnityEngine.Object
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(assetPath);
#else
        return null;
#endif
    }
}
