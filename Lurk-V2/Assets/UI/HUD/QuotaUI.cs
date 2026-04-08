using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class QuotaUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TextMeshProUGUI quotaText;
    [SerializeField] private TextMeshProUGUI objectiveText;
    [SerializeField] private Image tankIcon; // Optional: tank outline sprite
    [SerializeField] private Image tankFill; // Optional: tank fill sprite that changes with progress

    [Header("Settings")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color completedColor = Color.green;
    [SerializeField] private Color emptyTankColor = new Color(1f, 1f, 1f, 0.3f); // Dimmed for uncollected
    [SerializeField] private string collectObjectiveFormat = "Objective: Collect oxygen tanks ({0}/{1})";
    [SerializeField] private string submitObjectiveText = "Objective: Go to the terminal and submit";

    private OxygenManager oxygen;

    private void Start()
    {
        oxygen = FindFirstObjectByType<OxygenManager>();

        if (oxygen == null)
        {
            Debug.LogWarning("[QuotaUI] OxygenManager not found!");
            enabled = false;
            return;
        }
    }

    private void Update()
    {
        if (oxygen == null) return;

        int collected = oxygen.TanksCollected;
        int required = oxygen.QuotaTanksRequired;
        bool quotaMet = oxygen.QuotaMet;

        // Update text
        if (quotaText != null)
        {
            string objectiveLine = quotaMet
                ? submitObjectiveText
                : string.Format(collectObjectiveFormat, collected, required);

            // Fallback: if no dedicated objective label is assigned,
            // append objective to quota text so it still appears in-game.
            if (objectiveText == null)
                quotaText.text = $"Tanks: {collected}/{required}\n{objectiveLine}";
            else
                quotaText.text = $"Tanks: {collected}/{required}";

            quotaText.color = quotaMet ? completedColor : normalColor;
        }

        if (objectiveText != null)
        {
            objectiveText.text = quotaMet
                ? submitObjectiveText
                : string.Format(collectObjectiveFormat, collected, required);
            objectiveText.color = quotaMet ? completedColor : normalColor;
        }

        // Update tank outline - full opacity when quota met, partial otherwise
        if (tankIcon != null)
        {
            tankIcon.color = quotaMet ? completedColor : normalColor;
        }

        // Update tank fill - fill amount based on collection progress
        if (tankFill != null)
        {
            float fillPercent = required > 0 ? (float)collected / required : 0f;
            tankFill.fillAmount = fillPercent;
            tankFill.color = quotaMet ? completedColor : normalColor;
        }
    }
}
