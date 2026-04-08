using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using System;

public class OxygenTank : MonoBehaviour
{
    private const string DefaultOutlineShaderName = "Lurk/OutlineUnlit";
    private static readonly Color DefaultOutlineColor = new Color(0.2f, 0.95f, 1f, 0.95f);
    private const float DefaultOutlineWidth = 0.035f;
    private const float DefaultFarGlowDistance = 12f;
    private const float DefaultNearGlowDistance = 2f;
    private const float DefaultFarGlowMultiplier = 0.2f;
    private const float DefaultNearGlowMultiplier = 1f;
    private const float DefaultLookAngleThreshold = 20f;

    [SerializeField] private float interactRange = 2f;
    [SerializeField] private bool scaleInteractRangeWithPlayer = true;
    [SerializeField] private string persistentId;
    [Header("Outline Glow")]
    [SerializeField] private Renderer[] glowRenderers;
    [SerializeField] private Color outlineColor = default;
    [SerializeField] private float outlineWidth = DefaultOutlineWidth;
    [SerializeField] private Shader outlineShader;
    [SerializeField] private string outlineShaderName = DefaultOutlineShaderName;
    [SerializeField] private float farGlowDistance = DefaultFarGlowDistance;
    [SerializeField] private float nearGlowDistance = DefaultNearGlowDistance;
    [SerializeField] private float farGlowMultiplier = DefaultFarGlowMultiplier;
    [SerializeField] private float nearGlowMultiplier = DefaultNearGlowMultiplier;
    [Header("Look Detection")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float lookAngleThreshold = DefaultLookAngleThreshold;
    [SerializeField] private bool requireLineOfSight = true;
    [SerializeField] private bool strictLineOfSightForGlow = false;
    [SerializeField] private LayerMask visibilityMask = ~0;
    [SerializeField] private bool useKeybindManager = true;

    private OxygenManager oxygen;
    private Transform player;
    private readonly List<Renderer> outlineRenderers = new List<Renderer>();
    private Material outlineMaterial;
    private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
    private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");

    public float InteractRange => GetEffectiveInteractRange();

    private void Awake()
    {
        ApplyRuntimeDefaults();

        if (glowRenderers == null || glowRenderers.Length == 0)
            glowRenderers = GetComponentsInChildren<Renderer>(true);

        CreateOutlineMaterial();
        BuildOutlineMeshes();
    }

    private void Start()
    {
        EnsurePersistentId();

        if (GameSaveState.IsTankCollected(GetSaveId()))
        {
            Debug.Log($"[OXYGEN] Tank hidden from save state: id={GetSaveId()}");
            Destroy(gameObject);
            return;
        }

        oxygen = FindFirstObjectByType<OxygenManager>();
        player = GameObject.FindGameObjectWithTag("Player")?.transform;
        if (playerCamera == null) playerCamera = Camera.main;

        if (oxygen == null) Debug.LogError("OxygenTank: OxygenManager not found in scene!");
        if (player == null) Debug.LogError("OxygenTank: Player tag not found. Tag your Player as 'Player'.");
    }

    private void OnEnable()
    {
        SetOutlineEnabled(true);
    }

    private void Update()
    {
        UpdateGlow();

        if (oxygen == null || player == null) return;
        bool canInteract = TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Interact)
            || TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Pickup);
        if (!canInteract) return;

        float dist = Vector3.Distance(player.position, transform.position);
        float effectiveRange = GetEffectiveInteractRange();

