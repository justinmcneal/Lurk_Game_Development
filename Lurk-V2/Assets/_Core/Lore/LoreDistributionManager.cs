using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public class LoreDistributionManager : MonoBehaviour
{
    [Serializable]
    public class StageDistribution
    {
        public LoreStage stage = LoreStage.Level1;
        public MonsterContext activeMonsterContext = MonsterContext.MonsterA;

        [Min(0)] public int criticalPathCount = 5;
        [Min(0)] public int sideRouteCount = 2;
        [Min(0)] public int highRiskCount = 1;
    }

    [Header("Catalog")]
    [SerializeField] private LoreCatalogSO catalog;

    [Header("Stage")]
    [SerializeField] private LoreStage currentStage = LoreStage.Level1;
    [SerializeField] private List<StageDistribution> stageDistributions = new();

    [Header("Behavior")]
    [SerializeField] private bool runOnStart = true;
    [SerializeField] private bool deactivateUnusedPlacements = true;
    [SerializeField] private bool deterministicByScene = true;
    [SerializeField] private int randomSeedOffset = 0;
    [SerializeField] private bool logAssignments = true;

    private void Start()
    {
        EnsureDefaultDistributions();

        if (runOnStart)
            Distribute();
    }

    private void OnValidate()
    {
        EnsureDefaultDistributions();
    }

    [ContextMenu("Distribute Lore")]
    public void Distribute()
    {
        if (catalog == null)
        {
            Debug.LogWarning("[LoreDistributionManager] No LoreCatalogSO assigned.");
            return;
        }

        StageDistribution config = GetDistributionForStage(currentStage);
        if (config == null)
        {
            Debug.LogWarning($"[LoreDistributionManager] No StageDistribution configured for {currentStage}.");
            return;
        }

        LorePlacement[] allPlacements = FindObjectsByType<LorePlacement>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        if (allPlacements == null || allPlacements.Length == 0)
        {
            Debug.LogWarning("[LoreDistributionManager] No LorePlacement objects found in scene.");
            return;
        }

        List<LorePageSO> pool = catalog.BuildPool(currentStage, config.activeMonsterContext);
        if (pool.Count == 0)
        {
            Debug.LogWarning($"[LoreDistributionManager] No lore pages available for {currentStage} ({config.activeMonsterContext}).");
            return;
        }

        System.Random rng = BuildRandom();
        Shuffle(pool, rng);

        List<LorePlacement> dynamicPlacements = new();
        for (int i = 0; i < allPlacements.Length; i++)
        {
            LorePlacement placement = allPlacements[i];
            if (placement == null)
                continue;

            if (placement.AllowAutoAssignment)
                dynamicPlacements.Add(placement);
        }

        List<LorePlacement> critical = FilterByBand(dynamicPlacements, LorePlacementBand.CriticalPath);
        List<LorePlacement> side = FilterByBand(dynamicPlacements, LorePlacementBand.SideRoute);
        List<LorePlacement> highRisk = FilterByBand(dynamicPlacements, LorePlacementBand.HighRisk);

        Shuffle(critical, rng);
        Shuffle(side, rng);
        Shuffle(highRisk, rng);

        int index = 0;
        index = Assign(pool, index, critical, config.criticalPathCount);
        index = Assign(pool, index, side, config.sideRouteCount);
        index = Assign(pool, index, highRisk, config.highRiskCount);

        if (deactivateUnusedPlacements)
        {
            for (int i = 0; i < allPlacements.Length; i++)
            {
                LorePlacement placement = allPlacements[i];
                if (placement == null)
                    continue;

                if (!placement.HasAssignedPage)
                    placement.DeactivatePlacement();
            }
        }

        Debug.Log($"[LoreDistributionManager] Assigned {Mathf.Min(index, pool.Count)} lore pages for {currentStage}.");
    }

    private StageDistribution GetDistributionForStage(LoreStage stage)
    {
        for (int i = 0; i < stageDistributions.Count; i++)
        {
            if (stageDistributions[i] != null && stageDistributions[i].stage == stage)
                return stageDistributions[i];
        }

        return null;
    }

    private void EnsureDefaultDistributions()
    {
        if (stageDistributions == null)
            stageDistributions = new List<StageDistribution>();

        EnsureStageDistribution(LoreStage.Level1, MonsterContext.MonsterA, 5, 2, 1);
        EnsureStageDistribution(LoreStage.Level2, MonsterContext.MonsterB, 4, 2, 1);
        EnsureStageDistribution(LoreStage.Level3, MonsterContext.Both, 2, 2, 1);
    }

    private void EnsureStageDistribution(
        LoreStage stage,
        MonsterContext context,
        int criticalCount,
        int sideCount,
        int highRiskCount)
    {
        StageDistribution existing = GetDistributionForStage(stage);
        if (existing != null)
            return;

        stageDistributions.Add(new StageDistribution
        {
            stage = stage,
            activeMonsterContext = context,
            criticalPathCount = criticalCount,
            sideRouteCount = sideCount,
            highRiskCount = highRiskCount
        });
    }

    private int Assign(List<LorePageSO> pool, int startIndex, List<LorePlacement> placements, int targetCount)
    {
        int assigned = 0;
        int pageIndex = startIndex;

        for (int i = 0; i < placements.Count; i++)
        {
            if (assigned >= targetCount)
                break;

            if (pageIndex >= pool.Count)
                break;

            LorePlacement placement = placements[i];
            if (placement == null)
                continue;

            bool ok = placement.TryAssignPage(pool[pageIndex]);
            if (!ok)
                continue;

            if (logAssignments && pool[pageIndex] != null)
            {
                Debug.Log(
                    $"[LoreDistributionManager] Slot '{placement.SlotId}' ({placement.PlacementBand}) -> {pool[pageIndex].PageId} ({pool[pageIndex].PageTitle})"
                );
            }

            assigned++;
            pageIndex++;
        }

        return pageIndex;
    }

    private System.Random BuildRandom()
    {
        if (!deterministicByScene)
            return new System.Random(Environment.TickCount + randomSeedOffset);

        string sceneName = SceneManager.GetActiveScene().name;
        int seed = sceneName.GetHashCode() ^ ((int)currentStage * 486187739) ^ randomSeedOffset;
        return new System.Random(seed);
    }

    private static List<LorePlacement> FilterByBand(List<LorePlacement> source, LorePlacementBand band)
    {
        List<LorePlacement> result = new();
        for (int i = 0; i < source.Count; i++)
        {
            if (source[i] != null && source[i].PlacementBand == band)
                result.Add(source[i]);
        }

        return result;
    }

    private static void Shuffle<T>(List<T> list, System.Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
