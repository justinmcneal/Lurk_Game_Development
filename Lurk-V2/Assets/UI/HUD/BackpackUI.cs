using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Reads items from BackpackController and displays them as a 3×2 item grid
/// (6 slots) inside the notebook board area of the BackpackPanel.
///
/// Panel chrome (TopBand, Title, NotebookBoard …) lives in the scene and is
/// fully editable there. Only the dynamic slot grid is managed here.
/// </summary>
public class BackpackUI : MonoBehaviour
{
    // ── Scene references ──────────────────────────────────────────────────
    [Header("Scene References")]
    [Tooltip("Auto-found if blank.")]
    [SerializeField] private BackpackController backpackController;

    [Tooltip("The RectTransform that will hold the item grid. Script controls its size.")]
    [SerializeField] private Transform slotContainer;

    [Tooltip("Drag the Title TextMeshPro here to drive its text from this component.")]
    [SerializeField] private TextMeshProUGUI titleText;

    [Tooltip("Drag the SubTitle TextMeshPro here.")]
    [SerializeField] private TextMeshProUGUI subTitleText;

    [Tooltip("GameObject shown when backpack is empty.")]
    [SerializeField] private GameObject emptyLabel;

    [Tooltip("Optional prefab. Leave blank to use the built-in card.")]
    [SerializeField] private GameObject slotPrefab;

    [Tooltip("Optional text shown in the right pocket with grouped item counts.")]
    [SerializeField] private TextMeshProUGUI itemSummaryText;

    [Tooltip("Optional close button. If blank, one is created on the backpack header.")]
    [SerializeField] private Button closeButton;

    [Tooltip("Optional parent used for the grouped item count list. If blank, a summary area is created in the right pocket.")]
    [SerializeField] private RectTransform itemSummaryContainer;

    [Tooltip("Right-pocket summary area anchor min, used when no summary container is assigned.")]
    [SerializeField] private Vector2 itemSummaryAnchorMin = new Vector2(0.76f, 0.16f);

    [Tooltip("Right-pocket summary area anchor max, used when no summary container is assigned.")]
    [SerializeField] private Vector2 itemSummaryAnchorMax = new Vector2(0.985f, 0.79f);

    [Tooltip("Right-pocket summary offsets (left, bottom, right, top).")]
    [SerializeField] private Vector4 itemSummaryOffsets = new Vector4(8f, 8f, -8f, -8f);

    // ── Text content ──────────────────────────────────────────────────────
    [Header("Text Content")]
    [SerializeField] private string backpackTitle    = "FIELD BACKPACK";
    [SerializeField] private string backpackSubTitle = "KIT ORGANIZER";
    [SerializeField] [TextArea]
    private string emptyMessage = "Backpack is empty.\n<size=12><color=#555>Pick up items to fill your kit.</color></size>";

    // ── Grid layout ───────────────────────────────────────────────────────
    [Header("Grid Layout")]
    [Tooltip("Width and Height of each item card. Reduce to fit more items in view.")]
    [SerializeField] private Vector2 cellSize    = new Vector2(118f, 100f);
    [Tooltip("Gap between cards.")]
    [SerializeField] private Vector2 cellSpacing = new Vector2(8f, 8f);
    [Tooltip("Number of columns. 3 cols × 2 rows = 6 items.")]
    [SerializeField] private int columns = 3;

    // ── Grid position inside the BackpackPanel ────────────────────────────
    [Header("Grid Position (relative to BackpackPanel)")]
    [Tooltip("When enabled, the script applies the SlotContainer RectTransform values below. Disable to position SlotContainer entirely by hand in the prefab/scene.")]
    [SerializeField] private bool controlSlotContainerRect = true;
    [Tooltip("Grid area anchor (normalised). Default places it inside the notebook board.")]
    [SerializeField] private Vector2 gridAnchorMin = new Vector2(0f,    0f);
    [SerializeField] private Vector2 gridAnchorMax = new Vector2(0.72f, 1f);
    [Tooltip("Pixel offsets from the anchor edges: (left, bottom, right, top).")]
    [SerializeField] private Vector4 gridOffsets   = new Vector4(56f, 80f, -8f, -130f);
    //                                                              left  bot  right  top

