using UnityEngine;

[DisallowMultipleComponent]
public class LorePlacement : MonoBehaviour
{
    [Header("Placement")]
    [SerializeField] private string slotId = "slot-01";
    [SerializeField] private string persistentId;
    [SerializeField] private LorePlacementBand placementBand = LorePlacementBand.CriticalPath;
    [SerializeField] private bool allowAutoAssignment = true;

    [Header("Optional Manual Override")]
    [SerializeField] private LorePageSO fixedPage;

    [Tooltip("If true, runtime auto-assigned pages take priority over Fixed Page.")]
    [SerializeField] private bool preferAssignedPage = true;

    [Header("Read Behavior")]
    [SerializeField] private bool singleUse;
    [SerializeField] private Collider interactionCollider;
    [SerializeField] private Renderer[] renderersToHideOnConsume;

    private LorePageSO assignedPage;
    private bool consumed;

    public string SlotId => slotId;
    public LorePlacementBand PlacementBand => placementBand;
    public bool AllowAutoAssignment => allowAutoAssignment;
    public bool IsConsumed => consumed;
    public bool HasAssignedPage => assignedPage != null || fixedPage != null;

    public LorePageSO ActivePage
    {
        get
        {
            if (preferAssignedPage && assignedPage != null)
                return assignedPage;

            if (fixedPage != null)
                return fixedPage;

            return assignedPage;
        }
    }

    public bool TryAssignPage(LorePageSO page)
    {
        if (!allowAutoAssignment)
            return false;

        assignedPage = page;
        return assignedPage != null;
    }

    public bool CanInteract()
    {
        if (consumed)
            return false;

        return ActivePage != null;
    }

    public LorePageSO ConsumeReadAndGetPage()
    {
        LorePageSO page = ActivePage;
        if (page == null)
            return null;

        if (singleUse)
        {
            GameSaveState.MarkInteractableCollected(GetSaveId());
            ConsumeVisuals();
        }

        return page;
    }

    public void DeactivatePlacement()
    {
        if (interactionCollider != null)
            interactionCollider.enabled = false;

        gameObject.SetActive(false);
    }

    private void ConsumeVisuals()
    {
        consumed = true;

        if (interactionCollider != null)
            interactionCollider.enabled = false;

        if (renderersToHideOnConsume == null)
            return;

        for (int i = 0; i < renderersToHideOnConsume.Length; i++)
        {
            if (renderersToHideOnConsume[i] != null)
                renderersToHideOnConsume[i].enabled = false;
        }
    }

    private void Start()
    {
        EnsurePersistentId();
        if (!singleUse)
            return;

        if (GameSaveState.IsInteractableCollected(GetSaveId()))
            ConsumeVisuals();
    }

    private void EnsurePersistentId()
    {
        if (!string.IsNullOrWhiteSpace(persistentId))
            return;

        Vector3 p = transform.position;
        persistentId = $"{name}_{Mathf.RoundToInt(p.x * 100f)}_{Mathf.RoundToInt(p.y * 100f)}_{Mathf.RoundToInt(p.z * 100f)}";
    }

    private string GetSaveId()
    {
        EnsurePersistentId();
        return $"{gameObject.scene.name}:lore:{persistentId}";
    }
}
