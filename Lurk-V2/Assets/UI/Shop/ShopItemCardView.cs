using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ShopItemCardView : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private Button buyButton;
    [SerializeField] private TMP_Text buyButtonText;
    [SerializeField] private GameObject ownedTag;

    private ShopItemResponse boundData;
    private Action<ShopItemResponse> onBuyCallback;

    public void Bind(
        ShopItemResponse item,
        bool isOwned,
        bool walletConnected,
        Action<ShopItemResponse> onBuy,
        Sprite iconSprite)
    {
        boundData = item;
        onBuyCallback = onBuy;

        if (iconImage != null)
        {
            iconImage.sprite = iconSprite;
            iconImage.enabled = iconSprite != null;

            if (iconSprite != null)
            {
                iconImage.preserveAspect = true;

                // Scale the icon to a reasonable max size while keeping aspect.
                const float targetMax = 120f;
                var size = iconSprite.rect.size;
                var scale = targetMax / Mathf.Max(size.x, size.y);
                iconImage.rectTransform.sizeDelta = size * scale;

                // Ensure visible on dark cards.
                iconImage.color = Color.white;
            }
        }

        if (nameText != null)
            nameText.text = item.displayName;

        if (priceText != null)
            priceText.text = $"{item.priceEth} ETH";

        if (descriptionText != null)
            descriptionText.text = item.description ?? "";

        if (ownedTag != null)
            ownedTag.SetActive(isOwned && item.oneTimePurchase);

        bool canBuy = walletConnected && (!isOwned || !item.oneTimePurchase);

        if (buyButton != null)
        {
            buyButton.interactable = canBuy;
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(() => onBuyCallback?.Invoke(boundData));
        }

        if (buyButtonText != null)
        {
            if (isOwned && item.oneTimePurchase)
                buyButtonText.text = "Owned";
            else if (!walletConnected)
                buyButtonText.text = "No Wallet";
            else
                buyButtonText.text = "Buy";
        }
    }
}
