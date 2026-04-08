using UnityEngine;

/// <summary>
/// Marks runtime inventory objects that originate from the blockchain/backend shop.
/// This provides a stable logical itemId so save/continue can restore owned items
/// even when instance-specific PickableItem save IDs are not available in-scene.
/// </summary>
public class ShopOwnedItemTag : MonoBehaviour
{
    [SerializeField] private string itemId;

    public string ItemId => itemId;

    public void SetItemId(string value)
    {
        itemId = string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().ToLowerInvariant();
    }
}
