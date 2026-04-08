using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ItemCardHoverFX : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler,
    ISelectHandler, IDeselectHandler,
    IPointerDownHandler, IPointerUpHandler
{
    [Header("Refs")]
    [SerializeField] private CanvasGroup glowGroup;        // your Glow object
    [SerializeField] private CanvasGroup borderGroup;      // HighlightBorder object
    [SerializeField] private RectTransform card;           // root rect of the card

    [Header("Glow")]
    [SerializeField] private float glowHover = 0.35f;
    [SerializeField] private float glowSelected = 0.55f;

    [Header("Border")]
    [SerializeField] private float borderHover = 0.35f;
    [SerializeField] private float borderSelected = 0.7f;

    [Header("Motion")]
    [SerializeField] private float hoverScale = 1.015f;
    [SerializeField] private float pressScale = 0.985f;

    [Header("Timing")]
    [SerializeField] private float fadeTime = 0.10f;
    [SerializeField] private float scaleTime = 0.08f;

    bool hovered;
    bool selected;
    bool pressed;
    Coroutine fxCo;

    void Reset()
    {
        card = transform as RectTransform;
    }

    void Awake()
    {
        if (!card) card = transform as RectTransform;

        // start “off”
        if (glowGroup) glowGroup.alpha = 0f;
        if (borderGroup) borderGroup.alpha = 0f;
        if (card) card.localScale = Vector3.one;
    }

    public void OnPointerEnter(PointerEventData eventData) { hovered = true; UpdateFX(); }
    public void OnPointerExit(PointerEventData eventData) { hovered = false; pressed = false; UpdateFX(); }

    public void OnSelect(BaseEventData eventData) { selected = true; UpdateFX(); }
    public void OnDeselect(BaseEventData eventData) { selected = false; pressed = false; UpdateFX(); }

    public void OnPointerDown(PointerEventData eventData) { pressed = true; UpdateFX(); }
    public void OnPointerUp(PointerEventData eventData) { pressed = false; UpdateFX(); }

    void UpdateFX()
    {
        float targetGlow =
            selected ? glowSelected :
            hovered ? glowHover :
            0f;

        float targetBorder =
            selected ? borderSelected :
            hovered ? borderHover :
            0f;

        float targetScale =
            pressed ? pressScale :
            (hovered || selected) ? hoverScale :
            1f;

        if (fxCo != null) StopCoroutine(fxCo);
        fxCo = StartCoroutine(Animate(targetGlow, targetBorder, targetScale));
    }

    IEnumerator Animate(float glowA, float borderA, float scale)
    {
        float t = 0f;

        float glowStart = glowGroup ? glowGroup.alpha : 0f;
        float borderStart = borderGroup ? borderGroup.alpha : 0f;
        Vector3 scaleStart = card ? card.localScale : Vector3.one;
        Vector3 scaleEnd = Vector3.one * scale;

        float maxTime = Mathf.Max(fadeTime, scaleTime);
        if (maxTime <= 0f) maxTime = 0.01f;

        while (t < maxTime)
        {
            t += Time.unscaledDeltaTime;
            float kFade = fadeTime <= 0f ? 1f : Mathf.Clamp01(t / fadeTime);
            float kScale = scaleTime <= 0f ? 1f : Mathf.Clamp01(t / scaleTime);

            if (glowGroup) glowGroup.alpha = Mathf.Lerp(glowStart, glowA, kFade);
            if (borderGroup) borderGroup.alpha = Mathf.Lerp(borderStart, borderA, kFade);
            if (card) card.localScale = Vector3.Lerp(scaleStart, scaleEnd, kScale);

            yield return null;
        }

        if (glowGroup) glowGroup.alpha = glowA;
        if (borderGroup) borderGroup.alpha = borderA;
        if (card) card.localScale = scaleEnd;
    }
}