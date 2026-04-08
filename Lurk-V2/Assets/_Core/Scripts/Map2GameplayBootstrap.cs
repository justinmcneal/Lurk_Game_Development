using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-500)]
public class Map2GameplayBootstrap : MonoBehaviour
{
    private const string DefaultSceneName = "PlayerSceneLevel2";
    private const string RuntimePickableRootName = "Map2RuntimePickables";
    private const string SpawnSeedKeyPrefix = "Map2PickableSeed_";
    private const string DefaultRandomizerName = "ItemSpawnRandomizer";
    private const string DefaultSpawnChildPrefix = "Spawn";

    private const int ScrapPickableCount = 10;
    private const int RemotePickableCount = 7;
    private const int FlickerTargetCount = 12;
    private const float SpawnYOffset = 0.05f;

    private const string ScrapPrefabPath = "Assets/Prefabs/Objects/scrap_metal.prefab";
    private const string RemotePrefabPath = "Assets/Prefabs/Objects/remote_control.prefab";
    private const string RemoteWeaponDataPath = "Assets/WeaponData/RemoteWeaponData.asset";
    private const string StaticClipPath = "Assets/Audio/Cues/static.wav";
    private const string BuzzClipPath = "Assets/Audio/Cues/buzzing-static.wav";

    [Header("Scene Gate")]
    [SerializeField] private string targetSceneName = DefaultSceneName;

    [Header("Optional Runtime References")]
    [SerializeField] private GameObject scrapPrefab;
    [SerializeField] private GameObject remotePrefab;
    [SerializeField] private WeaponData remoteWeaponData;
    [SerializeField] private AudioClip staticClip;
    [SerializeField] private AudioClip buzzClip;
    [SerializeField] private Transform itemSpawnRandomizer;
    [SerializeField] private string itemSpawnRandomizerName = DefaultRandomizerName;
    [SerializeField] private string spawnChildPrefix = DefaultSpawnChildPrefix;

    [Header("Map1 Flicker Profile")]
    [SerializeField] private float[] triggerAtPercents = { 0.85f, 0.70f, 0.55f };
    [SerializeField] private Vector2 triggerDelayRange = new Vector2(0f, 2f);
    [SerializeField] private float flickerDuration = 2.5f;
    [SerializeField] private float flickerSpeed = 15f;
    [SerializeField] private float minIntensity = 0.05f;
    [SerializeField] private float maxIntensity = 1.2f;
    [SerializeField] private float blackoutChance = 0.3f;
    [SerializeField] private float blackoutDuration = 0.1f;
    [SerializeField] private float audioVolume = 0.4f;
    [SerializeField] private bool canRetrigger = false;
    [SerializeField] private float retriggerCooldown = 10f;
    [SerializeField] private string emissivePropertyName = "_EmissionColor";

    [Header("Poto Combat")]
    [SerializeField] private float potoDamagePerHit = 20f;
    [SerializeField] private float potoHitCooldown = 1f;
    [SerializeField] private bool disableLegacyLarryKillTriggerOnPoto = true;

    private readonly List<GameObject> potoSpawnTargets = new List<GameObject>();
    private EscalationManager potoEscalation;

    private void Awake()
    {
        if (!IsTargetScene())
            return;

        ResolveAssetsIfMissing();
        int spawnSeed = GetOrCreateSpawnSeed();
        SpawnMap2PickablesIfNeeded(spawnSeed);
        GameSaveState.RestoreSavedWorldPickablePoses();
        SetupMap2FlickerIfNeeded();
        SetupPotoKillTriggerIfNeeded();
        SetupPotoScoutSpawnGate();
    }

    private void OnDestroy()
    {
        if (potoEscalation != null)
            potoEscalation.OnPhaseChanged -= HandlePotoPhaseChanged;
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
        if (staticClip == null)
            staticClip = LoadAssetAtPath<AudioClip>(StaticClipPath);
        if (buzzClip == null)
            buzzClip = LoadAssetAtPath<AudioClip>(BuzzClipPath);
    }

