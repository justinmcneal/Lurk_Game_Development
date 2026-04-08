using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Credits screen with auto-scrolling text.
/// Scrolls through team names, roles, assets, and music credits.
/// Supports looping or stop-at-bottom modes.
/// </summary>
public class CreditsUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private TextMeshProUGUI creditsText;
    [SerializeField] private Button backButton;

    [Header("Scroll Settings")]
    [SerializeField] private float scrollSpeed = 30f;
    [SerializeField] private float startDelay = 1.5f;

    [Header("Looping")]
    [SerializeField] private bool loop = true;
    [SerializeField] private float bottomPadding = 80f;

    [Header("Credits Content (Edit in Inspector or use default)")]
    [SerializeField, TextArea(20, 50)] private string customCreditsContent;

    private bool isScrolling;
    private float delayTimer;
    private bool hasStarted;
    private bool reachedBottom;
    private RectTransform contentRect;
    private float singleCopyHeight;
    private bool builtLoop;
    private int framesToWait;

    private const string DEFAULT_CREDITS =
@"<align=center><size=16><color=#9A9A9A>A Game by</color></size>
<size=28><b>Lurk Studios</b></size></align>

<align=left>
<pos=260><size=16><color=#9A9A9A>Project Lead / Game Director</color></size><pos=650><size=20><b>[Member 1]</b></size>
\n
<pos=260><size=16><color=#9A9A9A>Lead Programmer</color></size><pos=650><size=20><b>[Member 2]</b></size>
\n
<pos=260><size=16><color=#9A9A9A>Programmer</color></size><pos=650><size=20><b>[Member 3]</b></size>
\n
<pos=260><size=16><color=#9A9A9A>UI / UX Designer</color></size><pos=650><size=20><b>[Member 4]</b></size>
\n
<pos=260><size=16><color=#9A9A9A>3D Artist / Environment Artist</color></size><pos=650><size=20><b>[Member 5]</b></size>
\n
<pos=260><size=16><color=#9A9A9A>Character / Monster Artist</color></size><pos=650><size=20><b>[Member 6]</b></size>
\n
<pos=260><size=16><color=#9A9A9A>Animator</color></size><pos=650><size=20><b>[Member 7]</b></size>
\n
<pos=260><size=16><color=#9A9A9A>Sound Designer / Audio Engineer</color></size><pos=650><size=20><b>[Member 8]</b></size>
\n
<pos=260><size=16><color=#9A9A9A>Game Designer / Level Designer</color></size><pos=650><size=20><b>[Member 9]</b></size>
\n
<pos=260><size=16><color=#9A9A9A>QA Tester</color></size><pos=650><size=20><b>[Member 10]</b></size>
</align>

<alpha=#00>\n\n</alpha>
<align=center><size=22><b>— MUSIC —</b></size></align>
<alpha=#00>\n</alpha>

<align=left>
<pos=260><size=16><color=#9A9A9A>Menu Theme</color></size><pos=650><size=20><b>[Track Name]</b></size>
\n
<pos=260><size=16><color=#9A9A9A>Artist</color></size><pos=650><size=20><b>[Artist]</b></size>

<alpha=#00>\n</alpha>

<pos=260><size=16><color=#9A9A9A>In-Game Ambience</color></size><pos=650><size=20><b>[Track Name]</b></size>
\n
<pos=260><size=16><color=#9A9A9A>Artist</color></size><pos=650><size=20><b>[Artist]</b></size>
</align>

<alpha=#00>\n\n</alpha>
<align=center><size=22><b>— ASSETS —</b></size></align>
<alpha=#00>\n</alpha>

<align=left>
<pos=260><size=16><color=#9A9A9A>[Asset Pack Name]</color></size><pos=650><size=16><b>by [Creator] — Unity Asset Store</b></size>
\n
<pos=260><size=16><color=#9A9A9A>[Asset Pack Name]</color></size><pos=650><size=16><b>by [Creator] — Unity Asset Store</b></size>
</align>

<alpha=#00>\n\n</alpha>
<align=center><size=22><b>— TOOLS —</b></size></align>
<alpha=#00>\n</alpha>