        if (dist <= effectiveRange && WasCollectPressedThisFrame())
        {
            oxygen.AddTank();
            GameSaveState.MarkTankCollected(GetSaveId());
            Destroy(gameObject);
        }
    }

    private void OnDisable()
    {
        ClearGlow();
    }

    private void UpdateGlow()
    {
        bool shouldShowGlow = IsCameraLookingAtTank();
        SetOutlineEnabled(shouldShowGlow);
        if (!shouldShowGlow) return;

        if (outlineMaterial != null)
        {
            float brightness = farGlowMultiplier;
            if (player != null)
            {
                float distance = Vector3.Distance(player.position, transform.position);
                float t = Mathf.InverseLerp(farGlowDistance, nearGlowDistance, distance);
                brightness = Mathf.Lerp(farGlowMultiplier, nearGlowMultiplier, t);
            }

            Color dynamicOutlineColor = new Color(
                outlineColor.r * brightness,
                outlineColor.g * brightness,
                outlineColor.b * brightness,
                Mathf.Clamp01(outlineColor.a * brightness)
            );

            outlineMaterial.SetColor(OutlineColorId, dynamicOutlineColor);
            outlineMaterial.SetFloat(OutlineWidthId, Mathf.Max(0.001f, outlineWidth));
        }
    }

    private bool IsCameraLookingAtTank()
    {
        Camera cam = ResolvePlayerCamera();
        if (cam == null) return false;

        Bounds bounds = GetTankBounds();
        Vector3 target = bounds.center;
        Vector3 toTarget = target - cam.transform.position;
        float distance = toTarget.magnitude;
        if (distance <= 0.01f) return true;

        float angle = Vector3.Angle(cam.transform.forward, toTarget);
        if (angle > lookAngleThreshold) return false;

        if (!requireLineOfSight) return true;

        RaycastHit[] hits = Physics.RaycastAll(
            cam.transform.position,
            toTarget.normalized,
            distance,
            visibilityMask,
            QueryTriggerInteraction.Collide
        );

        if (hits != null && hits.Length > 0)
        {
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            bool sawTankHit = false;
            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitTransform = hits[i].transform;
                if (hitTransform == null) continue;

                // Ignore player's own colliders and tank's own children.
                if (player != null && (hitTransform == player || hitTransform.IsChildOf(player)))
                    continue;
                if (hitTransform == transform || hitTransform.IsChildOf(transform))
                {
                    sawTankHit = true;
                    if (!strictLineOfSightForGlow)
                        return true;

                    continue;
                }

                // A non-tank object blocks glow only in strict LOS mode.
                if (strictLineOfSightForGlow)
                    return false;
            }

            return sawTankHit;
        }

        return true;
    }

    private Camera ResolvePlayerCamera()
    {
        if (playerCamera != null && playerCamera.isActiveAndEnabled)
            return playerCamera;

        if (Camera.main != null && Camera.main.isActiveAndEnabled)
            return Camera.main;

        if (player != null)
        {
            Camera camInPlayer = player.GetComponentInChildren<Camera>(true);
            if (camInPlayer != null && camInPlayer.isActiveAndEnabled)
                return camInPlayer;
        }

        return null;
    }

    private Bounds GetTankBounds()
    {
        if (glowRenderers == null || glowRenderers.Length == 0)
            return new Bounds(transform.position, Vector3.one);

        bool initialized = false;
        Bounds combined = default;

        for (int i = 0; i < glowRenderers.Length; i++)
        {
            Renderer r = glowRenderers[i];
            if (r == null) continue;

            if (!initialized)
            {
                combined = r.bounds;
                initialized = true;
            }
            else
            {
                combined.Encapsulate(r.bounds);
            }
        }

        return initialized ? combined : new Bounds(transform.position, Vector3.one);
    }

    private void ClearGlow()
    {
        SetOutlineEnabled(false);
    }

    private void CreateOutlineMaterial()
    {
        Shader shaderToUse = ResolveOutlineShader();
        if (shaderToUse == null)
        {
            Debug.LogError($"OxygenTank: Outline shader '{outlineShaderName}' not found. Assign the shader in OxygenTank or include it in Always Included Shaders.");
            return;
        }

        outlineMaterial = new Material(shaderToUse)
        {
            name = "OxygenTank_Outline_Instance"
        };

        outlineMaterial.SetColor(OutlineColorId, outlineColor);
        outlineMaterial.SetFloat(OutlineWidthId, Mathf.Max(0.001f, outlineWidth));
    }

    private void BuildOutlineMeshes()
    {
        if (outlineMaterial == null || glowRenderers == null) return;

        for (int i = 0; i < glowRenderers.Length; i++)
        {
            Renderer sourceRenderer = glowRenderers[i];
            if (sourceRenderer == null) continue;

            MeshFilter sourceMeshFilter = sourceRenderer.GetComponent<MeshFilter>();
            Mesh sourceMesh = sourceMeshFilter != null ? sourceMeshFilter.sharedMesh : null;
            if (sourceMesh == null) continue;

            GameObject outlineObject = new GameObject("OutlineMesh");
            outlineObject.transform.SetParent(sourceRenderer.transform, false);
            outlineObject.layer = sourceRenderer.gameObject.layer;

            MeshFilter outlineMeshFilter = outlineObject.AddComponent<MeshFilter>();
            outlineMeshFilter.sharedMesh = sourceMesh;

            MeshRenderer outlineMeshRenderer = outlineObject.AddComponent<MeshRenderer>();
            outlineMeshRenderer.sharedMaterial = outlineMaterial;
            outlineMeshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            outlineMeshRenderer.receiveShadows = false;
            outlineMeshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            outlineMeshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            outlineRenderers.Add(outlineMeshRenderer);
        }
    }

    private void SetOutlineEnabled(bool enabled)
    {
        for (int i = 0; i < outlineRenderers.Count; i++)
        {
            Renderer outlineRenderer = outlineRenderers[i];
            if (outlineRenderer != null)
                outlineRenderer.enabled = enabled;
        }
    }

    private void OnDestroy()
    {
        if (outlineMaterial != null)
            Destroy(outlineMaterial);
    }

    private void EnsurePersistentId()
    {
        if (!string.IsNullOrWhiteSpace(persistentId))
            return;

        // Use a stable scene hierarchy path instead of world position.
        // Position-based IDs can become stale when transforms or prefab offsets change.
        persistentId = $"tank:{BuildHierarchyPath(transform)}";
    }

    private string GetSaveId()
    {
        EnsurePersistentId();
        string sceneName = gameObject.scene.name;
        return $"{sceneName}:{persistentId}";
    }

    private static string BuildHierarchyPath(Transform t)
    {
        if (t == null)
            return "unknown";

        System.Text.StringBuilder builder = new System.Text.StringBuilder(128);
        Transform current = t;
        while (current != null)
        {
            string segmentName = string.IsNullOrWhiteSpace(current.name) ? "unnamed" : current.name.Replace(":", "_");
            string segment = $"{segmentName}[{current.GetSiblingIndex()}]";
            if (builder.Length == 0)
                builder.Insert(0, segment);
            else
                builder.Insert(0, $"{segment}/");

            current = current.parent;
        }

        return builder.ToString();
    }

    private bool WasCollectPressedThisFrame()
    {
        if (useKeybindManager && KeybindManager.Instance != null)
            return KeybindManager.Instance.WasPressedThisFrame(KeybindManager.ACTION_EQUIP);

        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
    }

    private float GetEffectiveInteractRange()
    {
        float baseRange = Mathf.Max(0.1f, interactRange);
        if (!scaleInteractRangeWithPlayer)
            return baseRange;

        float scale = 1f;
        if (player != null)
        {
            Vector3 lossy = player.lossyScale;
            scale = Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z));
            if (scale <= 0.0001f)
                scale = Mathf.Abs(lossy.y);
        }

        return baseRange * Mathf.Max(1f, scale);
    }

    private Shader ResolveOutlineShader()
    {
        if (outlineShader != null)
            return outlineShader;

        string shaderName = string.IsNullOrWhiteSpace(outlineShaderName) ? DefaultOutlineShaderName : outlineShaderName;
        Shader resolved = Shader.Find(shaderName);
        if (resolved != null)
            return resolved;

        return null;
    }

    private void ApplyRuntimeDefaults()
    {
        if (string.IsNullOrWhiteSpace(outlineShaderName))
            outlineShaderName = DefaultOutlineShaderName;

        if (outlineWidth <= 0.0001f)
            outlineWidth = DefaultOutlineWidth;

        if (lookAngleThreshold <= 0.01f)
            lookAngleThreshold = DefaultLookAngleThreshold;

        if (farGlowDistance <= 0f)
            farGlowDistance = DefaultFarGlowDistance;

        if (nearGlowDistance <= 0f)
            nearGlowDistance = DefaultNearGlowDistance;

        if (farGlowMultiplier <= 0f && nearGlowMultiplier <= 0f)
        {
            farGlowMultiplier = DefaultFarGlowMultiplier;
            nearGlowMultiplier = DefaultNearGlowMultiplier;
        }
        else
        {
            if (farGlowMultiplier <= 0f)
                farGlowMultiplier = DefaultFarGlowMultiplier;
            if (nearGlowMultiplier <= 0f)
                nearGlowMultiplier = DefaultNearGlowMultiplier;
        }

        if (outlineColor.a <= 0.0001f &&
            outlineColor.r <= 0.0001f &&
            outlineColor.g <= 0.0001f &&
            outlineColor.b <= 0.0001f)
        {
            outlineColor = DefaultOutlineColor;
        }

        if (visibilityMask.value == 0)
            visibilityMask = ~0;
    }
}
