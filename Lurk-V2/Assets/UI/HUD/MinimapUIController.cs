using System.Collections.Generic;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class MinimapUIController : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform playerTarget;

    [Header("Canvas")]
    [SerializeField] private Canvas targetCanvas;
    [SerializeField] private Vector2 minimapSize = new Vector2(180f, 180f);
    [SerializeField] private Vector2 minimapMargin = new Vector2(24f, 24f);
    [SerializeField] private bool alwaysRenderBehindHUD = true;
    [SerializeField] private bool dockBelowTopLeftHUD = true;
    [SerializeField] private RectTransform dockReferenceRect;
    [SerializeField] private Vector2 dockOffset = new Vector2(0f, -12f);

    [Header("Expand Toggle")]
    [SerializeField] private bool allowExpandToggle = true;
    [SerializeField] private Key expandToggleKey = Key.M;
    [SerializeField, Range(0.35f, 0.95f)] private float expandedSizeScreenPercent = 0.72f;
    [SerializeField] private bool expandedBringToFront = true;

    [Header("Camera")]
    [SerializeField] private float minimapHeight = 25f;
    [SerializeField] private float minimapFollowLerp = 15f;
    [SerializeField] private float orthographicSize = 18f;
    [SerializeField] private float minZoomSize = 10f;
    [SerializeField] private float maxZoomSize = 34f;
    [SerializeField] private float mouseWheelZoomStep = 1.5f;
    [SerializeField] private bool rotateWithPlayer = false;
    [SerializeField] private LayerMask minimapCullingMask = ~0;
    [SerializeField] private bool fallbackToDefaultLayerIfEmpty = true;
    [SerializeField] private int renderTextureSize = 512;

    [Header("Vertical Slice Culling")]
    [SerializeField] private bool clipAbovePlayerHeight = true;
    [SerializeField] private float maxVisibleHeightAbovePlayer = 5f;
    [SerializeField] private float extraVisibleDepthBelowPlayer = 40f;

    [Header("Hide From Minimap")]
    [Tooltip("Objects to hide only in the minimap (for example: FloorAsRoof, Objects).")]
    [SerializeField] private Transform[] hideFromMinimapRoots;
    [Tooltip("Auto-hide roots when object names contain these keywords (case-insensitive).")]
    [SerializeField] private string[] autoHideNameKeywords = { "roof", "ceiling", "floorasroof" };
    [Tooltip("Create this layer in Tags & Layers, then keep it excluded from minimap camera culling.")]
    [SerializeField] private string minimapHiddenLayerName = "MinimapHidden";

    [Header("Pickable Indicator")]
    [SerializeField] private float nearbyPickableRadius = 4f;
    [SerializeField] private LayerMask pickableMask = ~0;
    [SerializeField] private string pickableIndicatorText = "?";

    [Header("Oxygen Indicator")]
    [SerializeField] private float nearbyOxygenRadius = 12f;
    [SerializeField] private LayerMask oxygenMask = ~0;
    [SerializeField] private string oxygenIndicatorText = "O2";
    [SerializeField] private Color oxygenIndicatorColor = new Color(0.2f, 0.95f, 1f, 1f);

    private Camera minimapCamera;
    private RenderTexture minimapTexture;

    private RectTransform panelRoot;
    private RawImage minimapImage;
    private TextMeshProUGUI playerMarker;
    private TextMeshProUGUI pickableMarker;
    private TextMeshProUGUI oxygenMarker;
    private Slider zoomSlider;
    private TextMeshProUGUI zoomLabel;
    private RectTransform canvasRect;
    private readonly Vector3[] tempDockCorners = new Vector3[4];

    private readonly Collider[] nearbyHits = new Collider[64];
    private readonly Dictionary<Transform, int> originalLayers = new Dictionary<Transform, int>();
    private int minimapHiddenLayer = -1;
    private bool isExpanded;

    private void Reset()
    {
        playerTarget = transform;
    }

    private void Awake()
    {
        if (playerTarget == null)
            playerTarget = transform;

        if (targetCanvas == null)
            targetCanvas = FindBestCanvas();

        AutoFindDefaultHideRoots();
        SetupMinimapHiddenLayer();
        ApplyHiddenLayerToConfiguredRoots();
        ResolveCanvasRect();
        AutoFindDockReferenceIfNeeded();

        EnsureMinimapCamera();
        EnsureMinimapUI();
    }

    private void LateUpdate()
    {
        HandleExpandToggleInput();

        if (playerTarget == null || minimapCamera == null)
            return;

        UpdateVisibility();
        EnforcePanelOrdering();
        UpdateDockedPanelPosition();
        UpdateZoomControls();
        UpdateCameraFollow();
        UpdatePickableIndicator();
    }

    private void OnDestroy()
    {
        if (minimapTexture != null)
            minimapTexture.Release();

        RestoreOriginalLayers();
    }

    private void EnsureMinimapCamera()
    {
        GameObject camObject = new GameObject("MinimapCamera_Runtime");
        camObject.transform.SetParent(transform, false);

        minimapCamera = camObject.AddComponent<Camera>();
        minimapCamera.orthographic = true;
        minimapCamera.orthographicSize = Mathf.Clamp(orthographicSize, minZoomSize, maxZoomSize);
        minimapCamera.cullingMask = ResolveEffectiveMinimapMask();
        if (minimapHiddenLayer >= 0)
            minimapCamera.cullingMask &= ~(1 << minimapHiddenLayer);

        minimapCamera.clearFlags = CameraClearFlags.SolidColor;
        minimapCamera.backgroundColor = new Color(0.05f, 0.08f, 0.12f, 1f);
        minimapCamera.nearClipPlane = 0.1f;
        minimapCamera.farClipPlane = 100f;

        minimapTexture = new RenderTexture(renderTextureSize, renderTextureSize, 16)
        {
            name = "RT_Minimap"
        };

        minimapCamera.targetTexture = minimapTexture;
    }

    private int ResolveEffectiveMinimapMask()
    {
        int resolvedMask = minimapCullingMask.value;
        if (!fallbackToDefaultLayerIfEmpty)
            return resolvedMask;

        if (SceneHasAnyRendererInMask(resolvedMask))
            return resolvedMask;

        int defaultLayer = LayerMask.NameToLayer("Default");
        if (defaultLayer >= 0)
            resolvedMask |= (1 << defaultLayer);

        Debug.LogWarning("[MinimapUIController] Minimap mask had no visible renderers. Default layer was added as fallback.");
        return resolvedMask;
    }

    private bool SceneHasAnyRendererInMask(int mask)
    {
        Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled)
                continue;

            int layerBit = 1 << renderer.gameObject.layer;
            if ((mask & layerBit) != 0)
                return true;
        }

        return false;
    }

    private void EnsureMinimapUI()
    {
        if (targetCanvas == null)
        {
            Debug.LogWarning("[MinimapUIController] No Canvas found in scene. Minimap UI was not created.");
            return;
        }

        GameObject panel = new GameObject("MinimapPanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(targetCanvas.transform, false);
        if (alwaysRenderBehindHUD)
            panel.transform.SetAsFirstSibling();

        panelRoot = panel.GetComponent<RectTransform>();
        panelRoot.anchorMin = new Vector2(0f, 1f);
        panelRoot.anchorMax = new Vector2(0f, 1f);
        panelRoot.pivot = new Vector2(0f, 1f);
        panelRoot.sizeDelta = minimapSize;
        panelRoot.anchoredPosition = new Vector2(minimapMargin.x, -minimapMargin.y);

        Image panelImage = panel.GetComponent<Image>();
        panelImage.color = new Color(0f, 0f, 0f, 0.45f);

        GameObject mapImageObj = new GameObject("Minimap", typeof(RectTransform), typeof(RawImage));
        mapImageObj.transform.SetParent(panelRoot, false);
        RectTransform mapRect = mapImageObj.GetComponent<RectTransform>();
        mapRect.anchorMin = Vector2.zero;
        mapRect.anchorMax = Vector2.one;
        mapRect.offsetMin = new Vector2(6f, 6f);
        mapRect.offsetMax = new Vector2(-6f, -6f);

        minimapImage = mapImageObj.GetComponent<RawImage>();
        minimapImage.texture = minimapTexture;

        playerMarker = CreateTextMarker(mapRect, "PlayerMarker", "\u25B2", new Color(0.2f, 1f, 0.2f), 26f);
        playerMarker.alignment = TextAlignmentOptions.Center;
        RectTransform playerRect = playerMarker.rectTransform;
        playerRect.anchorMin = new Vector2(0.5f, 0.5f);
        playerRect.anchorMax = new Vector2(0.5f, 0.5f);
        playerRect.pivot = new Vector2(0.5f, 0.5f);
        playerRect.anchoredPosition = Vector2.zero;
        playerRect.sizeDelta = new Vector2(30f, 30f);

        pickableMarker = CreateTextMarker(mapRect, "PickableNearbyMarker", pickableIndicatorText, Color.yellow, 34f);
        pickableMarker.alignment = TextAlignmentOptions.Center;
        RectTransform pickableRect = pickableMarker.rectTransform;
        pickableRect.anchorMin = new Vector2(0.5f, 0.5f);
        pickableRect.anchorMax = new Vector2(0.5f, 0.5f);
        pickableRect.pivot = new Vector2(0.5f, 0.5f);
        pickableRect.anchoredPosition = Vector2.zero;
        pickableRect.sizeDelta = new Vector2(32f, 32f);
        pickableMarker.enabled = false;

        oxygenMarker = CreateTextMarker(mapRect, "OxygenNearbyMarker", oxygenIndicatorText, oxygenIndicatorColor, 24f);
        oxygenMarker.alignment = TextAlignmentOptions.Center;
        RectTransform oxygenRect = oxygenMarker.rectTransform;
        oxygenRect.anchorMin = new Vector2(0.5f, 0.5f);
        oxygenRect.anchorMax = new Vector2(0.5f, 0.5f);
        oxygenRect.pivot = new Vector2(0.5f, 0.5f);
        oxygenRect.anchoredPosition = Vector2.zero;
        oxygenRect.sizeDelta = new Vector2(38f, 22f);
        oxygenMarker.enabled = false;

        CreateZoomControls(panelRoot);
        ApplyZoomValue(minimapCamera.orthographicSize, syncSlider: true);
    }

    private TextMeshProUGUI CreateTextMarker(Transform parent, string name, string text, Color color, float fontSize)
    {
        GameObject markerObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        markerObject.transform.SetParent(parent, false);

        TextMeshProUGUI marker = markerObject.GetComponent<TextMeshProUGUI>();
        marker.text = text;
        marker.fontSize = fontSize;
        marker.color = color;
        marker.raycastTarget = false;

        return marker;
    }

    private Canvas FindBestCanvas()
    {
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Canvas fallback = null;
        Canvas hudCanvas = null;

        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null)
                continue;

            if (fallback == null)
                fallback = canvas;

            if (hudCanvas == null && (canvas.name == "HUD Canvas" || canvas.name == "HUDCanvas"))
                hudCanvas = canvas;

            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay || canvas.renderMode == RenderMode.ScreenSpaceCamera)
            {
                if (hudCanvas != null)
                    return hudCanvas;
            }
        }

        if (hudCanvas != null)
            return hudCanvas;

        return fallback;
    }

    private void UpdateVisibility()
    {
        if (panelRoot == null)
            return;

        const bool shouldShow = true;
        if (panelRoot.gameObject.activeSelf != shouldShow)
            panelRoot.gameObject.SetActive(shouldShow);
    }

    private void EnforcePanelOrdering()
    {
        if (!alwaysRenderBehindHUD || panelRoot == null)
            return;

        if (panelRoot.transform.GetSiblingIndex() != 0)
            panelRoot.transform.SetAsFirstSibling();
    }

    private void ResolveCanvasRect()
    {
        if (targetCanvas == null)
            return;

        canvasRect = targetCanvas.GetComponent<RectTransform>();
    }

    private void AutoFindDockReferenceIfNeeded()
    {
        if (!dockBelowTopLeftHUD || dockReferenceRect != null || targetCanvas == null)
            return;

        dockReferenceRect = FindRectInCanvas("StaminaBar");
        if (dockReferenceRect == null) dockReferenceRect = FindRectInCanvas("OxygenBar");
        if (dockReferenceRect == null) dockReferenceRect = FindRectInCanvas("HealthBar");
    }

    private RectTransform FindRectInCanvas(string name)
    {
        if (targetCanvas == null)
            return null;

        Transform[] children = targetCanvas.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child == null || child.name != name)
                continue;

            return child as RectTransform;
        }

        return null;
    }

    private void UpdateDockedPanelPosition()
    {
        if (isExpanded || !dockBelowTopLeftHUD || panelRoot == null || dockReferenceRect == null || canvasRect == null)
            return;

        dockReferenceRect.GetWorldCorners(tempDockCorners);
        Vector3 dockBottomLeftWorld = tempDockCorners[0];
        Vector2 dockBottomLeftScreen = RectTransformUtility.WorldToScreenPoint(targetCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : targetCanvas.worldCamera, dockBottomLeftWorld);

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, dockBottomLeftScreen, targetCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : targetCanvas.worldCamera, out Vector2 dockBottomLeftLocal))
            return;

        Vector2 topLeftLocal = new Vector2(canvasRect.rect.xMin, canvasRect.rect.yMax);
        float anchoredX = minimapMargin.x + dockOffset.x;
        float anchoredY = (dockBottomLeftLocal.y - topLeftLocal.y) + dockOffset.y;
        panelRoot.anchoredPosition = new Vector2(anchoredX, anchoredY);
    }

    private void HandleExpandToggleInput()
    {
        if (!allowExpandToggle || panelRoot == null || Keyboard.current == null)
            return;

        if (!Keyboard.current[expandToggleKey].wasPressedThisFrame)
            return;

        SetExpanded(!isExpanded);
    }

    private void SetExpanded(bool expanded)
    {
        if (panelRoot == null)
            return;

        isExpanded = expanded;
        if (isExpanded)
            ApplyExpandedLayout();
        else
            ApplyCollapsedLayout();
    }

    private void ApplyExpandedLayout()
    {
        panelRoot.anchorMin = new Vector2(0.5f, 0.5f);
        panelRoot.anchorMax = new Vector2(0.5f, 0.5f);
        panelRoot.pivot = new Vector2(0.5f, 0.5f);
        panelRoot.anchoredPosition = Vector2.zero;
        panelRoot.sizeDelta = GetExpandedPanelSize();

        if (expandedBringToFront)
            panelRoot.transform.SetAsLastSibling();

        UpdateZoomControlVisibility();
    }

    private void ApplyCollapsedLayout()
    {
        panelRoot.anchorMin = new Vector2(0f, 1f);
        panelRoot.anchorMax = new Vector2(0f, 1f);
        panelRoot.pivot = new Vector2(0f, 1f);
        panelRoot.sizeDelta = minimapSize;
        panelRoot.anchoredPosition = new Vector2(minimapMargin.x, -minimapMargin.y);

        if (alwaysRenderBehindHUD)
            panelRoot.transform.SetAsFirstSibling();

        UpdateZoomControlVisibility();
    }

    private Vector2 GetExpandedPanelSize()
    {
        float width = Screen.width;
        float height = Screen.height;
        if (canvasRect != null)
        {
            width = Mathf.Max(1f, canvasRect.rect.width);
            height = Mathf.Max(1f, canvasRect.rect.height);
        }

        float baseSize = Mathf.Min(width, height) * Mathf.Clamp(expandedSizeScreenPercent, 0.35f, 0.95f);
        float aspect = Mathf.Abs(minimapSize.y) > 0.001f ? Mathf.Max(0.01f, minimapSize.x / minimapSize.y) : 1f;

        float panelWidth;
        float panelHeight;
        if (aspect >= 1f)
        {
            panelWidth = baseSize;
            panelHeight = baseSize / aspect;
        }
        else
        {
            panelHeight = baseSize;
            panelWidth = baseSize * aspect;
        }

        return new Vector2(panelWidth, panelHeight);
    }

    private void UpdateCameraFollow()
    {
        Vector3 targetPosition = playerTarget.position + Vector3.up * minimapHeight;
        minimapCamera.transform.position = Vector3.Lerp(
            minimapCamera.transform.position,
            targetPosition,
            minimapFollowLerp * Time.deltaTime);

        float yaw = rotateWithPlayer ? playerTarget.eulerAngles.y : 0f;
        minimapCamera.transform.rotation = Quaternion.Euler(90f, yaw, 0f);

        ApplyVerticalSliceCulling();

        if (playerMarker != null)
        {
            float zRotation = rotateWithPlayer ? 0f : -playerTarget.eulerAngles.y;
            playerMarker.rectTransform.localEulerAngles = new Vector3(0f, 0f, zRotation);
        }
    }

    private void ApplyVerticalSliceCulling()
    {
        if (minimapCamera == null || playerTarget == null)
            return;

        if (!clipAbovePlayerHeight)
        {
            minimapCamera.nearClipPlane = 0.1f;
            minimapCamera.farClipPlane = Mathf.Max(100f, minimapHeight + extraVisibleDepthBelowPlayer);
            return;
        }

        float safeVisibleHeight = Mathf.Max(0f, maxVisibleHeightAbovePlayer);
        float near = Mathf.Max(0.05f, minimapHeight - safeVisibleHeight);
        float far = Mathf.Max(near + 1f, minimapHeight + Mathf.Max(5f, extraVisibleDepthBelowPlayer));

        minimapCamera.nearClipPlane = near;
        minimapCamera.farClipPlane = far;
    }

    private void UpdatePickableIndicator()
    {
        if (pickableMarker == null)
            return;

        if (TryGetNearestNearbyPickable(out Vector3 pickableWorldPosition))
        {
            pickableMarker.enabled = true;
            PositionMarkerOnMinimap(pickableMarker.rectTransform, pickableWorldPosition);
        }
        else
        {
            pickableMarker.enabled = false;
        }

        if (oxygenMarker == null)
            return;

        if (TryGetNearestNearbyOxygen(out Vector3 oxygenWorldPosition))
        {
            oxygenMarker.enabled = true;
            PositionMarkerOnMinimap(oxygenMarker.rectTransform, oxygenWorldPosition);
        }
        else
        {
            oxygenMarker.enabled = false;
        }
    }

    private bool TryGetNearestNearbyPickable(out Vector3 nearestWorldPosition)
    {
        nearestWorldPosition = Vector3.zero;
        float bestDistanceSqr = float.MaxValue;
        bool foundAny = false;

        int hitCount = Physics.OverlapSphereNonAlloc(
            playerTarget.position,
            nearbyPickableRadius,
            nearbyHits,
            pickableMask,
            QueryTriggerInteraction.Collide);

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = nearbyHits[i];
            if (hit == null)
                continue;

            PickableItem pickable = hit.GetComponentInParent<PickableItem>();
            if (pickable == null || !pickable.IsPickable || !pickable.gameObject.activeInHierarchy)
                continue;

            Vector3 candidatePosition = pickable.transform.position;
            float sqrDistance = (candidatePosition - playerTarget.position).sqrMagnitude;
            if (sqrDistance >= bestDistanceSqr)
                continue;

            bestDistanceSqr = sqrDistance;
            nearestWorldPosition = candidatePosition;
            foundAny = true;
        }

        return foundAny;
    }

    private bool TryGetNearestNearbyOxygen(out Vector3 nearestWorldPosition)
    {
        nearestWorldPosition = Vector3.zero;
        float bestDistanceSqr = float.MaxValue;
        bool foundAny = false;

        int hitCount = Physics.OverlapSphereNonAlloc(
            playerTarget.position,
            nearbyOxygenRadius,
            nearbyHits,
            oxygenMask,
            QueryTriggerInteraction.Collide);

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = nearbyHits[i];
            if (hit == null)
                continue;

            OxygenTank tank = hit.GetComponentInParent<OxygenTank>();
            if (tank == null || !tank.gameObject.activeInHierarchy)
                continue;

            Vector3 candidatePosition = tank.transform.position;
            float sqrDistance = (candidatePosition - playerTarget.position).sqrMagnitude;
            if (sqrDistance >= bestDistanceSqr)
                continue;

            bestDistanceSqr = sqrDistance;
            nearestWorldPosition = candidatePosition;
            foundAny = true;
        }

        return foundAny;
    }

    private void PositionMarkerOnMinimap(RectTransform marker, Vector3 worldPosition)
    {
        if (minimapImage == null || marker == null)
            return;

        RectTransform mapRect = minimapImage.rectTransform;
        Vector3 worldDelta = worldPosition - playerTarget.position;

        float yaw = rotateWithPlayer ? playerTarget.eulerAngles.y : 0f;
        Vector3 alignedDelta = Quaternion.Euler(0f, -yaw, 0f) * worldDelta;

        float halfWorldSize = Mathf.Max(0.01f, orthographicSize);
        float normalizedX = Mathf.Clamp(alignedDelta.x / halfWorldSize, -1f, 1f);
        float normalizedY = Mathf.Clamp(alignedDelta.z / halfWorldSize, -1f, 1f);

        float halfWidth = mapRect.rect.width * 0.5f;
        float halfHeight = mapRect.rect.height * 0.5f;
        float padding = 12f;

        float clampedX = Mathf.Clamp(normalizedX * halfWidth, -halfWidth + padding, halfWidth - padding);
        float clampedY = Mathf.Clamp(normalizedY * halfHeight, -halfHeight + padding, halfHeight - padding);

        marker.anchoredPosition = new Vector2(clampedX, clampedY);
    }

    private void SetupMinimapHiddenLayer()
    {
        if (string.IsNullOrWhiteSpace(minimapHiddenLayerName))
            return;

        minimapHiddenLayer = LayerMask.NameToLayer(minimapHiddenLayerName);
        if (minimapHiddenLayer < 0)
        {
            Debug.LogWarning($"[MinimapUIController] Layer '{minimapHiddenLayerName}' was not found. Create it in Tags & Layers to hide roots from minimap.");
        }
    }

    private void AutoFindDefaultHideRoots()
    {
        HashSet<Transform> detected = new HashSet<Transform>();

        if (hideFromMinimapRoots != null)
        {
            for (int i = 0; i < hideFromMinimapRoots.Length; i++)
            {
                if (hideFromMinimapRoots[i] != null)
                    detected.Add(hideFromMinimapRoots[i]);
            }
        }

        Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform t = allTransforms[i];
            if (t == null)
                continue;

            string objectName = t.name;
            if (objectName == "FloorAsRoof" || objectName == "Objects")
            {
                detected.Add(t);
                continue;
            }

            if (!NameMatchesAutoHideKeywords(objectName))
                continue;

            detected.Add(t);
        }

        if (detected.Count > 0)
        {
            hideFromMinimapRoots = new Transform[detected.Count];
            detected.CopyTo(hideFromMinimapRoots);
        }
    }

    private bool NameMatchesAutoHideKeywords(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName) || autoHideNameKeywords == null || autoHideNameKeywords.Length == 0)
            return false;

        for (int i = 0; i < autoHideNameKeywords.Length; i++)
        {
            string keyword = autoHideNameKeywords[i];
            if (string.IsNullOrWhiteSpace(keyword))
                continue;

            if (objectName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return false;
    }


    private void ApplyHiddenLayerToConfiguredRoots()
    {
        if (minimapHiddenLayer < 0 || hideFromMinimapRoots == null)
            return;

        for (int i = 0; i < hideFromMinimapRoots.Length; i++)
        {
            Transform root = hideFromMinimapRoots[i];
            if (root == null)
                continue;

            SetLayerRecursively(root, minimapHiddenLayer);
        }
    }

    private void SetLayerRecursively(Transform root, int layer)
    {
        if (root == null)
            return;

        if (!originalLayers.ContainsKey(root))
            originalLayers[root] = root.gameObject.layer;
        root.gameObject.layer = layer;

        for (int i = 0; i < root.childCount; i++)
            SetLayerRecursively(root.GetChild(i), layer);
    }

    private void RestoreOriginalLayers()
    {
        foreach (KeyValuePair<Transform, int> pair in originalLayers)
        {
            if (pair.Key != null)
                pair.Key.gameObject.layer = pair.Value;
        }

        originalLayers.Clear();
    }

    private void CreateZoomControls(RectTransform parent)
    {
        GameObject sliderRoot = new GameObject("MinimapZoomControls", typeof(RectTransform), typeof(Image));
        sliderRoot.transform.SetParent(parent, false);

        RectTransform sliderRootRect = sliderRoot.GetComponent<RectTransform>();
        sliderRootRect.anchorMin = new Vector2(0f, 0f);
        sliderRootRect.anchorMax = new Vector2(1f, 0f);
        sliderRootRect.pivot = new Vector2(0.5f, 0f);
        sliderRootRect.anchoredPosition = new Vector2(0f, 8f);
        sliderRootRect.sizeDelta = new Vector2(-24f, 52f);

        Image rootImage = sliderRoot.GetComponent<Image>();
        rootImage.color = new Color(0f, 0f, 0f, 0.55f);

        GameObject labelObject = new GameObject("ZoomLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(sliderRootRect, false);
        zoomLabel = labelObject.GetComponent<TextMeshProUGUI>();
        zoomLabel.text = "MAP SCALE";
        zoomLabel.fontSize = 14f;
        zoomLabel.alignment = TextAlignmentOptions.Left;
        zoomLabel.characterSpacing = 8f;
        zoomLabel.color = new Color(0.84f, 0.88f, 0.84f, 0.9f);
        RectTransform labelRect = zoomLabel.rectTransform;
        labelRect.anchorMin = new Vector2(0f, 0.5f);
        labelRect.anchorMax = new Vector2(0f, 0.5f);
        labelRect.pivot = new Vector2(0f, 0.5f);
        labelRect.anchoredPosition = new Vector2(12f, 0f);
        labelRect.sizeDelta = new Vector2(120f, 28f);

        GameObject sliderObject = new GameObject("ZoomSlider", typeof(RectTransform), typeof(Slider));
        sliderObject.transform.SetParent(sliderRootRect, false);
        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0f, 0.5f);
        sliderRect.anchorMax = new Vector2(1f, 0.5f);
        sliderRect.pivot = new Vector2(0.5f, 0.5f);
        sliderRect.offsetMin = new Vector2(138f, -10f);
        sliderRect.offsetMax = new Vector2(-14f, 10f);

        zoomSlider = sliderObject.GetComponent<Slider>();
        zoomSlider.direction = Slider.Direction.LeftToRight;
        zoomSlider.minValue = minZoomSize;
        zoomSlider.maxValue = maxZoomSize;
        zoomSlider.wholeNumbers = false;
        zoomSlider.onValueChanged.AddListener(OnZoomSliderChanged);

        GameObject backgroundObject = new GameObject("Background", typeof(RectTransform), typeof(Image));
        backgroundObject.transform.SetParent(sliderRect, false);
        RectTransform backgroundRect = backgroundObject.GetComponent<RectTransform>();
        backgroundRect.anchorMin = new Vector2(0f, 0f);
        backgroundRect.anchorMax = new Vector2(1f, 1f);
        backgroundRect.offsetMin = Vector2.zero;
        backgroundRect.offsetMax = Vector2.zero;
        Image backgroundImage = backgroundObject.GetComponent<Image>();
        backgroundImage.color = new Color(0.15f, 0.18f, 0.18f, 0.95f);

        GameObject fillAreaObject = new GameObject("Fill Area", typeof(RectTransform));
        fillAreaObject.transform.SetParent(sliderRect, false);
        RectTransform fillAreaRect = fillAreaObject.GetComponent<RectTransform>();
        fillAreaRect.anchorMin = new Vector2(0f, 0f);
        fillAreaRect.anchorMax = new Vector2(1f, 1f);
        fillAreaRect.offsetMin = new Vector2(8f, 4f);
        fillAreaRect.offsetMax = new Vector2(-8f, -4f);

        GameObject fillObject = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillObject.transform.SetParent(fillAreaRect, false);
        RectTransform fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.anchorMin = new Vector2(0f, 0f);
        fillRect.anchorMax = new Vector2(1f, 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        Image fillImage = fillObject.GetComponent<Image>();
        fillImage.color = new Color(0.58f, 0.78f, 0.66f, 0.95f);

        GameObject handleAreaObject = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleAreaObject.transform.SetParent(sliderRect, false);
        RectTransform handleAreaRect = handleAreaObject.GetComponent<RectTransform>();
        handleAreaRect.anchorMin = new Vector2(0f, 0f);
        handleAreaRect.anchorMax = new Vector2(1f, 1f);
        handleAreaRect.offsetMin = new Vector2(8f, 0f);
        handleAreaRect.offsetMax = new Vector2(-8f, 0f);

        GameObject handleObject = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handleObject.transform.SetParent(handleAreaRect, false);
        RectTransform handleRect = handleObject.GetComponent<RectTransform>();
        handleRect.sizeDelta = new Vector2(14f, 28f);
        Image handleImage = handleObject.GetComponent<Image>();
        handleImage.color = new Color(0.92f, 0.9f, 0.84f, 1f);

        zoomSlider.targetGraphic = handleImage;
        zoomSlider.fillRect = fillRect;
        zoomSlider.handleRect = handleRect;

        UpdateZoomControlVisibility();
    }

    private void UpdateZoomControls()
    {
        if (zoomSlider == null || minimapCamera == null)
            return;

        bool allowScrollZoom = isExpanded || IsMouseOverPanel();
        if (allowScrollZoom && Mouse.current != null)
        {
            float scroll = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
                ApplyZoomValue(orthographicSize - Mathf.Sign(scroll) * mouseWheelZoomStep, syncSlider: true);
        }

        UpdateZoomControlVisibility();
    }

    private void OnZoomSliderChanged(float value)
    {
        ApplyZoomValue(value, syncSlider: false);
    }

    private void ApplyZoomValue(float value, bool syncSlider)
    {
        orthographicSize = Mathf.Clamp(value, Mathf.Min(minZoomSize, maxZoomSize), Mathf.Max(minZoomSize, maxZoomSize));
        if (minimapCamera != null)
            minimapCamera.orthographicSize = orthographicSize;

        if (syncSlider && zoomSlider != null && !Mathf.Approximately(zoomSlider.value, orthographicSize))
            zoomSlider.SetValueWithoutNotify(orthographicSize);
    }

    private void UpdateZoomControlVisibility()
    {
        if (zoomSlider == null)
            return;

        if (zoomSlider.transform.parent != null)
            zoomSlider.transform.parent.gameObject.SetActive(isExpanded);
    }

    private bool IsMouseOverPanel()
    {
        if (panelRoot == null || Mouse.current == null)
            return false;

        Vector2 pointerPosition = Mouse.current.position.ReadValue();
        Camera eventCamera = targetCanvas != null && targetCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? targetCanvas.worldCamera : null;
        return RectTransformUtility.RectangleContainsScreenPoint(panelRoot, pointerPosition, eventCamera);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (playerTarget == null)
            return;

        Gizmos.color = new Color(1f, 0.9f, 0f, 0.35f);
        Gizmos.DrawSphere(playerTarget.position, nearbyPickableRadius);
    }
#endif
}