    private void SpawnMap2PickablesIfNeeded(int spawnSeed)
    {
        if (HasRuntimeSpawnedPickables())
            return;

        if (scrapPrefab == null || remotePrefab == null)
        {
            Debug.LogWarning("[Map2Bootstrap] Missing prefab references for map2 pickable spawning.");
            return;
        }

        int scrapToSpawn = ScrapPickableCount;
        int remoteToSpawn = RemotePickableCount;
        int totalToSpawn = scrapToSpawn + remoteToSpawn;

        if (totalToSpawn <= 0)
        {
            Debug.Log("[Map2Bootstrap] Runtime pickable target count is zero. No spawn needed.");
            return;
        }

        Transform spawnPoint = FindSpawnPoint();
        Transform randomizerRoot = ResolveItemSpawnRandomizerRoot();
        List<Transform> anchors = CollectOrderedAnchors(spawnPoint, randomizerRoot);
        if (anchors.Count == 0)
        {
            Debug.LogWarning("[Map2Bootstrap] No valid Spawn* children found under assigned ItemSpawnRandomizer. Spawn skipped.");
            return;
        }

        List<Pose> spawnPoses = BuildDeterministicPoses(anchors, totalToSpawn, spawnSeed);
        if (spawnPoses.Count == 0)
        {
            Debug.LogWarning("[Map2Bootstrap] Could not create deterministic spawn poses from ItemSpawnRandomizer children.");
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
                instance.name = $"Map2Remote_{remoteIndex:00}";
            }
            else
            {
                scrapIndex++;
                instance.name = $"Map2Scrap_{scrapIndex:00}";
            }

            PickableItem pickable = instance.GetComponent<PickableItem>();
            if (pickable == null)
                pickable = instance.AddComponent<PickableItem>();
            pickable.DisplayName = isRemote ? "Remote?" : "Scrap Metal";
            pickable.IsPickable = true;
            pickable.AssignPersistentId(isRemote
                ? $"map2_remote_{remoteIndex:00}"
                : $"map2_scrap_{scrapIndex:00}");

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
            Debug.LogWarning($"[Map2Bootstrap] Requested {requestedScrapToSpawn} scrap + {requestedRemoteToSpawn} remote, but only {spawnCount} anchor slots found under ItemSpawnRandomizer.");

        RefreshPickupControllers();
        Debug.Log($"[Map2Bootstrap] Spawned {scrapToSpawn} scrap + {remoteToSpawn} remote (anchors: {anchors.Count}, seed: {spawnSeed}).");
    }

    private void SetupMap2FlickerIfNeeded()
    {
        RadioFlickerController[] existing = FindObjectsByType<RadioFlickerController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (existing != null && existing.Length > 0)
            return;

        OxygenManager oxygen = FindFirstObjectByType<OxygenManager>();
        if (oxygen == null)
        {
            Debug.LogWarning("[Map2Bootstrap] OxygenManager not found. Flicker setup skipped.");
            return;
        }

        Transform spawnPoint = FindSpawnPoint();
        Vector3 anchor = spawnPoint != null ? spawnPoint.position : Vector3.zero;
        List<Renderer> targets = SelectFlickerTargets(anchor, FlickerTargetCount);
        if (targets.Count == 0)
            return;

        for (int i = 0; i < targets.Count; i++)
        {
            Renderer rendererTarget = targets[i];
            if (rendererTarget == null)
                continue;

            GameObject owner = rendererTarget.gameObject;
            RadioFlickerController flicker = owner.GetComponent<RadioFlickerController>();
            if (flicker == null)
                flicker = owner.AddComponent<RadioFlickerController>();

            flicker.ConfigureRuntime(
                oxygen,
                owner.GetComponent<Light>(),
                rendererTarget,
                staticClip,
                buzzClip,
                triggerAtPercents,
                triggerDelayRange,
                flickerDuration,
                flickerSpeed,
                minIntensity,
                maxIntensity,
                blackoutChance,
                blackoutDuration,
                audioVolume,
                canRetrigger,
                retriggerCooldown,
                emissivePropertyName);
        }
    }

    private void SetupPotoKillTriggerIfNeeded()
    {
        PotoBrain[] potos = FindObjectsByType<PotoBrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        if (potos == null || potos.Length == 0)
        {
            Debug.LogWarning("[Map2Bootstrap] PotoBrain not found. Poto kill trigger setup skipped.");
            return;
        }

        for (int i = 0; i < potos.Length; i++)
        {
            PotoBrain poto = potos[i];
            if (poto == null)
                continue;

            if (disableLegacyLarryKillTriggerOnPoto)
            {
                LarryKillTrigger legacy = poto.GetComponent<LarryKillTrigger>();
                if (legacy != null)
                    legacy.enabled = false;
            }

            PotoKillTrigger killTrigger = poto.GetComponent<PotoKillTrigger>();
            if (killTrigger == null)
                killTrigger = poto.gameObject.AddComponent<PotoKillTrigger>();

            killTrigger.ConfigureRuntime(potoDamagePerHit, potoHitCooldown);
            EnsurePotoTriggerCollider(poto);
        }
    }

    private void SetupPotoScoutSpawnGate()
    {
        potoSpawnTargets.Clear();

        PotoBrain[] potos = FindObjectsByType<PotoBrain>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < potos.Length; i++)
        {
            PotoBrain poto = potos[i];
            if (poto == null)
                continue;

            GameObject potoObject = poto.gameObject;
            if (potoObject == null)
                continue;

            if (!potoSpawnTargets.Contains(potoObject))
                potoSpawnTargets.Add(potoObject);
        }

        if (potoSpawnTargets.Count == 0)
            return;

