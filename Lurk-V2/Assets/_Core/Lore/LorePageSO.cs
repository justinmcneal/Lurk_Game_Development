using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "LorePage", menuName = "ScriptableObjects/Lore/Page")]
public class LorePageSO : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string pageId = "lore.page.001";
    [SerializeField] private string pageTitle = "Untitled Document";

    [Header("Distribution")]
    [SerializeField] private LoreStage stage = LoreStage.Level1;
    [SerializeField] private MonsterContext requiredMonsterContext = MonsterContext.None;

    [Header("Content")]
    [TextArea(4, 12)]
    [SerializeField] private string bodyText;

    [Tooltip("Optional text shown on repeat reads. If empty, Body Text is reused.")]
    [TextArea(4, 12)]
    [SerializeField] private string repeatReadBodyText;

    [Tooltip("Optional progressive variants selected by read count (2nd read uses index 0, 3rd uses index 1, etc.).")]
    [TextArea(3, 8)]
    [SerializeField] private List<string> progressiveRepeatVariants = new();

    public string PageId => pageId;
    public string PageTitle => pageTitle;
    public LoreStage Stage => stage;
    public MonsterContext RequiredMonsterContext => requiredMonsterContext;

    public bool IsCompatible(MonsterContext activeContext)
    {
        if (requiredMonsterContext == MonsterContext.None)
            return true;

        return (activeContext & requiredMonsterContext) == requiredMonsterContext;
    }

    public string GetBodyForReadCount(int readCount)
    {
        if (readCount <= 1)
            return bodyText;

        if (progressiveRepeatVariants != null && progressiveRepeatVariants.Count > 0)
        {
            int variantIndex = Mathf.Clamp(readCount - 2, 0, progressiveRepeatVariants.Count - 1);
            if (!string.IsNullOrWhiteSpace(progressiveRepeatVariants[variantIndex]))
                return progressiveRepeatVariants[variantIndex];
        }

        if (!string.IsNullOrWhiteSpace(repeatReadBodyText))
            return repeatReadBodyText;

        return bodyText;
    }
}
