using UnityEngine;

[DisallowMultipleComponent]
public class SettingsPanelLayoutFixer : MonoBehaviour
{
    [SerializeField] private Vector2 panelSize = new Vector2(1107f, 818f);
    [SerializeField] private Vector2 contentPadding = new Vector2(32f, 32f);
    [SerializeField] private float headerHeight = 72f;
    [SerializeField] private float headerTopInset = 96f;
    [SerializeField] private float contentTopInset = 176f;

    private void Awake()
    {
        ApplyLayout();
    }

    private void OnEnable()
    {
        ApplyLayout();
    }

    private void ApplyLayout()
    {
        RectTransform root = transform as RectTransform;
        if (root == null)
            return;

        root.anchorMin = new Vector2(0.5f, 0.5f);
        root.anchorMax = new Vector2(0.5f, 0.5f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = Vector2.zero;
        root.sizeDelta = panelSize;

        ApplyTitle(root);
        ApplyTabBar(root);
        ApplyBackButton(root);
        ApplyContentPanel(root, "DisplayPanel");
        ApplyContentPanel(root, "AudioPanel");
        ApplyContentPanel(root, "ControlsPanel");
    }

    private void ApplyTitle(RectTransform root)
    {
        RectTransform title = FindRect(root, "SettingsTitle");
        if (title == null)
            return;

        title.anchorMin = new Vector2(0.5f, 1f);
        title.anchorMax = new Vector2(0.5f, 1f);
        title.pivot = new Vector2(0.5f, 1f);
        title.anchoredPosition = new Vector2(0f, -24f);
        title.sizeDelta = new Vector2(846f, 120f);
    }

    private void ApplyTabBar(RectTransform root)
    {
        RectTransform tabBar = FindRect(root, "TabBarPanel");
        if (tabBar == null)
            return;

        tabBar.anchorMin = new Vector2(0f, 1f);
        tabBar.anchorMax = new Vector2(1f, 1f);
        tabBar.pivot = new Vector2(0.5f, 1f);
        tabBar.anchoredPosition = new Vector2(0f, -headerTopInset);
        tabBar.sizeDelta = new Vector2(-64f, headerHeight);
    }

    private void ApplyBackButton(RectTransform root)
    {
        RectTransform backButton = FindRect(root, "SettingsBackButton");
        if (backButton == null)
            return;

        backButton.anchorMin = new Vector2(1f, 1f);
        backButton.anchorMax = new Vector2(1f, 1f);
        backButton.pivot = new Vector2(1f, 1f);
        backButton.anchoredPosition = new Vector2(-32f, -24f);
    }

    private void ApplyContentPanel(RectTransform root, string panelName)
    {
        RectTransform panel = FindRect(root, panelName);
        if (panel == null)
            return;

        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.offsetMin = contentPadding;
        panel.offsetMax = new Vector2(-contentPadding.x, -contentTopInset);
    }

    private static RectTransform FindRect(Transform parent, string targetName)
    {
        if (parent == null)
            return null;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name == targetName)
                return child as RectTransform;

            RectTransform nested = FindRect(child, targetName);
            if (nested != null)
                return nested;
        }

        return null;
    }
}
