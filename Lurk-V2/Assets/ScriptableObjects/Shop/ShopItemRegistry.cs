using UnityEngine;

/// <summary>
/// Central registry of all shop items.
/// Create one instance via Assets > Create > Shop > Shop Item Registry.
/// Drag all ShopItemData assets into the "Items" list.
/// Assign this asset to InventoryPreloader in the game scene.
/// </summary>
[CreateAssetMenu(menuName = "Shop/Shop Item Registry", fileName = "ShopItemRegistry")]
public class ShopItemRegistry : ScriptableObject
{
    [Tooltip("All ShopItemData assets. Each entry maps an itemId to a world prefab.")]
    public ShopItemData[] items;

    /// <summary>
    /// Find a ShopItemData by its backend itemId.
    /// Returns null if not found.
    /// </summary>
    public ShopItemData Find(string itemId)
    {
        if (items == null) return null;

        foreach (var entry in items)
        {
            if (entry != null && entry.itemId == itemId)
                return entry;
        }

        return null;
    }
}
