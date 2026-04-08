using UnityEngine;

/// <summary>
/// Marker component that makes a world GameObject detectable by <see cref="PickupController"/>.
/// 
/// Add this (and a Rigidbody) to any prop the player should be able to pick up.
/// Optionally add a <see cref="WeaponItem"/> sibling to also use it as a weapon.
/// </summary>
public class PickableItem : MonoBehaviour
{
    [Tooltip("Display name shown in the pickup prompt (e.g. 'Metal Pipe').")]
    public string DisplayName = "Item";

    [Tooltip("Optional icon used in backpack if no ShopItemData/registry icon is found.")]
    public Sprite IconOverride;

    [Tooltip("Uncheck to temporarily prevent pickup (e.g. while stored in backpack).")]
    public bool IsPickable = true;

    [SerializeField] private string persistentId;
    [SerializeField] private Vector3 initialWorldPosition;
    [SerializeField] private bool initialWorldPositionCaptured;

    private void Awake()
    {
        // Freeze the persistent ID from the original scene position before
        // any other script can move the item.
        CaptureInitialWorldPositionIfNeeded();
        EnsurePersistentId();
    }

    private void Start()
    {
        // On "Continue" launches, world pickable poses will be restored by
        // RestoreSavedWorldPickablePoses — skip the collected-check so items
        // remain active for the restore pass to reposition them.
        if (GameSaveState.IsContinueLaunchForActiveScene())
            return;

        if (GameSaveState.IsInteractableCollected(GetSaveId()))
            gameObject.SetActive(false);
    }

    public string GetSaveId()
    {
        EnsurePersistentId();
        return $"{gameObject.scene.name}:pickable:{persistentId}";
    }

    public void AssignPersistentId(string savePersistentId)
    {
        if (string.IsNullOrWhiteSpace(savePersistentId))
            return;

        persistentId = savePersistentId.Trim();
    }

    private void EnsurePersistentId()
    {
        if (!string.IsNullOrWhiteSpace(persistentId))
            return;

        CaptureInitialWorldPositionIfNeeded();
        Vector3 p = initialWorldPosition;
        persistentId = $"{name}_{Mathf.RoundToInt(p.x * 100f)}_{Mathf.RoundToInt(p.y * 100f)}_{Mathf.RoundToInt(p.z * 100f)}";
    }

    private void CaptureInitialWorldPositionIfNeeded()
    {
        if (initialWorldPositionCaptured)
            return;

        initialWorldPosition = transform.position;
        initialWorldPositionCaptured = true;
    }
}