    // ── Card colors & typography ───────────────────────────────────────────
    [Header("Card Colors & Text")]
    [SerializeField] private Color cardColor       = new Color(0.93f, 0.90f, 0.85f, 1.00f);
    [SerializeField] private Color cardBorderColor = new Color(0.14f, 0.12f, 0.10f, 0.55f);
    [SerializeField] private Color cardHoverColor  = new Color(0.80f, 0.73f, 0.65f, 1.00f);
    [SerializeField] private Color labelBarColor   = new Color(0.00f, 0.00f, 0.00f, 0.22f);
    [SerializeField] private Color labelTextColor  = new Color(0.12f, 0.10f, 0.08f, 0.95f);
    [Tooltip("Font size of the item name label inside each card.")]
    [SerializeField] private float labelFontSize   = 13f;
    [SerializeField] private float labelBarHeight  = 22f;

    // ── Item catalog ──────────────────────────────────────────────────────
    [Header("Item Catalog")]
    [SerializeField] private ShopItemData[] itemCatalog;
    [Tooltip("Optional registry asset. If assigned, all its items are included in lookup.")]
    [SerializeField] private ShopItemRegistry itemRegistry;

    // ─────────────────────────────────────────────────────────────────────
    private readonly List<GameObject> spawnedSlots = new List<GameObject>();
    private readonly Dictionary<string, ShopItemData> catalogLookup = new Dictionary<string, ShopItemData>();
    // ══════════════════════════════════════════════════════════════════════
    // Unity lifecycle
    // ══════════════════════════════════════════════════════════════════════

    private void Awake()
    {
        if (backpackController == null)
            backpackController = FindFirstObjectByType<BackpackController>();

        RebuildLookup();
    }

    private void OnEnable()
    {
        ApplyText();
        EnsureCloseButton();
        RefreshUI();
    }

    private void Start()
    {
        if (backpackController != null)
        {
            backpackController.OnInventoryChanged += RefreshUI;
            backpackController.OnBackpackToggled  += OnBackpackToggled;
        }

        SetupGrid();
        EnsureCloseButton();
        RefreshUI();
    }

    private void OnDestroy()
    {
        if (backpackController != null)
        {
            backpackController.OnInventoryChanged -= RefreshUI;
            backpackController.OnBackpackToggled  -= OnBackpackToggled;
        }

        if (closeButton != null)
            closeButton.onClick.RemoveListener(CloseBackpackFromButton);
    }

    private void OnValidate()
    {
        ApplyText();
        RebuildLookup();
    }

    private void OnBackpackToggled(bool open) { if (open) RefreshUI(); }

    // ══════════════════════════════════════════════════════════════════════
    // Public API
    // ══════════════════════════════════════════════════════════════════════

