using UnityEngine;
using UnityEngine.Audio;

[DisallowMultipleComponent]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 5f;
    public float sprintSpeed = 8f;
    public float crouchSpeed = 2.5f;
    public float jumpForce = 1.8f;
    public float gravity = -9.81f;

    [Header("Crouch")]
    public float standingHeight = 2f;
    public float crouchHeight = 1.2f;
    public float crouchTransitionSpeed = 8f;
    public float standingCameraY = 0.8f;
    public float crouchCameraY = 0.2f;
    public float standingCameraZ = 0.08f;
    public float crouchCameraZ = 0.04f;

    [Header("Mouse Look")]
    public float mouseSensitivity = 50f;

    [Header("Settings Integration")]
    [SerializeField] private bool useSettingsManager = true;
    [SerializeField] private bool useKeybindManager = true;

    [Header("Audio")]
    [SerializeField] private AudioSource sprintAudioSource;
    [SerializeField] private AudioMixerGroup sfxMixerGroup;
    [SerializeField] private AudioClip sprintLoopSfx;
    [SerializeField] [Range(0f, 1f)] private float sprintLoopVolume = 0.35f;

    [Header("Runtime References")]
    [SerializeField] private CharacterController characterController;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private PlayerInputReader inputReader;
    [SerializeField] private PlayerLocomotionState locomotionState;
    [SerializeField] private PlayerMotor motor;
    [SerializeField] private PlayerLook look;
    [SerializeField] private PlayerStance stance;
    [SerializeField] private PlayerAnimationDriver animationDriver;
    [Header("Spawn Recovery")]
    [SerializeField] private string primarySpawnTag = "PlayerSpawn";
    [SerializeField] private string secondarySpawnTag = "Respawn";
    [SerializeField] private Transform explicitSpawnPoint;
    [SerializeField] private string[] spawnPointNames = { "PlayerSpawn", "SpawnPoint", "StartPoint", "PlayerStart" };
    [SerializeField] private string[] fallbackAnchorNames = { "Floor" };
    [SerializeField] private float spawnGroundCheckDistance = 20f;
    [SerializeField] private float maxAllowedGroundDrop = 4f;
    [SerializeField] private float maxAllowedGroundRise = 0.5f;
    [SerializeField] private float maxSpawnSlopeAngle = 50f;
    [SerializeField] private float spawnProbeSpacing = 0.75f;
    [SerializeField] private float spawnClearancePadding = 0.04f;

    private StaminaManager stamina;
    private BackpackController backpack;
    private ThrowController throwController;
    private Vector3 sceneDefaultSpawnPosition;
    private Quaternion sceneDefaultSpawnRotation;
    private bool restoredFromSave;

    private static readonly Vector3[] SpawnProbePattern =
    {
        Vector3.zero,
        Vector3.right,
        Vector3.left,
        Vector3.forward,
        Vector3.back,
        new Vector3(1f, 0f, 1f),
        new Vector3(-1f, 0f, 1f),
        new Vector3(1f, 0f, -1f),
        new Vector3(-1f, 0f, -1f),
        new Vector3(2f, 0f, 0f),
        new Vector3(-2f, 0f, 0f),
        new Vector3(0f, 0f, 2f),
        new Vector3(0f, 0f, -2f)
    };

    private void Reset()
    {
        AutoWireReferences(allowAdd: false);
    }

    private void Awake()
    {
        AutoWireReferences(allowAdd: true);
        sceneDefaultSpawnPosition = transform.position;
        sceneDefaultSpawnRotation = transform.rotation;

        stamina = FindFirstObjectByType<StaminaManager>();
        backpack = GetComponent<BackpackController>();
        throwController = GetComponent<ThrowController>();
        EnsureSprintAudioSource();

        ConfigureModules();

        if (stamina == null)
            Debug.LogWarning("[PlayerController] StaminaManager not found in scene!");
    }

    private void Start()
    {
        GameSaveState.BeginUnsavedSessionGuard();
        Debug.Log($"[PlayerController] Restore gate: {GameSaveState.GetRestoreDebugSummaryForActiveScene()}");
        bool shouldRestoreState = GameSaveState.ShouldRestoreForActiveScene();
        restoredFromSave = TryRestoreFromSave();
        if (shouldRestoreState)
        {
            RestoreInventoryStateFromSave();
            StartCoroutine(DelayedWorldPoseRestoreFromSave());
        }
        else
        {
            RestorePendingShopInventoryCarryover();
        }

        if (!restoredFromSave)
            ForceSpawnForNewGame();

        EnsureValidSpawnOrRecover();
        EnsureCameraRigIsValid();
        EnsureGameplayCameraOwnership();
        StartCoroutine(DelayedSpawnValidation());
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnValidate()
    {
        if (!Application.isPlaying)
            AutoWireReferences(allowAdd: false);
    }

    private void Update()
    {
        if (Time.timeScale == 0f)
        {
            StopSprintLoop();
            return;
        }

        if (locomotionState == null || inputReader == null)
            return;

        inputReader.Tick();
        locomotionState.SetInput(inputReader.MoveInput, inputReader.JumpPressedThisFrame, inputReader.WantsToSprint);

        look?.Tick();
        stance?.Tick();
        motor?.Tick();
        animationDriver?.Tick();
        UpdateSprintLoop();
    }

    public void ConfigureNow()
    {
        AutoWireReferences(allowAdd: false);
        ConfigureModules();
    }

    private void ConfigureModules()
    {
        if (inputReader != null)
            inputReader.Configure(useKeybindManager);

        if (look != null)
            look.Configure(playerCamera, inputReader, mouseSensitivity, useSettingsManager);

        if (stance != null)
        {
            stance.Configure(
                characterController,
                playerCamera,
                inputReader,
                locomotionState,
                standingHeight,
                crouchHeight,
                crouchTransitionSpeed,
                standingCameraY,
                crouchCameraY,
                standingCameraZ,
                crouchCameraZ);
        }

        if (motor != null)
        {
            motor.Configure(
                characterController,
                inputReader,
                locomotionState,
                stamina,
                walkSpeed,
                sprintSpeed,
                crouchSpeed,
                jumpForce,
                gravity);
        }

        if (animationDriver != null)
        {
            animationDriver.Configure(PrepareAnimatorForAnimation(), locomotionState);
        }
    }

    private void AutoWireReferences(bool allowAdd)
    {
        characterController = ResolveComponent(characterController, allowAdd);
        inputReader = ResolveComponent(inputReader, allowAdd);
        locomotionState = ResolveComponent(locomotionState, allowAdd);
        motor = ResolveComponent(motor, allowAdd);
        look = ResolveComponent(look, allowAdd);
        stance = ResolveComponent(stance, allowAdd);
        animationDriver = ResolveComponent(animationDriver, allowAdd);

        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>(true);
    }

    private T ResolveComponent<T>(T existing, bool allowAdd) where T : Component
    {
        if (existing != null)
            return existing;

        T found = GetComponent<T>();
        if (found != null)
            return found;

        if (!allowAdd)
            return null;

        return gameObject.AddComponent<T>();
    }

    private void EnsureSprintAudioSource()
    {
        if (sprintAudioSource == null)
            sprintAudioSource = gameObject.AddComponent<AudioSource>();

        sprintAudioSource.playOnAwake = false;
        sprintAudioSource.loop = true;
        sprintAudioSource.spatialBlend = 0f;
        sprintAudioSource.dopplerLevel = 0f;

        if (sfxMixerGroup != null)
            sprintAudioSource.outputAudioMixerGroup = sfxMixerGroup;
    }

    private void UpdateSprintLoop()
    {
        if (sprintAudioSource == null || sprintLoopSfx == null || locomotionState == null)
            return;

        bool shouldPlay =
            locomotionState.IsGrounded &&
            locomotionState.IsSprinting &&
            locomotionState.IsMoving;

        if (!shouldPlay)
        {
            StopSprintLoop();
            return;
        }

        if (sprintAudioSource.clip != sprintLoopSfx)
            sprintAudioSource.clip = sprintLoopSfx;

        sprintAudioSource.volume = sprintLoopVolume;
        if (!sprintAudioSource.isPlaying)
            sprintAudioSource.Play();
    }

    private void StopSprintLoop()
    {
        if (sprintAudioSource != null && sprintAudioSource.isPlaying)
            sprintAudioSource.Stop();
    }

    private Animator FindPreferredAnimator()
    {
        Animator[] animators = GetComponentsInChildren<Animator>(true);
        Animator best = null;
        int bestScore = int.MinValue;

        for (int i = 0; i < animators.Length; i++)
        {
            Animator candidate = animators[i];
            if (candidate == null)
                continue;

            int score = 0;
            if (candidate.gameObject != gameObject)
                score += 4;
            if (candidate.runtimeAnimatorController != null)
                score += 3;
            if (HasValidAvatar(candidate))
                score += 6;

            if (score <= bestScore)
                continue;

            bestScore = score;
            best = candidate;
        }

        return best;
    }

    private Animator PrepareAnimatorForAnimation()
    {
        Animator preferredAnimator = FindPreferredAnimator();
        if (preferredAnimator == null)
            return null;

        if (preferredAnimator.runtimeAnimatorController == null)
        {
            RuntimeAnimatorController fallbackController = FindFallbackController(preferredAnimator);
            if (fallbackController != null)
                preferredAnimator.runtimeAnimatorController = fallbackController;
        }

        if (!HasValidAvatar(preferredAnimator))
        {
            Avatar fallbackAvatar = FindFallbackAvatar();
            if (fallbackAvatar != null)
                preferredAnimator.avatar = fallbackAvatar;
        }

        preferredAnimator.applyRootMotion = false;
        return preferredAnimator;
    }

    private RuntimeAnimatorController FindFallbackController(Animator preferredAnimator)
    {
        Animator[] animators = GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator candidate = animators[i];
            if (candidate == null || candidate == preferredAnimator)
                continue;

            if (candidate.runtimeAnimatorController != null)
                return candidate.runtimeAnimatorController;
        }

        return null;
    }

    private Avatar FindFallbackAvatar()
    {
        Animator[] animators = GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator candidate = animators[i];
            if (candidate == null)
                continue;

            if (HasValidAvatar(candidate))
                return candidate.avatar;
        }

        return null;
    }

    private static bool HasValidAvatar(Animator animator)
    {
        if (animator == null || animator.avatar == null)
            return false;

        return animator.avatar.isValid;
    }

    public bool IsCrouching => locomotionState != null && locomotionState.IsCrouching;
    public bool IsSprinting => locomotionState != null && locomotionState.IsSprinting;
    public float HorizontalSpeed => locomotionState != null ? locomotionState.HorizontalSpeed : 0f;

    private bool TryRestoreFromSave()
    {
        if (!GameSaveState.TryGetSavedPlayerPose(out Vector3 savedPosition, out float savedYaw))
            return false;

        if (!TryResolveSafeSpawnPosition(savedPosition, out Vector3 safePosition))
            return false;

        ForceTeleport(safePosition, Quaternion.Euler(0f, savedYaw, 0f));
        return true;
    }

    private void RestoreInventoryStateFromSave()
    {
        if (!GameSaveState.ShouldRestoreForActiveScene())
            return;

        if (backpack != null && GameSaveState.TryGetSavedBackpackItemIds(out System.Collections.Generic.List<string> backpackIds))
            backpack.RestoreItemsBySaveIds(backpackIds);

        if (backpack != null && GameSaveState.TryGetSavedBackpackShopItemIds(out System.Collections.Generic.List<string> backpackShopItemIds))
            backpack.RestoreShopItemsByItemIds(backpackShopItemIds);

        if (throwController == null)
            return;

        bool heldRestored = false;
        if (GameSaveState.TryGetSavedHeldItemId(out string heldItemSaveId) &&
            !string.IsNullOrWhiteSpace(heldItemSaveId))
        {
            if (backpack != null)
                backpack.RemoveItemBySaveId(heldItemSaveId);

            heldRestored = throwController.TryHoldItemBySaveId(heldItemSaveId);
        }

        if (heldRestored)
            return;

        if (!GameSaveState.TryGetSavedHeldShopItemId(out string heldShopItemId))
            return;

        if (string.IsNullOrWhiteSpace(heldShopItemId))
            return;

        if (string.Equals(throwController.GetHeldShopItemId(), heldShopItemId, System.StringComparison.OrdinalIgnoreCase))
            return;

        GameObject heldObject = null;
        if (backpack != null)
            heldObject = backpack.RemoveItemByShopItemId(heldShopItemId);

        if (heldObject == null && InventoryPreloader.TrySpawnItemByItemId(heldShopItemId, out GameObject spawned))
            heldObject = spawned;

        if (heldObject == null)
            return;

        Rigidbody rb = heldObject.GetComponent<Rigidbody>();
        if (rb == null)
        {
            Destroy(heldObject);
            return;
        }

        throwController.HoldItem(rb);
    }

    private void RestorePendingShopInventoryCarryover()
    {
        if (!GameSaveState.HasPendingSceneTransitionShopInventoryForActiveScene())
            return;

        if (backpack != null &&
            GameSaveState.TryGetPendingSceneTransitionBackpackShopItemIdsForActiveScene(
                out System.Collections.Generic.List<string> backpackShopItemIds))
        {
            backpack.RestoreShopItemsByItemIds(backpackShopItemIds);
        }

        if (throwController != null &&
            GameSaveState.TryGetPendingSceneTransitionHeldShopItemIdForActiveScene(out string heldShopItemId) &&
            !string.IsNullOrWhiteSpace(heldShopItemId) &&
            !string.Equals(throwController.GetHeldShopItemId(), heldShopItemId, System.StringComparison.OrdinalIgnoreCase))
        {
            GameObject heldObject = null;
            if (backpack != null)
                heldObject = backpack.RemoveItemByShopItemId(heldShopItemId);

            if (heldObject == null && InventoryPreloader.TrySpawnItemByItemId(heldShopItemId, out GameObject spawned))
                heldObject = spawned;

            Rigidbody rb = heldObject != null ? heldObject.GetComponent<Rigidbody>() : null;
            if (rb != null)
                throwController.HoldItem(rb);
            else if (heldObject != null)
                Destroy(heldObject);
        }

        StartCoroutine(ClearPendingShopInventoryCarryoverNextFrame());
    }

    private System.Collections.IEnumerator ClearPendingShopInventoryCarryoverNextFrame()
    {
        yield return null;
        GameSaveState.ClearPendingSceneTransitionShopInventory();
        PlayerPrefs.Save();
    }

    private System.Collections.IEnumerator DelayedWorldPoseRestoreFromSave()
    {
        // Run once after startup objects settle to avoid repeatedly re-applying poses.
        yield return new WaitForSeconds(0.1f);
        GameSaveState.RestoreSavedWorldPickablePoses();
    }

    private bool IsSafeRestorePosition(Vector3 position)
    {
        return TryResolveSafeSpawnPosition(position, out _);
    }

    private void EnsureValidSpawnOrRecover()
    {
        if (TryResolveSafeSpawnPosition(transform.position, out Vector3 correctedCurrentPosition))
        {
            if ((correctedCurrentPosition - transform.position).sqrMagnitude > 0.0001f)
                ForceTeleport(correctedCurrentPosition, transform.rotation);

            return;
        }

        if (explicitSpawnPoint != null &&
            TryTeleportToSafePosition(explicitSpawnPoint.position, explicitSpawnPoint.rotation))
            return;

        if (TryFindTaggedSpawn(primarySpawnTag, out Transform taggedSpawn) &&
            TryTeleportToSafePosition(taggedSpawn.position, taggedSpawn.rotation))
            return;

        if (TryFindTaggedSpawn(secondarySpawnTag, out Transform backupSpawn) &&
            TryTeleportToSafePosition(backupSpawn.position, backupSpawn.rotation))
            return;

        if (TryTeleportToSafeNamedSpawn())
            return;

        if (TryTeleportToSafePosition(sceneDefaultSpawnPosition, sceneDefaultSpawnRotation))
            return;

        if (TryTeleportToSafeAnchor(fallbackAnchorNames, transform.rotation))
            return;

        if (TryTeleportToEmergencyGround(sceneDefaultSpawnPosition, sceneDefaultSpawnRotation))
            return;

        // Last resort: lift the player upward so gravity/collision can recover.
        Vector3 emergency = sceneDefaultSpawnPosition + Vector3.up * 6f;
        ForceTeleport(emergency, sceneDefaultSpawnRotation);
    }

    private void ForceSpawnForNewGame()
    {
        if (TryGetPreferredSpawn(out Vector3 spawnPos, out Quaternion spawnRot) &&
            TryTeleportToSafePosition(spawnPos, spawnRot))
            return;

        if (explicitSpawnPoint != null &&
            TryTeleportToSafePosition(explicitSpawnPoint.position, explicitSpawnPoint.rotation))
            return;

        if (TryFindTaggedSpawn(primarySpawnTag, out Transform primary) &&
            TryTeleportToSafePosition(primary.position, primary.rotation))
            return;

        if (TryFindTaggedSpawn(secondarySpawnTag, out Transform secondary) &&
            TryTeleportToSafePosition(secondary.position, secondary.rotation))
            return;

        if (TryTeleportToSafeNamedSpawn())
            return;

        if (TryTeleportToSafePosition(sceneDefaultSpawnPosition, sceneDefaultSpawnRotation))
            return;

        if (TryTeleportToSafeAnchor(fallbackAnchorNames, transform.rotation))
            return;

        if (TryTeleportToEmergencyGround(sceneDefaultSpawnPosition, sceneDefaultSpawnRotation))
            return;

        Vector3 emergency = sceneDefaultSpawnPosition + Vector3.up * Mathf.Max(2f, standingHeight + 1f);
        ForceTeleport(emergency, sceneDefaultSpawnRotation);
    }

    private bool TryGetPreferredSpawn(out Vector3 position, out Quaternion rotation)
    {
        position = sceneDefaultSpawnPosition;
        rotation = sceneDefaultSpawnRotation;

        if (explicitSpawnPoint != null)
        {
            position = explicitSpawnPoint.position;
            rotation = explicitSpawnPoint.rotation;
            return true;
        }

        if (TryFindTaggedSpawn(primarySpawnTag, out Transform taggedPrimary))
        {
            position = taggedPrimary.position;
            rotation = taggedPrimary.rotation;
            return true;
        }

        if (TryFindTaggedSpawn(secondarySpawnTag, out Transform taggedSecondary))
        {
            position = taggedSecondary.position;
            rotation = taggedSecondary.rotation;
            return true;
        }

        if (spawnPointNames != null)
        {
            for (int i = 0; i < spawnPointNames.Length; i++)
            {
                string pointName = spawnPointNames[i];
                if (string.IsNullOrWhiteSpace(pointName))
                    continue;

                if (!TryFindSceneObjectByName(pointName, out GameObject named))
                    continue;

                position = named.transform.position;
                rotation = named.transform.rotation;
                return true;
            }
        }

        return false;
    }

    private bool TryFindTaggedSpawn(string tagName, out Transform spawn)
    {
        spawn = null;
        if (string.IsNullOrWhiteSpace(tagName))
            return false;

        GameObject tagged = null;
        try
        {
            tagged = GameObject.FindGameObjectWithTag(tagName);
        }
        catch (UnityException)
        {
            return false;
        }

        if (tagged == null)
            return false;

        spawn = tagged.transform;
        return spawn != null;
    }

    private bool TryFindSceneObjectByName(string objectName, out GameObject sceneObject)
    {
        sceneObject = null;
        if (string.IsNullOrWhiteSpace(objectName))
            return false;

        UnityEngine.SceneManagement.Scene scene = gameObject.scene;
        if (scene.IsValid())
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root == null)
                    continue;

                if (root.name == objectName)
                {
                    sceneObject = root;
                    return true;
                }

                Transform[] descendants = root.GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < descendants.Length; j++)
                {
                    Transform descendant = descendants[j];
                    if (descendant == null || descendant.name != objectName)
                        continue;

                    sceneObject = descendant.gameObject;
                    return true;
                }
            }
        }

        sceneObject = GameObject.Find(objectName);
        return sceneObject != null;
    }

    private bool TryTeleportToSafeNamedSpawn()
    {
        if (spawnPointNames == null)
            return false;

        for (int i = 0; i < spawnPointNames.Length; i++)
        {
            string pointName = spawnPointNames[i];
            if (string.IsNullOrWhiteSpace(pointName))
                continue;

            if (!TryFindSceneObjectByName(pointName, out GameObject named))
                continue;

            if (TryTeleportToSafePosition(named.transform.position, named.transform.rotation))
                return true;
        }

        return false;
    }

    private bool TryTeleportToSafeAnchor(string[] anchorNames, Quaternion desiredRotation)
    {
        if (anchorNames == null || anchorNames.Length == 0)
            return false;

        for (int i = 0; i < anchorNames.Length; i++)
        {
            string anchorName = anchorNames[i];
            if (string.IsNullOrWhiteSpace(anchorName))
                continue;

            if (!TryFindSceneObjectByName(anchorName, out GameObject anchor))
                continue;

            Vector3 desiredPosition = anchor.transform.position + Vector3.up * Mathf.Max(1f, standingHeight * 0.6f);
            if (TryTeleportToSafePosition(desiredPosition, desiredRotation))
                return true;
        }

        return false;
    }

    private bool TryTeleportToSafePosition(Vector3 desiredPosition, Quaternion desiredRotation)
    {
        if (!TryResolveSafeSpawnPosition(desiredPosition, out Vector3 safePosition))
            return false;

        ForceTeleport(safePosition, FlattenToYaw(desiredRotation));
        return true;
    }

    private bool TryResolveSafeSpawnPosition(Vector3 desiredPosition, out Vector3 safePosition)
    {
        safePosition = desiredPosition;

        float spacing = Mathf.Max(0.2f, spawnProbeSpacing);
        float controllerRadius = characterController != null
            ? Mathf.Max(0.2f, characterController.radius)
            : 0.5f;
        float controllerHeight = characterController != null
            ? Mathf.Max(1f, characterController.height)
            : Mathf.Max(standingHeight, 1.6f);

        float probeRadius = Mathf.Max(0.15f, controllerRadius * 0.9f);
        float castStartHeight = Mathf.Max(2f, controllerHeight + 1f);
        float maxCastDistance = Mathf.Max(1f, spawnGroundCheckDistance + castStartHeight);
        float maxDrop = Mathf.Max(0.5f, maxAllowedGroundDrop);
        float maxRise = Mathf.Max(0f, maxAllowedGroundRise);
        float minWalkableDot = Mathf.Cos(Mathf.Clamp(maxSpawnSlopeAngle, 1f, 89f) * Mathf.Deg2Rad);
        int collisionMask = GetSpawnCollisionMask();

        for (int i = 0; i < SpawnProbePattern.Length; i++)
        {
            Vector3 offset = SpawnProbePattern[i] * spacing;
            Vector3 samplePosition = desiredPosition + new Vector3(offset.x, 0f, offset.z);
            Vector3 castStart = samplePosition + Vector3.up * castStartHeight;

            if (!TrySphereCastGround(castStart, probeRadius, maxCastDistance, collisionMask, out RaycastHit hit))
                continue;

            if (hit.normal.y < minWalkableDot)
                continue;

            if (hit.point.y > desiredPosition.y + maxRise)
                continue;

            float verticalDelta = desiredPosition.y - hit.point.y;
            if (verticalDelta > maxDrop || verticalDelta < -maxDrop)
                continue;

            Vector3 candidate = samplePosition;
            candidate.y = hit.point.y + (controllerHeight * 0.5f) + spawnClearancePadding;

            if (!HasCapsuleClearance(candidate, controllerHeight, controllerRadius, collisionMask))
                continue;

            float supportRadius = Mathf.Max(0.25f, controllerRadius * 0.75f);
            if (!HasStableGroundSupport(candidate, controllerHeight, supportRadius, minWalkableDot, collisionMask))
                continue;

            safePosition = candidate;
            return true;
        }

        return false;
    }

    private bool TryTeleportToEmergencyGround(Vector3 originPosition, Quaternion desiredRotation)
    {
        if (!TryResolveEmergencySpawnPosition(originPosition, out Vector3 safePosition))
            return false;

        ForceTeleport(safePosition, FlattenToYaw(desiredRotation));
        return true;
    }

    private bool TryResolveEmergencySpawnPosition(Vector3 originPosition, out Vector3 safePosition)
    {
        safePosition = originPosition;

        float controllerRadius = characterController != null
            ? Mathf.Max(0.2f, characterController.radius)
            : 0.5f;
        float controllerHeight = characterController != null
            ? Mathf.Max(1f, characterController.height)
            : Mathf.Max(standingHeight, 1.6f);
        float probeRadius = Mathf.Max(0.15f, controllerRadius * 0.9f);
        float spacing = Mathf.Max(1.5f, spawnProbeSpacing * 3f);
        float castStartHeight = Mathf.Max(10f, spawnGroundCheckDistance + 4f);
        float maxCastDistance = Mathf.Max(60f, spawnGroundCheckDistance * 5f);
        float maxAllowedAboveOrigin = Mathf.Max(0.5f, maxAllowedGroundDrop);
        float minWalkableDot = Mathf.Cos(Mathf.Clamp(maxSpawnSlopeAngle, 1f, 89f) * Mathf.Deg2Rad);
        int collisionMask = GetSpawnCollisionMask();
        const int maxRing = 14;

        for (int ring = 0; ring <= maxRing; ring++)
        {
            for (int x = -ring; x <= ring; x++)
            {
                for (int z = -ring; z <= ring; z++)
                {
                    if (ring > 0 && Mathf.Abs(x) != ring && Mathf.Abs(z) != ring)
                        continue;

                    Vector3 samplePosition = originPosition + new Vector3(x * spacing, 0f, z * spacing);
                    Vector3 castStart = samplePosition + Vector3.up * castStartHeight;

                    if (!TrySphereCastGround(castStart, probeRadius, maxCastDistance, collisionMask, out RaycastHit hit))
                        continue;

                    // Reject overhead surfaces (ex: roof/ceiling) when trying to recover ground spawn.
                    if (hit.point.y > originPosition.y + maxAllowedAboveOrigin)
                        continue;

                    if (hit.normal.y < minWalkableDot)
                        continue;

                    Vector3 candidate = samplePosition;
                    candidate.y = hit.point.y + (controllerHeight * 0.5f) + spawnClearancePadding;

                    if (!HasCapsuleClearance(candidate, controllerHeight, controllerRadius, collisionMask))
                        continue;

                    float supportRadius = Mathf.Max(0.25f, controllerRadius * 0.75f);
                    if (!HasStableGroundSupport(candidate, controllerHeight, supportRadius, minWalkableDot, collisionMask))
                        continue;

                    safePosition = candidate;
                    return true;
                }
            }
        }

        return false;
    }

    private bool HasCapsuleClearance(Vector3 centerPosition, float height, float radius, int collisionMask)
    {
        float safeRadius = Mathf.Max(0.1f, radius - spawnClearancePadding);
        float safeHeight = Mathf.Max(height, safeRadius * 2f + 0.05f);
        float halfHeight = safeHeight * 0.5f;
        float centerOffset = Mathf.Max(0f, halfHeight - safeRadius);
        Vector3 pointTop = centerPosition + Vector3.up * centerOffset;
        Vector3 pointBottom = centerPosition + Vector3.down * centerOffset;

        Collider[] overlaps = Physics.OverlapCapsule(
            pointTop,
            pointBottom,
            safeRadius,
            collisionMask,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < overlaps.Length; i++)
        {
            Collider overlap = overlaps[i];
            if (overlap == null)
                continue;

            if (overlap.transform.IsChildOf(transform))
                continue;

            return false;
        }

        return true;
    }

    private bool HasStableGroundSupport(Vector3 centerPosition, float height, float supportRadius, float minWalkableDot, int collisionMask)
    {
        float feetY = centerPosition.y - (height * 0.5f) - spawnClearancePadding;
        float checkStartHeight = Mathf.Max(0.8f, height * 0.8f);
        float maxSupportDelta =
            supportRadius * Mathf.Tan(Mathf.Clamp(maxSpawnSlopeAngle, 1f, 89f) * Mathf.Deg2Rad) + 0.12f;
        float castDistance = checkStartHeight + maxSupportDelta + 0.6f;
        float probeRadius = Mathf.Clamp(supportRadius * 0.25f, 0.05f, 0.15f);

        Vector3[] supportOffsets =
        {
            Vector3.zero,
            Vector3.right * supportRadius,
            Vector3.left * supportRadius,
            Vector3.forward * supportRadius,
            Vector3.back * supportRadius
        };

        for (int i = 0; i < supportOffsets.Length; i++)
        {
            Vector3 offset = supportOffsets[i];
            Vector3 start = new Vector3(
                centerPosition.x + offset.x,
                feetY + checkStartHeight,
                centerPosition.z + offset.z);

            if (!TrySphereCastGround(start, probeRadius, castDistance, collisionMask, out RaycastHit hit))
                return false;

            if (hit.normal.y < minWalkableDot)
                return false;

            if (Mathf.Abs(hit.point.y - feetY) > maxSupportDelta)
                return false;
        }

        return true;
    }

    private int GetSpawnCollisionMask()
    {
        // Include all normal raycast layers; self-collision is handled by temporarily
        // disabling the CharacterController while probing.
        return Physics.DefaultRaycastLayers;
    }

    private bool TrySphereCastGround(Vector3 castStart, float probeRadius, float maxCastDistance, int collisionMask, out RaycastHit hit)
    {
        RaycastHit[] hits = Physics.SphereCastAll(
            castStart,
            probeRadius,
            Vector3.down,
            maxCastDistance,
            collisionMask,
            QueryTriggerInteraction.Ignore);

        if (hits == null || hits.Length == 0)
        {
            hit = default;
            return false;
        }

        float closestDistance = float.MaxValue;
        RaycastHit bestHit = default;
        bool found = false;

        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit candidate = hits[i];
            Collider collider = candidate.collider;
            if (collider == null)
                continue;

            if (collider.transform.IsChildOf(transform))
                continue;

            if (candidate.distance >= closestDistance)
                continue;

            closestDistance = candidate.distance;
            bestHit = candidate;
            found = true;
        }

        hit = bestHit;
        return found;
    }

    private static Quaternion FlattenToYaw(Quaternion rotation)
    {
        Vector3 euler = rotation.eulerAngles;
        return Quaternion.Euler(0f, euler.y, 0f);
    }

    private void ForceTeleport(Vector3 position, Quaternion rotation)
    {
        bool wasEnabled = characterController != null && characterController.enabled;
        if (characterController != null && wasEnabled)
            characterController.enabled = false;

        transform.SetPositionAndRotation(position, rotation);

        if (characterController != null && wasEnabled)
            characterController.enabled = true;
    }

    private System.Collections.IEnumerator DelayedSpawnValidation()
    {
        yield return null;
        EnsureValidSpawnOrRecover();
        EnsureCameraRigIsValid();
        EnsureGameplayCameraOwnership();
        yield return new WaitForSeconds(0.15f);
        EnsureValidSpawnOrRecover();
        EnsureCameraRigIsValid();
        EnsureGameplayCameraOwnership();
        yield return new WaitForSeconds(0.75f);
        EnsureValidSpawnOrRecover();
        EnsureCameraRigIsValid();
        EnsureGameplayCameraOwnership();
    }

    private void EnsureCameraRigIsValid()
    {
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>(true);

        if (playerCamera == null)
            return;

        if (!playerCamera.enabled)
            playerCamera.enabled = true;

        Transform camTransform = playerCamera.transform;
        if (!camTransform.IsChildOf(transform))
            camTransform.SetParent(transform, true);

        // Several systems rely on Camera.main; ensure the player camera resolves as main camera.
        if (!playerCamera.CompareTag("MainCamera"))
            playerCamera.tag = "MainCamera";

        Vector3 localPos = camTransform.localPosition;
        Vector3 worldOffset = camTransform.position - transform.position;
        bool invalidWorldOffset = worldOffset.sqrMagnitude > 16f;
        bool invalidPosition =
            Mathf.Abs(localPos.x) > 2f ||
            Mathf.Abs(localPos.z) > 2f ||
            localPos.y < -0.5f ||
            localPos.y > 3f;

        if (invalidPosition || invalidWorldOffset)
            camTransform.localPosition = new Vector3(0f, standingCameraY, standingCameraZ);

        Vector3 localEuler = camTransform.localEulerAngles;
        float pitch = localEuler.x;
        if (pitch > 180f)
            pitch -= 360f;
        float yaw = localEuler.y;
        if (yaw > 180f)
            yaw -= 360f;
        float roll = localEuler.z;
        if (roll > 180f)
            roll -= 360f;

        bool invalidRotation =
            Mathf.Abs(yaw) > 5f ||
            Mathf.Abs(roll) > 5f ||
            pitch < -89f ||
            pitch > 89f;

        if (invalidRotation)
            camTransform.localRotation = Quaternion.Euler(Mathf.Clamp(pitch, -80f, 80f), 0f, 0f);
    }

    private void EnsureGameplayCameraOwnership()
    {
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>(true);

        if (playerCamera == null)
            return;

        if (!playerCamera.enabled)
            playerCamera.enabled = true;

        Camera[] cameras = FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < cameras.Length; i++)
        {
            Camera cam = cameras[i];
            if (cam == null || cam == playerCamera)
                continue;

            // Keep minimap/render texture cameras.
            if (cam.targetTexture != null)
                continue;

            // Keep non-main display cameras untouched.
            if (cam.targetDisplay != 0)
                continue;

            // Disable any other full-screen camera to prevent accidental build-time camera takeover.
            if (cam.enabled)
                cam.enabled = false;

            AudioListener listener = cam.GetComponent<AudioListener>();
            if (listener != null && listener.enabled)
                listener.enabled = false;
        }
    }
}
