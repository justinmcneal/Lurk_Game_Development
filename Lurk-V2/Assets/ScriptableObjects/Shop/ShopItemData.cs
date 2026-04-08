using UnityEngine;

/// <summary>
/// Local ScriptableObject for icon references and world prefab mapping.
/// Prices are now fetched from backend API.
/// </summary>
[CreateAssetMenu(menuName = "Shop/Shop Item Reference", fileName = "ShopItem_")]
public class ShopItemData : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Must match backend itemId exactly")]
    public string itemId = "item_unique_id";

    [Header("Visuals (Local)")]
    public Sprite icon;

    [Header("World Prefab")]
    [Tooltip("The prefab spawned and placed into the backpack when the player owns this item. Must have a PickableItem component.")]
    public GameObject itemPrefab;

    // NOTE: Price removed - fetched from backend
    // NOTE: oneTimePurchase removed - handled by backend
}