    [ContextMenu("Refresh Inventory")]
    public void RefreshUI()
    {
        if (backpackController == null) return;
        if (slotContainer == null)
        {
            Debug.LogWarning("[BackpackUI] slotContainer not assigned!");
            return;
        }

        foreach (GameObject s in spawnedSlots)
            if (s != null) Destroy(s);
        spawnedSlots.Clear();

        var items = backpackController.Items;
        LogVerbose($"[BackpackUI] Displaying {items.Count} item(s).");

        if (emptyLabel != null) emptyLabel.SetActive(items.Count == 0);
        UpdateItemSummary(items);

        for (int i = 0; i < items.Count; i++)
        {
            int idx  = i;
            var pickable = items[i].GetComponent<PickableItem>();
            string cleanName = GetDisplayName(items[i], pickable);

            GameObject card = slotPrefab != null
                ? Instantiate(slotPrefab, slotContainer)
                : BuildCard(slotContainer);

            // Label
            TextMeshProUGUI lbl = card.transform.Find("Label")?.GetComponent<TextMeshProUGUI>()
                               ?? card.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl != null) lbl.text = cleanName.ToUpperInvariant();

            // Icon
            Image icon = card.transform.Find("Icon")?.GetComponent<Image>();
            if (icon != null)
            {
                ShopItemData data = ResolveItemForBackpackEntry(items[i], cleanName);

                // Priority: ShopItemData icon -> PickableItem override -> Backpack default
                icon.sprite = data?.icon ?? pickable?.IconOverride ?? backpackController.DefaultIcon;
                icon.color  = Color.white;
                icon.preserveAspect = true;
                icon.enabled = icon.sprite != null;
            }

            // Index tag
            TextMeshProUGUI ct = card.transform.Find("CountTag")?.GetComponent<TextMeshProUGUI>();
            if (ct != null) ct.text = $"{idx + 1}";

            // Click → equip
            Button btn = card.GetComponent<Button>() ?? card.GetComponentInChildren<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => backpackController.EquipFromBackpack(idx));
            }

            spawnedSlots.Add(card);
        }
    }

    // ══════════════════════════════════════════════════════════════════════
    // Grid setup  — runs every OnValidate + Start
    // ══════════════════════════════════════════════════════════════════════

    private void SetupGrid()
    {
        if (slotContainer == null) return;

        // ── Position the grid container inside the notebook board ──────────
        RectTransform rt = slotContainer as RectTransform;
        if (rt != null && controlSlotContainerRect)
        {
            rt.anchorMin = gridAnchorMin;
            rt.anchorMax = gridAnchorMax;
            rt.pivot     = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.offsetMin = new Vector2(gridOffsets.x, gridOffsets.y);
            rt.offsetMax = new Vector2(gridOffsets.z, gridOffsets.w);
        }

        // ── Ensure a GridLayoutGroup exists ───────────────────────────────
        // IMPORTANT: Reuse an existing GLG — never call Destroy() (async) then
        // AddComponent on the same frame, because the destroyed component is
        // still alive until end-of-frame and Unity rejects the duplicate add,
        // leaving items with no layout group (they all stack at 0,0).
        GameObject go = slotContainer.gameObject;

        GridLayoutGroup grid = go.GetComponent<GridLayoutGroup>();
        if (grid == null)
        {
            // Remove any *other* kind of LayoutGroup using DestroyImmediate
            // so the slot is free before we add the GLG on the same frame.
            LayoutGroup other = go.GetComponent<LayoutGroup>();
            if (other != null) DestroyImmediate(other, true);

            grid = go.AddComponent<GridLayoutGroup>();
        }

        // Configure / update the GLG (works whether we just added it or reused it)
        grid.cellSize        = cellSize;
        grid.spacing         = cellSpacing;
        grid.constraint      = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Mathf.Max(1, columns);
        grid.startCorner     = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis       = GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment  = TextAnchor.MiddleCenter;
        grid.padding         = new RectOffset(8, 8, 8, 8);
    }

    // ══════════════════════════════════════════════════════════════════════
    // Card builder  — creates one item card from scratch
    // ══════════════════════════════════════════════════════════════════════

    private GameObject BuildCard(Transform parent)
    {
        // ── Root ──────────────────────────────────────────────────────────
        // Size will be forced to cellSize by the GridLayoutGroup
        var card = new GameObject("Card", typeof(RectTransform));
        card.transform.SetParent(parent, false);

        Image bg = card.AddComponent<Image>();
        bg.color = cardColor;

        Button btn = card.AddComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor      = Color.white;
        cb.highlightedColor = cardHoverColor;
        cb.pressedColor     = new Color(0.68f, 0.60f, 0.52f, 1f);
        cb.fadeDuration     = 0.08f;
        btn.colors          = cb;

        // ── Border (inset 2 px) ────────────────────────────────────────────
        Stretch("Border", card.transform, cardBorderColor, 2f, 2f, -2f, -2f);

        // ── Icon — centred, fills upper 65% of the card ────────────────────
        // Using ABSOLUTE pixel sizes keeps the icon visible regardless of card scale.
        Child<Image>(card.transform, "Icon", c =>
        {
            c.preserveAspect = true;
            c.raycastTarget  = false;
            var r = c.GetComponent<RectTransform>();
            // Anchor to center of the upper portion
            r.anchorMin        = new Vector2(0.5f, 1f);
            r.anchorMax        = new Vector2(0.5f, 1f);
            r.pivot            = new Vector2(0.5f, 1f);
            // Position: 6px from top, centred
            r.anchoredPosition = new Vector2(0f, -8f);
            // Fixed size: square icon that fills most of the card width
            float iconW = cellSize.x * 0.72f;
            float iconH = cellSize.y * 0.55f;
            r.sizeDelta        = new Vector2(iconW, iconH);
        });

        // ── Label bar — fixed pixel strip pinned to bottom ────────────────
        var labelBar = new GameObject("LabelBar", typeof(RectTransform));
        labelBar.transform.SetParent(card.transform, false);

        Image labelBarImage = labelBar.AddComponent<Image>();
        labelBarImage.color = labelBarColor;
        labelBarImage.raycastTarget = false;

        RectTransform labelBarRect = labelBar.GetComponent<RectTransform>();
        labelBarRect.anchorMin = new Vector2(0f, 0f);
        labelBarRect.anchorMax = new Vector2(1f, 0f);
        labelBarRect.pivot = new Vector2(0.5f, 0f);
        labelBarRect.anchoredPosition = Vector2.zero;
        labelBarRect.sizeDelta = new Vector2(0f, labelBarHeight);

        // ── Label text — sits inside the 32-px bar ────────────────────────
        var labelObject = new GameObject("Label", typeof(RectTransform));
        labelObject.transform.SetParent(labelBar.transform, false);

        TextMeshProUGUI label = labelObject.AddComponent<TextMeshProUGUI>();
        label.text = "ITEM";
        label.fontSize = labelFontSize;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = labelTextColor;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.enableWordWrapping = false;
        label.raycastTarget = false;
        label.margin = new Vector4(4f, 1f, 4f, 2f);

        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        // ── Count tag — small number top-right corner ─────────────────────
        Child<TextMeshProUGUI>(card.transform, "CountTag", c =>
        {
            c.text          = "1";
            c.fontSize      = 9f;
            c.fontStyle     = FontStyles.Bold;
            c.alignment     = TextAlignmentOptions.Right | TextAlignmentOptions.Top;
            c.color         = new Color(labelTextColor.r, labelTextColor.g, labelTextColor.b, 0.40f);
            c.raycastTarget = false;
            var r = c.GetComponent<RectTransform>();
            r.anchorMin        = new Vector2(1f, 1f);
            r.anchorMax        = new Vector2(1f, 1f);
            r.pivot            = new Vector2(1f, 1f);
            r.anchoredPosition = new Vector2(-6f, -4f);
            r.sizeDelta        = new Vector2(18f, 14f);
        });

        return card;
    }

    // ══════════════════════════════════════════════════════════════════════
    // Helpers
    // ══════════════════════════════════════════════════════════════════════

    private void ApplyText()
    {
        if (titleText    != null) titleText.text    = backpackTitle;
        if (subTitleText != null) subTitleText.text = backpackSubTitle;

        if (emptyLabel != null)
        {
            var et = emptyLabel.GetComponent<TextMeshProUGUI>();
            if (et != null) et.text = emptyMessage;

            // Center the "no items" label inside the backpack area.
            var rt = emptyLabel.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot     = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
            }
        }
    }

    private void EnsureCloseButton()
    {
        if (closeButton == null)
        {
            Transform existing = transform.Find("CloseButton");
            if (existing != null)
                closeButton = existing.GetComponent<Button>();
        }

        if (closeButton == null)
        {
            RectTransform root = transform as RectTransform;
            if (root == null)
                return;

            GameObject go = new GameObject("CloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(root, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-12f, -10f);
            rt.sizeDelta = new Vector2(30f, 30f);

            Image bg = go.GetComponent<Image>();
            bg.color = new Color(1f, 1f, 1f, 0.08f);

            closeButton = go.GetComponent<Button>();
            ColorBlock colors = closeButton.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            closeButton.colors = colors;

            GameObject labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            RectTransform labelRect = labelGo.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            TextMeshProUGUI label = labelGo.AddComponent<TextMeshProUGUI>();
            label.text = "X";
            label.fontSize = 22f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0.95f, 0.95f, 0.95f, 0.95f);
            label.raycastTarget = false;
        }

        closeButton.onClick.RemoveListener(CloseBackpackFromButton);
        closeButton.onClick.AddListener(CloseBackpackFromButton);
    }

    private void CloseBackpackFromButton()
    {
        if (backpackController != null)
            backpackController.SetBackpackOpen(false);
    }

    private void UpdateItemSummary(IReadOnlyList<GameObject> items)
    {
        TextMeshProUGUI summary = EnsureItemSummaryText();
        if (summary == null)
            return;

        if (items == null || items.Count == 0)
        {
            summary.text = "No stored items";
            return;
        }

        Dictionary<string, int> counts = new Dictionary<string, int>();
        List<string> orderedNames = new List<string>();

        for (int i = 0; i < items.Count; i++)
        {
            GameObject item = items[i];
            if (item == null)
                continue;

            PickableItem pickable = item.GetComponent<PickableItem>();
            string displayName = GetDisplayName(item, pickable);
            if (string.IsNullOrWhiteSpace(displayName))
                displayName = "Item";

            if (!counts.ContainsKey(displayName))
            {
                counts[displayName] = 0;
                orderedNames.Add(displayName);
            }

            counts[displayName]++;
        }

        if (orderedNames.Count == 0)
        {
            summary.text = "No stored items";
            return;
        }

        System.Text.StringBuilder builder = new System.Text.StringBuilder();
        for (int i = 0; i < orderedNames.Count; i++)
        {
            if (i > 0)
                builder.Append('\n');

            string name = orderedNames[i];
            builder.Append(name);
            builder.Append(" x");
            builder.Append(counts[name]);
        }

        summary.text = builder.ToString();
    }

    private TextMeshProUGUI EnsureItemSummaryText()
    {
        if (itemSummaryText != null)
            return itemSummaryText;

        RectTransform container = EnsureItemSummaryContainer();
        if (container == null)
            return null;

        Transform existing = container.Find("ItemSummaryText");
        if (existing != null)
        {
            itemSummaryText = existing.GetComponent<TextMeshProUGUI>();
            if (itemSummaryText != null)
                return itemSummaryText;
        }

        GameObject go = new GameObject("ItemSummaryText", typeof(RectTransform));
        go.transform.SetParent(container, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.offsetMin = new Vector2(16f, 16f);
        rt.offsetMax = new Vector2(-16f, -16f);

        itemSummaryText = go.AddComponent<TextMeshProUGUI>();
        itemSummaryText.fontSize = 22f;
        itemSummaryText.alignment = TextAlignmentOptions.TopLeft;
        itemSummaryText.color = new Color(0.9f, 0.9f, 0.9f, 0.95f);
        itemSummaryText.enableWordWrapping = true;
        itemSummaryText.overflowMode = TextOverflowModes.Overflow;
        itemSummaryText.raycastTarget = false;

        return itemSummaryText;
    }

    private RectTransform EnsureItemSummaryContainer()
    {
        if (itemSummaryContainer != null)
            return itemSummaryContainer;

        RectTransform root = transform as RectTransform;
        if (root == null)
            return null;

        Transform existing = transform.Find("ItemSummaryArea");
        if (existing != null)
        {
            itemSummaryContainer = existing as RectTransform;
            if (itemSummaryContainer != null)
                return itemSummaryContainer;
        }

        GameObject go = new GameObject("ItemSummaryArea", typeof(RectTransform));
        go.transform.SetParent(root, false);
        itemSummaryContainer = go.GetComponent<RectTransform>();
        itemSummaryContainer.anchorMin = itemSummaryAnchorMin;
        itemSummaryContainer.anchorMax = itemSummaryAnchorMax;
        itemSummaryContainer.offsetMin = new Vector2(itemSummaryOffsets.x, itemSummaryOffsets.y);
        itemSummaryContainer.offsetMax = new Vector2(itemSummaryOffsets.z, itemSummaryOffsets.w);
        itemSummaryContainer.pivot = new Vector2(0.5f, 0.5f);

        return itemSummaryContainer;
    }

    private void RebuildLookup()
    {
        catalogLookup.Clear();

        void AddAlias(string key, ShopItemData data)
        {
            string normalized = NormalizeLookupKey(key);
            if (string.IsNullOrWhiteSpace(normalized) || catalogLookup.ContainsKey(normalized))
                return;

            catalogLookup[normalized] = data;
        }

        void Add(ShopItemData data)
        {
            if (data == null || string.IsNullOrWhiteSpace(data.itemId))
                return;

            AddAlias(data.itemId, data);
            AddAlias(data.name, data);

            if (data.itemPrefab != null)
            {
                AddAlias(data.itemPrefab.name, data);

                PickableItem pickable = data.itemPrefab.GetComponent<PickableItem>();
                if (pickable != null)
                    AddAlias(pickable.DisplayName, data);
            }
        }

        if (itemCatalog != null)
            foreach (var d in itemCatalog) Add(d);

        if (itemRegistry != null && itemRegistry.items != null)
            foreach (var d in itemRegistry.items) Add(d);
    }

    private ShopItemData ResolveItem(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return null;

        string key = NormalizeLookupKey(rawName.Replace("(Clone)", ""));

        if (catalogLookup.TryGetValue(key, out var data))
            return data;

        // Secondary pass: partial contains
        foreach (var kvp in catalogLookup)
        {
            if (key.Contains(kvp.Key) || kvp.Key.Contains(key))
                return kvp.Value;
        }

        return null;
    }

    private ShopItemData ResolveItemForBackpackEntry(GameObject item, string fallbackName)
    {
        if (item != null)
        {
            ShopOwnedItemTag tag = item.GetComponent<ShopOwnedItemTag>();
            if (tag != null && !string.IsNullOrWhiteSpace(tag.ItemId))
            {
                ShopItemData taggedItem = ResolveItem(tag.ItemId);
                if (taggedItem != null)
                    return taggedItem;
            }
        }

        return ResolveItem(fallbackName);
    }

    private static string NormalizeLookupKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var chars = new List<char>(value.Length);
        foreach (char c in value)
        {
            if (char.IsLetterOrDigit(c))
                chars.Add(char.ToLowerInvariant(c));
        }

        return new string(chars.ToArray());
    }

    private static string GetDisplayName(GameObject item, PickableItem pickable)
    {
        if (pickable != null && !string.IsNullOrWhiteSpace(pickable.DisplayName))
            return CleanDisplayName(pickable.DisplayName);

        if (item == null)
            return "Item";

        return CleanDisplayName(item.name.Replace("(Clone)", "").Trim());
    }

    private static string CleanDisplayName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "Item";

        string trimmed = value.Trim();
        if (trimmed.EndsWith("?"))
            trimmed = trimmed[..^1];

        trimmed = trimmed.Replace('_', ' ');

        if (string.Equals(trimmed, "scrap metal", System.StringComparison.OrdinalIgnoreCase))
            return "Metal Scrap";

        if (string.Equals(trimmed, "metalscrapball", System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "metal scrap ball", System.StringComparison.OrdinalIgnoreCase))
            return "Metal Scrap";

        if (string.Equals(trimmed, "remote", System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "remote control", System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "remotecontroldevice", System.StringComparison.OrdinalIgnoreCase))
            return "Remote";

        return trimmed;
    }

    /// <summary>Adds a full-stretch Image child (e.g. border or background).</summary>
    private static void Stretch(string name, Transform parent, Color color,
        float l, float b, float r, float t)
    {
        var go  = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color         = color;
        img.raycastTarget = false;
        var rt  = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(r, t);
    }

    /// <summary>Creates a child with component T and configures it via an action.</summary>
    private static void Child<T>(Transform parent, string name, System.Action<T> setup)
        where T : Component
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        setup(go.AddComponent<T>());
    }
    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    private static void LogVerbose(string message)
    {
        Debug.Log(message);
    }
}
