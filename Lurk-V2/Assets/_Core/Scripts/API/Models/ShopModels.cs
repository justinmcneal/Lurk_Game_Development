using System;
using System.Collections.Generic;

[Serializable]
public class ShopItemResponse
{
    public string itemId;
    public string displayName;
    public string description;
    public string priceWei;
    public float priceEth;
    public bool oneTimePurchase;
    public string category;
    public string iconUrl;
}

[Serializable]
public class ShopItemsResponse
{
    public bool success;
    public List<ShopItemResponse> data;
}

[Serializable]
public class PurchaseRequest
{
    public string itemId;
    public string txHash;
    public string walletAddress;
}

[Serializable]
public class PurchaseResponse
{
    public bool success;
    public PurchaseData data;
    public string error;
}

[Serializable]
public class PurchaseData
{
    public string purchaseId;
    public string status;
}

[Serializable]
public class PurchaseStatusResponse
{
    public bool success;
    public PurchaseStatusData data;
    public string error;
}

[Serializable]
public class PurchaseStatusData
{
    public string status;
    public int blockNumber;
    public string confirmedAt;
    public ShopItemSummary shopItem;
}

[Serializable]
public class ShopItemSummary
{
    public string itemId;
    public string displayName;
}

[Serializable]
public class InventoryResponse
{
    public bool success;
    public List<InventoryItem> data;
}

[Serializable]
public class InventoryItem
{
    public string itemId;
    public int quantity;
}

[Serializable]
public class OwnedItemsResponse
{
    public bool success;
    public List<string> data;
}

[Serializable]
public class WalletNonceResponse
{
    public bool success;
    public WalletNonceData data;
}

[Serializable]
public class WalletNonceData
{
    public string nonce;
    public string message;
}

[Serializable]
public class WalletLinkRequest
{
    public string address;
    public string signature;
    public string nonce;
}

[Serializable]
public class WalletResponse
{
    public bool success;
    public WalletData data;
    public string error;
}

[Serializable]
public class WalletData
{
    public string address;
}

[Serializable]
public class DesktopSessionCreateResponse
{
    public bool success;
    public DesktopSessionCreateData data;
    public string error;
}

[Serializable]
public class DesktopSessionCreateData
{
    public string sessionId;
    public string type;
    public string status;
    public string launchUrl;
    public string expiresAt;
}

[Serializable]
public class DesktopSessionStatusResponse
{
    public bool success;
    public DesktopSessionStatusData data;
    public string error;
}

[Serializable]
public class DesktopSessionStatusData
{
    public string sessionId;
    public string type;
    public string status;
    public string walletAddress;
    public string txHash;
    public string error;
    public string expiresAt;
}
