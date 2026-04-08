using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class LoreReaderUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject rootPanel;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI bodyText;
    [SerializeField] private TextMeshProUGUI footerText;
    [SerializeField] private ScrollRect bodyScrollRect;

    [Header("Behavior")]
    [SerializeField] private bool hideOnStart = true;
    [SerializeField] private bool lockCursorWhileOpen = false;
    [SerializeField] private bool showFooter = true;
    [SerializeField] private bool showReadCountInFooter = false;
    [SerializeField] private bool freezeGameplayWhileReading = true;

    [Header("Scrolling")]
    [SerializeField] private bool enableKeyboardAndWheelScroll = true;
    [SerializeField, Range(0.05f, 0.5f)] private float scrollStep = 0.12f;

    public bool IsOpen { get; private set; }
    private bool pausedGameplayForLore;

    private void Start()
    {
        if (bodyScrollRect == null && rootPanel != null)
            bodyScrollRect = rootPanel.GetComponentInChildren<ScrollRect>(true);

        if (bodyScrollRect == null)
            EnsureBodyScrollRect();

        if (hideOnStart)
            Hide();
    }

    private void Update()
    {
        if (!IsOpen || !enableKeyboardAndWheelScroll || bodyScrollRect == null)
            return;

        float delta = 0f;

        if (Mouse.current != null)
            delta += Mouse.current.scroll.ReadValue().y * 0.001f;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.pageUpKey.wasPressedThisFrame || Keyboard.current.upArrowKey.wasPressedThisFrame)
                delta += scrollStep;

            if (Keyboard.current.pageDownKey.wasPressedThisFrame || Keyboard.current.downArrowKey.wasPressedThisFrame)
                delta -= scrollStep;
        }

        if (Mathf.Abs(delta) > 0.0001f)
        {
            bodyScrollRect.verticalNormalizedPosition = Mathf.Clamp01(bodyScrollRect.verticalNormalizedPosition + delta);
        }
    }

    public void ShowPage(LorePageSO page, int readCount)
    {
        if (page == null)
            return;

        if (bodyScrollRect == null)
            EnsureBodyScrollRect();

        if (titleText != null)
        {
            titleText.gameObject.SetActive(true);
            titleText.text = string.IsNullOrWhiteSpace(page.PageTitle) ? "Recovered Document" : page.PageTitle;
        }

        if (bodyText != null)
        {
            bodyText.gameObject.SetActive(true);
            string body = page.GetBodyForReadCount(readCount);
            bodyText.text = string.IsNullOrWhiteSpace(body) ? "Unreadable text." : body;
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            bodyText.overflowMode = bodyScrollRect != null ? TextOverflowModes.Overflow : TextOverflowModes.Truncate;
            bodyText.color = new Color(bodyText.color.r, bodyText.color.g, bodyText.color.b, 1f);
            bodyText.maxVisibleCharacters = int.MaxValue;
            bodyText.maxVisibleWords = int.MaxValue;
            bodyText.maxVisibleLines = int.MaxValue;
            bodyText.ForceMeshUpdate();
        }

        if (footerText != null)
        {
            if (showFooter)
            {
                footerText.gameObject.SetActive(true);
                footerText.text = showReadCountInFooter
                    ? $"Entry {page.PageId}  |  Reads: {readCount}"
                    : $"Entry {page.PageId}";
            }
            else
            {
                footerText.gameObject.SetActive(false);
            }
        }

        if (rootPanel != null)
            rootPanel.SetActive(true);

        if (bodyScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(bodyScrollRect.content);
            bodyScrollRect.verticalNormalizedPosition = 1f;
        }

        if (lockCursorWhileOpen)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (freezeGameplayWhileReading && Time.timeScale > 0f)
        {
            Time.timeScale = 0f;
            pausedGameplayForLore = true;
        }

        IsOpen = true;
    }

    public void Hide()
    {
        if (rootPanel != null)
            rootPanel.SetActive(false);

        if (pausedGameplayForLore)
        {
            Time.timeScale = 1f;
            pausedGameplayForLore = false;
        }

        IsOpen = false;
    }

    private void EnsureBodyScrollRect()
    {
        if (bodyText == null)
            return;

        if (bodyScrollRect == null)
            bodyScrollRect = bodyText.GetComponentInParent<ScrollRect>(true);

        if (bodyScrollRect != null)
            return;

        RectTransform bodyRect = bodyText.rectTransform;
        RectTransform originalParent = bodyRect.parent as RectTransform;
        if (originalParent == null)
            return;

        GameObject viewportObject = new("LoreBodyViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        viewportObject.layer = bodyText.gameObject.layer;

        RectTransform viewportRect = viewportObject.GetComponent<RectTransform>();
        viewportRect.SetParent(originalParent, false);
        viewportRect.SetSiblingIndex(bodyRect.GetSiblingIndex());
        viewportRect.anchorMin = bodyRect.anchorMin;
        viewportRect.anchorMax = bodyRect.anchorMax;
        viewportRect.pivot = bodyRect.pivot;
        viewportRect.anchoredPosition = bodyRect.anchoredPosition;
        viewportRect.sizeDelta = bodyRect.sizeDelta;
        viewportRect.localRotation = bodyRect.localRotation;
        viewportRect.localScale = bodyRect.localScale;

        Image viewportImage = viewportObject.GetComponent<Image>();
        viewportImage.color = new Color(1f, 1f, 1f, 0.001f);
        viewportImage.raycastTarget = true;
        viewportImage.maskable = true;

        bodyRect.SetParent(viewportRect, false);
        bodyRect.anchorMin = new Vector2(0f, 1f);
        bodyRect.anchorMax = new Vector2(1f, 1f);
        bodyRect.pivot = new Vector2(0f, 1f);
        bodyRect.anchoredPosition = Vector2.zero;
        bodyRect.sizeDelta = new Vector2(0f, Mathf.Max(bodyRect.sizeDelta.y, 0f));

        ContentSizeFitter contentSizeFitter = bodyText.GetComponent<ContentSizeFitter>();
        if (contentSizeFitter == null)
            contentSizeFitter = bodyText.gameObject.AddComponent<ContentSizeFitter>();

        contentSizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        contentSizeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        bodyText.raycastTarget = false;

        bodyScrollRect = viewportObject.GetComponent<ScrollRect>();
        bodyScrollRect.content = bodyRect;
        bodyScrollRect.viewport = viewportRect;
        bodyScrollRect.horizontal = false;
        bodyScrollRect.vertical = true;
        bodyScrollRect.movementType = ScrollRect.MovementType.Clamped;
        bodyScrollRect.scrollSensitivity = 24f;
        bodyScrollRect.inertia = true;
        bodyScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
    }

}
