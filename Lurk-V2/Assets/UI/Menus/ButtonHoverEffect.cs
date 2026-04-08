using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Audio;
using TMPro;

/// <summary>
/// Add hover effects to UI buttons - scale up + color change on hover.
/// Attach this to any Button.
/// </summary>
[RequireComponent(typeof(Button))]
public class ButtonHoverEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Scale Effect")]
    [SerializeField] private float hoverScale = 1.1f;
    [SerializeField] private float scaleSpeed = 10f;

    [Header("Color Effect")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color hoverColor = new Color(1f, 0.8f, 0.3f, 1f);

    [Header("Hover Indicator (Raw Image)")]

    [SerializeField] private Graphic hoverIndicator;

    [SerializeField] private float indicatorFadeSpeed = 12f;

    [Header("Audio")]
    [SerializeField] private AudioClip hoverSound;
    [SerializeField] private AudioClip clickSound;
    [SerializeField] private AudioMixerGroup sfxMixerGroup; // Assign SFX group

    private RectTransform rectTransform;
    private TextMeshProUGUI buttonText;
    private Button button;
    private Vector3 originalScale;
    private bool isHovered = false;

    private static AudioSource sharedAudioSource;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        button = GetComponent<Button>();
        buttonText = GetComponentInChildren<TextMeshProUGUI>();
        originalScale = rectTransform.localScale;

        if (hoverIndicator != null)
        {
            hoverIndicator.gameObject.SetActive(true);
            Color c = hoverIndicator.color;
            c.a = 0f;
            hoverIndicator.color = c;
        }


        if (sharedAudioSource == null)
        {
            var audioObj = new GameObject("UI_AudioSource");
            sharedAudioSource = audioObj.AddComponent<AudioSource>();
            sharedAudioSource.playOnAwake = false;
            DontDestroyOnLoad(audioObj);
        }

        // Route shared audio source to mixer (first button that initializes sets it)
        if (sharedAudioSource != null && sfxMixerGroup != null && sharedAudioSource.outputAudioMixerGroup == null)
        {
            sharedAudioSource.outputAudioMixerGroup = sfxMixerGroup;
        }

        button?.onClick.AddListener(PlayClickSound);
    }

    private void Update()
    {
        if (rectTransform == null) return;

        float targetScale = isHovered && button.interactable ? hoverScale : 1f;
        rectTransform.localScale = Vector3.Lerp(
            rectTransform.localScale,
            originalScale * targetScale,
            scaleSpeed * Time.unscaledDeltaTime   // unscaled so it works while paused
        );

        if (buttonText != null && button.interactable)
        {
            Color targetColor = isHovered ? hoverColor : normalColor;
            buttonText.color = Color.Lerp(
                buttonText.color,
                targetColor,
                scaleSpeed * Time.unscaledDeltaTime  // unscaled so it works while paused
            );
        }

        if (hoverIndicator != null)
        {
            float targetAlpha = (isHovered && button.interactable) ? 1f : 0f;
            Color c = hoverIndicator.color;
            c.a = Mathf.Lerp(c.a, targetAlpha, indicatorFadeSpeed * Time.unscaledDeltaTime);
            hoverIndicator.color = c;

            hoverIndicator.raycastTarget = false;
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!button.interactable) return;
        isHovered = true;
        PlayHoverSound();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
    }

    private void PlayHoverSound()
    {
        if (hoverSound != null && sharedAudioSource != null)
            sharedAudioSource.PlayOneShot(hoverSound, 0.5f);
    }

    private void PlayClickSound()
    {
        if (clickSound != null && sharedAudioSource != null)
            sharedAudioSource.PlayOneShot(clickSound, 0.7f);
    }

    private void OnDisable()
    {
        isHovered = false;

        if (rectTransform != null)
            rectTransform.localScale = originalScale;

        if (buttonText != null)
            buttonText.color = normalColor;

        if (hoverIndicator != null)
        {
            Color c = hoverIndicator.color;
            c.a = 0f;
            hoverIndicator.color = c;
        }
    }
}