<align=left>
<pos=260><size=16><color=#9A9A9A>Unity 6</color></size><pos=650><size=16><b>Engine</b></size>
\n
<pos=260><size=16><color=#9A9A9A>Blender</color></size><pos=650><size=16><b>3D Modeling</b></size>
\n
<pos=260><size=16><color=#9A9A9A>Visual Studio Code</color></size><pos=650><size=16><b>IDE</b></size>
</align>

<alpha=#00>\n\n</alpha>
<align=center><size=22><b>— SPECIAL THANKS —</b></size></align>
<alpha=#00>\n</alpha>

<align=left>
<pos=260><size=16><color=#9A9A9A>[Advisor / Professor Name]</color></size><pos=650><size=16><b>Guidance</b></size>
\n
<pos=260><size=16><color=#9A9A9A>[School / Organization]</color></size><pos=650><size=16><b>Support</b></size>
\n
<pos=260><size=16><color=#9A9A9A>Our Playtesters</color></size><pos=650><size=16><b>Everyone who survived</b></size>
</align>

<alpha=#00>\n\n</alpha>
<align=center><size=16><b>Made with Unity</b></size>

<alpha=#00>\n</alpha>
<size=16><color=#9A9A9A>© 2026 Lurk Studios. All rights reserved.</color></size></align>";

    private void OnEnable()
    {
        ApplyCreditsText();
        builtLoop = false;
        framesToWait = 2;
        ResetScroll();
    }

    private void Update()
    {
        if (!isScrolling) return;

        if (!hasStarted)
        {
            delayTimer += Time.deltaTime;
            if (delayTimer >= startDelay)
                hasStarted = true;
            return;
        }

        if (scrollRect == null || scrollRect.content == null) return;

        if (loop)
        {
            if (!builtLoop)
            {
                BuildLoopIfNeeded();
                return;
            }

            var pos = contentRect.anchoredPosition;
            pos.y += scrollSpeed * Time.deltaTime;

            if (pos.y >= singleCopyHeight + bottomPadding)
                pos.y -= singleCopyHeight + bottomPadding;

            contentRect.anchoredPosition = pos;
        }
        else
        {
            if (reachedBottom) return;

            float contentHeight = scrollRect.content.rect.height;
            float viewportHeight = scrollRect.viewport.rect.height;

            if (contentHeight > viewportHeight)
            {
                float scrollAmount = (scrollSpeed * Time.deltaTime) / (contentHeight - viewportHeight);
                scrollRect.verticalNormalizedPosition -= scrollAmount;

                if (scrollRect.verticalNormalizedPosition <= 0f)
                {
                    scrollRect.verticalNormalizedPosition = 0f;
                    reachedBottom = true;
                }
            }
        }
    }

    private void BuildLoopIfNeeded()
    {
        if (!loop || builtLoop) return;
        if (scrollRect == null || scrollRect.content == null || creditsText == null) return;

        if (framesToWait > 0)
        {
            framesToWait--;
            return;
        }

        creditsText.ForceMeshUpdate();
        singleCopyHeight = creditsText.preferredHeight;

        if (singleCopyHeight < 100f)
        {
            framesToWait = 1;
            return;
        }

        string original = creditsText.text.Trim();
        creditsText.text = original + "\n\n\n\n\n\n\n\n" + original;

        creditsText.ForceMeshUpdate();
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)scrollRect.content);
        Canvas.ForceUpdateCanvases();

        contentRect = scrollRect.content;
        builtLoop = true;

        scrollRect.inertia = false;
        scrollRect.movementType = ScrollRect.MovementType.Unrestricted;
    }

    public void ResetScroll()
    {
        delayTimer = 0f;
        hasStarted = false;
        reachedBottom = false;
        isScrolling = true;

        if (scrollRect == null) return;

        if (loop)
        {
            if (scrollRect.content != null)
                scrollRect.content.anchoredPosition = new Vector2(scrollRect.content.anchoredPosition.x, 0f);
        }
        else
        {
            scrollRect.verticalNormalizedPosition = 1f;
        }
    }

    public void SetCreditsContent(string content)
    {
        if (creditsText != null)
            creditsText.text = content;
    }

    private void ApplyCreditsText()
    {
        if (!creditsText) return;

        creditsText.text = !string.IsNullOrWhiteSpace(customCreditsContent)
            ? customCreditsContent
            : DEFAULT_CREDITS;
    }
}
