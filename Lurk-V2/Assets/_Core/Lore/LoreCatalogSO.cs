using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "LoreCatalog", menuName = "ScriptableObjects/Lore/Catalog")]
public class LoreCatalogSO : ScriptableObject
{
    [SerializeField] private List<LorePageSO> pages = new();

    public IReadOnlyList<LorePageSO> Pages => pages;

    public List<LorePageSO> BuildPool(LoreStage stage, MonsterContext activeContext)
    {
        List<LorePageSO> pool = new();

        if (pages == null || pages.Count == 0)
            return pool;

        for (int i = 0; i < pages.Count; i++)
        {
            LorePageSO page = pages[i];
            if (page == null)
                continue;

            if (page.Stage != stage)
                continue;

            if (!page.IsCompatible(activeContext))
                continue;

            pool.Add(page);
        }

        return pool;
    }
}