        if (potoEscalation == null)
            potoEscalation = FindFirstObjectByType<EscalationManager>();

        if (potoEscalation == null)
        {
            Debug.LogWarning("[Map2Bootstrap] EscalationManager not found. Poto scout spawn gate skipped.");
            return;
        }

        potoEscalation.OnPhaseChanged -= HandlePotoPhaseChanged;
        potoEscalation.OnPhaseChanged += HandlePotoPhaseChanged;
        ApplyPotoSpawnStateForPhase(potoEscalation.CurrentPhase);
    }

    private void HandlePotoPhaseChanged(EscalationPhaseSO phase)
    {
        ApplyPotoSpawnStateForPhase(phase);
    }

    private void ApplyPotoSpawnStateForPhase(EscalationPhaseSO phase)
    {
        bool shouldSpawn = ShouldSpawnPotoForPhase(phase);

        for (int i = 0; i < potoSpawnTargets.Count; i++)
        {
            GameObject potoObject = potoSpawnTargets[i];
            if (potoObject == null)
                continue;

            if (potoObject.activeSelf != shouldSpawn)
                potoObject.SetActive(shouldSpawn);
        }
    }

    private static bool ShouldSpawnPotoForPhase(EscalationPhaseSO phase)
    {
        if (phase == null)
            return false;

        if (phase.hunterAware || phase.chaseActive)
            return true;

        string phaseName = phase.phaseName;
        if (string.IsNullOrWhiteSpace(phaseName))
            return false;

        // Fallback for phases that are named correctly but missing escalation flags.
        if (phaseName.IndexOf("escalat", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (phaseName.IndexOf("chaos", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (phaseName.IndexOf("hunt", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (phaseName.IndexOf("chase", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        return false;
    }

    private static void EnsurePotoTriggerCollider(PotoBrain poto)
    {
        if (poto == null)
            return;

        Collider triggerCollider = null;
        Collider[] colliders = poto.GetComponents<Collider>();
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider candidate = colliders[i];
            if (candidate == null)
                continue;
            if (candidate.isTrigger)
            {
                triggerCollider = candidate;
                break;
            }
        }

        if (triggerCollider == null)
        {
            CapsuleCollider capsule = poto.GetComponent<CapsuleCollider>();
            if (capsule == null)
                capsule = poto.gameObject.AddComponent<CapsuleCollider>();

            capsule.isTrigger = true;
            capsule.center = new Vector3(0f, 0.7f, 0f);
            capsule.radius = 0.5f;
            capsule.height = 1.4f;
            triggerCollider = capsule;
        }
        else if (!triggerCollider.isTrigger)
        {
            triggerCollider.isTrigger = true;
        }
    }

    private bool HasRuntimeSpawnedPickables()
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
        for (int i = 0; i < childCount; i++)
        {
            Transform child = randomizerRoot.GetChild(i);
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

    private static List<Pose> BuildDeterministicPoses(List<Transform> anchors, int targetCount, int seed)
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
            if (anchor == null)
                continue;
            Vector3 pos = anchor.position + Vector3.up * SpawnYOffset;
            poses.Add(new Pose(pos, anchor.rotation));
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

            // Keep world-item colliders raycastable/pickable.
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

    private static List<Renderer> SelectFlickerTargets(Vector3 origin, int maxCount)
    {
        Renderer[] allRenderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        List<Renderer> cableRenderers = new List<Renderer>();
        List<Renderer> otherRenderers = new List<Renderer>();

        for (int i = 0; i < allRenderers.Length; i++)
        {
            Renderer renderer = allRenderers[i];
            if (renderer == null || !renderer.enabled)
                continue;

            string objectName = renderer.gameObject.name;
            if (objectName.StartsWith("Cable (", System.StringComparison.OrdinalIgnoreCase))
                cableRenderers.Add(renderer);
            else
                otherRenderers.Add(renderer);
        }

        cableRenderers.Sort((a, b) =>
            (a.transform.position - origin).sqrMagnitude.CompareTo((b.transform.position - origin).sqrMagnitude));
        otherRenderers.Sort((a, b) =>
            (a.transform.position - origin).sqrMagnitude.CompareTo((b.transform.position - origin).sqrMagnitude));

        HashSet<int> used = new HashSet<int>();
        List<Renderer> selected = new List<Renderer>(maxCount);

        void TryAdd(Renderer r)
        {
            if (r == null || selected.Count >= maxCount)
                return;
            int id = r.GetInstanceID();
            if (!used.Add(id))
                return;
            selected.Add(r);
        }

        for (int i = 0; i < cableRenderers.Count && selected.Count < maxCount; i++)
            TryAdd(cableRenderers[i]);
        for (int i = 0; i < otherRenderers.Count && selected.Count < maxCount; i++)
            TryAdd(otherRenderers[i]);

        return selected;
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
