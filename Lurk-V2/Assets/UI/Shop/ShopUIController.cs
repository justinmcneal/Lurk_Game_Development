using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ShopUIController : MonoBehaviour
{
    [Serializable]
    private struct ItemIcon
    {
        public string itemId;
        public Sprite sprite;
    }

    private const string ShopMigrationCompletedKey = "shop_blockchain_migration_v1";

    [Header("UI References")]
    [SerializeField] private Transform contentRoot;
    [SerializeField] private ShopItemCardView itemCardPrefab;
    [SerializeField] private TMP_Text walletStatusText;
    [SerializeField] private Button connectWalletButton;
    [SerializeField] private TMP_Text connectWalletButtonLabel;
    [SerializeField] private Button backButton;
    [SerializeField] private GameObject loadingOverlay;
    [SerializeField] private TMP_Text loadingText;
    [SerializeField] private TMP_Text walletBalanceText;
    [SerializeField] private ItemIcon[] itemIcons;

    [Header("Transaction UI")]
    [SerializeField] private GameObject transactionPanel;
    [SerializeField] private TMP_Text transactionStatusText;
    [SerializeField] private Button closeTransactionButton;
    
    [Header("Wallet Connect UI (Optional)")]
    [SerializeField] private GameObject walletConnectOverlay;
    [SerializeField] private TMP_Text walletConnectText;

    [Header("Local Item Catalog")]
    [SerializeField] private ShopItemData[] itemCatalog;

    [Header("Config")]
    [SerializeField] private string shopContractAddress = "0x594F64265F6d9D765b4D25253Fd8f294311C360B";
    [SerializeField] private string backSceneName = "StartScene";

    private readonly Dictionary<string, ShopItemData> itemLookup = new();
    private void BuildItemLookup(){
        itemLookup.Clear();
    if (itemCatalog == null) return;
    
    foreach (var data in itemCatalog){
        if (data == null || string.IsNullOrWhiteSpace(data.itemId)) continue;
            itemLookup[data.itemId] = data;
        }
    }

    private readonly List<ShopItemCardView> spawnedCards = new();
    private List<ShopItemResponse> shopItems = new();
    private HashSet<string> ownedItemIds = new();
    private bool isLoading = false;
    private bool postCatalogMigrationDone = false;
    private bool isWalletConnecting = false;
    private bool walletConnectUsesLoadingOverlay = false;
    private string pendingTransactionMessage;

    private void OnEnable()
    {
        if (!ValidateNoFallbackSetup())
        {
            enabled = false;
            return;
        }

        RunLegacyPlayerPrefsMigrationOnce();
        // Prepare local catalog lookup for resolving item icons
        BuildItemLookup();

        if (WalletManager.Instance != null)
        {
            WalletManager.Instance.OnWalletConnected += OnWalletConnected;
            WalletManager.Instance.OnWalletDisconnected += OnWalletDisconnected;
            WalletManager.Instance.OnTransactionError += OnWalletActionError;
        }

        if (connectWalletButton != null)
            connectWalletButton.onClick.AddListener(OnConnectWalletClicked);

        EnsureBackButton();
        if (backButton != null)
            backButton.onClick.AddListener(OnBackClicked);

        EnsureConnectWalletButtonLabel();

        if (closeTransactionButton != null)
            closeTransactionButton.onClick.AddListener(() => transactionPanel?.SetActive(false));

        if (transactionPanel != null)
            transactionPanel.SetActive(false);

        UpdateWalletBalanceTextDisconnected();
        RefreshShop();
    }

    private void OnDisable()
    {
        if (WalletManager.Instance != null)
        {
            WalletManager.Instance.OnWalletConnected -= OnWalletConnected;
            WalletManager.Instance.OnWalletDisconnected -= OnWalletDisconnected;
            WalletManager.Instance.OnTransactionError -= OnWalletActionError;
        }

        if (connectWalletButton != null)
            connectWalletButton.onClick.RemoveAllListeners();

        if (backButton != null)
            backButton.onClick.RemoveListener(OnBackClicked);

        if (closeTransactionButton != null)
            closeTransactionButton.onClick.RemoveAllListeners();
    }

    #region Shop Loading

    public void RefreshShop()
    {
        if (isLoading) return;

        if (ShopAPIService.Instance == null)
        {
            UpdateWalletStatus();
            RebuildUI();
            FlushPendingTransactionStatus();
            return;
        }

        StartCoroutine(LoadShopDataCoroutine());
    }

    private IEnumerator LoadShopDataCoroutine()
    {
        isLoading = true;
        ShowLoading("Loading shop...");

        bool itemsLoaded = false;
        bool itemsError = false;

        ShopAPIService.Instance.GetShopItems(
            items =>
            {
                shopItems = items;
                itemsLoaded = true;
            },
            error =>
            {
                Debug.LogError($"Failed to load shop items: {error}");
                itemsError = true;
            }
        );

        while (!itemsLoaded && !itemsError)
            yield return null;

        MigrateOwnedItemKeysFromCatalog();

        if (AuthService.Instance != null && AuthService.Instance.IsLoggedIn)
        {
            bool ownedLoaded = false;

            ShopAPIService.Instance.GetOwnedItemIds(
                ids =>
                {
                    ownedItemIds = new HashSet<string>(ids);
                    ownedLoaded = true;
                },
                error =>
                {
                    Debug.LogWarning($"Failed to load owned items: {error}");
                    ownedLoaded = true;
                }
            );

            while (!ownedLoaded)
                yield return null;
        }

        HideLoading();
        RebuildUI();
        isLoading = false;
        FlushPendingTransactionStatus();
    }

    #endregion

    #region Setup

    private bool ValidateNoFallbackSetup()
    {
        bool valid = true;

        if (contentRoot == null) { Debug.LogWarning("ShopUIController: contentRoot is not wired. Item cards will not render."); }
        if (itemCardPrefab == null) { Debug.LogWarning("ShopUIController: itemCardPrefab is not wired. Item cards will not render."); }
        if (walletStatusText == null) { Debug.LogWarning("ShopUIController: walletStatusText is not wired."); }
        if (connectWalletButton == null) { Debug.LogError("ShopUIController: connectWalletButton is not wired."); valid = false; }
        if (loadingOverlay == null) { Debug.LogWarning("ShopUIController: loadingOverlay is not wired."); }
        if (loadingText == null) { Debug.LogWarning("ShopUIController: loadingText is not wired."); }
        if (transactionPanel == null) { Debug.LogWarning("ShopUIController: transactionPanel is not wired."); }
        if (transactionStatusText == null) { Debug.LogWarning("ShopUIController: transactionStatusText is not wired."); }
        if (closeTransactionButton == null) { Debug.LogWarning("ShopUIController: closeTransactionButton is not wired."); }
        if (string.IsNullOrWhiteSpace(shopContractAddress) || shopContractAddress == "0x...")
        {
            Debug.LogWarning("ShopUIController: shopContractAddress is not set. Purchases will fail.");
        }

        if (ShopAPIService.Instance == null)
        {
            Debug.LogWarning("ShopUIController: ShopAPIService instance not found in scene. Shop list will not load.");
        }

        if (WalletManager.Instance == null)
        {
            Debug.LogError("ShopUIController: WalletManager instance not found in scene.");
            valid = false;
        }

        return valid;
    }

    #endregion

    #region Migration

    private void RunLegacyPlayerPrefsMigrationOnce()
    {
        if (PlayerPrefs.GetInt(ShopMigrationCompletedKey, 0) == 1)
            return;

        PlayerPrefs.DeleteKey("player_currency");

        // Known legacy keys from old local shop and previous prototypes.
        PlayerPrefs.DeleteKey("owned_oxygen_small");
        PlayerPrefs.DeleteKey("owned_battery_pack");
        PlayerPrefs.DeleteKey("owned_medkit");
        PlayerPrefs.DeleteKey("owned_flashlight");
        PlayerPrefs.DeleteKey("owned_skin_shadow");
        PlayerPrefs.DeleteKey("owned_skin_neon");

        PlayerPrefs.SetInt(ShopMigrationCompletedKey, 1);
        PlayerPrefs.Save();
    }

    private void MigrateOwnedItemKeysFromCatalog()
    {
        if (postCatalogMigrationDone || shopItems == null || shopItems.Count == 0)
            return;

        foreach (var item in shopItems)
        {
            if (!string.IsNullOrWhiteSpace(item.itemId))
                PlayerPrefs.DeleteKey($"owned_{item.itemId}");
        }

        PlayerPrefs.Save();
        postCatalogMigrationDone = true;
    }

    #endregion

    #region UI Building

    private void RebuildUI()
    {
        // Destroy any previously spawned cards
        foreach (var c in spawnedCards)
        {
            if (c != null)
                Destroy(c.gameObject);
        }
        spawnedCards.Clear();

        UpdateWalletStatus();

        if (contentRoot == null || itemCardPrefab == null)
            return;

        // Create a card for each shop item and bind data (resolving local icon if available)
        foreach (var item in shopItems)
        {
            var card = Instantiate(itemCardPrefab, contentRoot);
            spawnedCards.Add(card);

            bool isOwned = ownedItemIds.Contains(item.itemId);
            bool walletConnected = WalletManager.Instance?.IsConnected ?? false;

            Sprite iconSprite = null;
            ShopItemData localData = null;
            if (!string.IsNullOrWhiteSpace(item.itemId) && itemLookup.TryGetValue(item.itemId, out localData))
            {
                iconSprite = localData?.icon;
            }
            else if (!string.IsNullOrWhiteSpace(item.itemId))
            {
                Debug.LogWarning($"ShopUIController: Item '{item.itemId}' is missing from the Item Catalog.");
            }

            if (iconSprite == null)
                iconSprite = GetIconSprite(item.itemId);

            card.Bind(item, isOwned, walletConnected, OnBuyClicked, iconSprite);
        }
    }

    private void UpdateWalletStatus()
    {
        if (walletStatusText == null) return;

        if (WalletManager.Instance?.IsConnected == true)
        {
            var address = WalletManager.Instance.ConnectedAddress;
            var shortAddress = !string.IsNullOrEmpty(address) && address.Length > 10
                ? $"{address[..6]}...{address[^4..]}"
                : address;
            walletStatusText.text = $"Wallet: {shortAddress}";
            RefreshWalletBalance();

            if (connectWalletButton != null)
            {
                var label = EnsureConnectWalletButtonLabel();
                if (label != null)
                    label.text = "Disconnect";
            }
        }
        else
        {
            walletStatusText.text = "No wallet connected";
            UpdateWalletBalanceTextDisconnected();

            if (connectWalletButton != null)
            {
                var label = EnsureConnectWalletButtonLabel();
                if (label != null)
                    label.text = "Connect Wallet";
            }
        }
    }

    private TMP_Text EnsureConnectWalletButtonLabel()
    {
        if (connectWalletButton == null)
            return null;

        if (connectWalletButtonLabel != null)
            return connectWalletButtonLabel;

        connectWalletButtonLabel = connectWalletButton.GetComponentInChildren<TMP_Text>(true);
        if (connectWalletButtonLabel != null)
            return connectWalletButtonLabel;

        var labelObject = new GameObject("Label", typeof(RectTransform));
        labelObject.transform.SetParent(connectWalletButton.transform, false);

        var rect = labelObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var label = labelObject.AddComponent<TextMeshProUGUI>();
        label.text = "Connect Wallet";
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.fontSize = 28f;
        label.raycastTarget = false;

        connectWalletButtonLabel = label;
        return connectWalletButtonLabel;
    }

    private void EnsureBackButton()
    {
        if (backButton != null)
            return;

        var buttons = GetComponentsInChildren<Button>(true);
        foreach (var button in buttons)
        {
            if (button == null)
                continue;

            var name = button.gameObject.name;
            if (!string.IsNullOrEmpty(name) && name.IndexOf("back", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                backButton = button;
                return;
            }
        }

        // Some scene variants have a plain TMP label named "Back" without a Button component.
        var labels = GetComponentsInChildren<TMP_Text>(true);
        foreach (var label in labels)
        {
            if (label == null || string.IsNullOrWhiteSpace(label.text))
                continue;

            if (!string.Equals(label.text.Trim(), "Back", StringComparison.OrdinalIgnoreCase))
                continue;

            var button = label.GetComponent<Button>();
            if (button == null)
                button = label.gameObject.AddComponent<Button>();

            button.targetGraphic = label;
            backButton = button;
            return;
        }
    }

    #endregion

    #region Purchase Flow

    private string pendingItemId;

    private void OnBuyClicked(ShopItemResponse item)
    {
        if (WalletManager.Instance?.IsConnected != true)
        {
            ShowTransactionStatus("Please connect your wallet first.");
            return;
        }

        pendingItemId = item.itemId;

        ShowTransactionStatus($"Confirm transaction in your wallet...\n\nItem: {item.displayName}\nPrice: {item.priceEth} ETH");

        WalletManager.Instance.SendETH(
            shopContractAddress,
            item.priceWei,
            OnTransactionSent,
            OnTransactionError
        );
    }

    private void OnTransactionSent(string txHash)
    {
        ShowTransactionStatus($"Transaction submitted!\n\nHash: {txHash[..10]}...\n\nWaiting for confirmation...");

        ShopAPIService.Instance.SubmitPurchase(
            pendingItemId,
            txHash,
            WalletManager.Instance.ConnectedAddress,
            data =>
            {
                StartCoroutine(PollPurchaseStatusCoroutine(txHash));
            },
            error =>
            {
                ShowTransactionStatus($"Error: {error}\n\nTransaction may still confirm. Check your wallet.");
            }
        );
    }

    private void OnTransactionError(string error)
    {
        ShowTransactionStatus($"Transaction failed:\n\n{error}");
    }

    private IEnumerator PollPurchaseStatusCoroutine(string txHash)
    {
        int attempts = 0;
        const int maxAttempts = 60;
        int consecutiveErrors = 0;
        const int maxConsecutiveErrors = 3;

        while (attempts < maxAttempts)
        {
            string status = null;
            string errorMessage = null;

            ShopAPIService.Instance.CheckPurchaseStatus(
                txHash,
                s => status = s,
                e => errorMessage = e
            );

            float waitUntil = Time.time + 5f;
            while (status == null && errorMessage == null && Time.time < waitUntil)
                yield return null;

            if (status == null && errorMessage == null)
            {
                attempts++;
                yield return new WaitForSeconds(1f);
                continue;
            }

            if (!string.IsNullOrEmpty(errorMessage))
            {
                consecutiveErrors++;

                if (consecutiveErrors >= maxConsecutiveErrors)
                {
                    ShowTransactionStatus(
                        "Unable to verify transaction right now.\n\n" +
                        $"Backend error: {errorMessage}\n\n" +
                        "Ensure backend server and RPC are online, then retry or refresh the shop."
                    );
                    yield break;
                }

                yield return new WaitForSeconds(2f);
                attempts++;
                continue;
            }

            consecutiveErrors = 0;

            if (status == "CONFIRMED")
            {
                ShowTransactionStatus("Purchase confirmed!\n\nItem added to your inventory.");
                ownedItemIds.Add(pendingItemId);
                RebuildUI();
                if (!TryApplyPurchaseToBackpack(pendingItemId))
                    InventoryPreloader.RequestInventoryRefresh();
                yield break;
            }

            if (status == "FAILED")
            {
                ShowTransactionStatus("Transaction failed on-chain.\n\nYour ETH was not spent.");
                yield break;
            }

            yield return new WaitForSeconds(2f);
            attempts++;
        }

        ShowTransactionStatus("Verification timed out.\n\nPlease check your wallet and refresh the shop.");
    }

    #endregion

    private bool TryApplyPurchaseToBackpack(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return false;

        if (!itemLookup.TryGetValue(itemId, out var data) || data == null)
        {
            Debug.LogWarning($"ShopUIController: Purchased item '{itemId}' is missing from the Item Catalog.");
            return false;
        }

        BackpackController backpack = FindFirstObjectByType<BackpackController>();
        if (backpack == null)
            return false;

        if (!backpack.HasRoom)
        {
            Debug.LogWarning("[ShopUIController] Backpack is full; purchased item could not be added.");
            return false;
        }

        GameObject instance = InventoryPreloader.SpawnItemInstance(data);
        if (instance == null)
        {
            Debug.LogWarning($"[ShopUIController] Could not spawn purchased item '{itemId}'.");
            return false;
        }

        InventoryPreloader.EnsureItemReadyForBackpack(instance, itemId);

        if (!backpack.TryStoreItem(instance))
        {
            Destroy(instance);
            return false;
        }

        return true;
    }

    #region Wallet Events

    private void OnConnectWalletClicked()
    {
        if (WalletManager.Instance == null)
        {
            ShowTransactionStatus("Wallet manager is not available in this scene.");
            return;
        }

        if (WalletManager.Instance.IsConnected)
        {
            WalletManager.Instance.DisconnectWallet();
            ShowTransactionStatus("Wallet disconnected.");
            return;
        }

        ShowWalletConnectLoading("Connecting wallet...");
        ShowTransactionStatus("Starting wallet connection...\n\nIf nothing opens, check that you are logged in first.");
        WalletManager.Instance.ConnectWallet();
    }

    private void OnWalletConnected(string address)
    {
        var wasConnecting = isWalletConnecting;
        HideWalletConnectLoading();
        if (wasConnecting)
        {
            QueueTransactionStatus("Wallet connected successfully.");
        }
        UpdateWalletStatus();
        RefreshShop();
        RefreshWalletBalance();
    }

    private void OnWalletDisconnected()
    {
        HideWalletConnectLoading();
        UpdateWalletStatus();
        RebuildUI();
        UpdateWalletBalanceTextDisconnected();
    }

    private void OnWalletActionError(string error)
    {
        var wasConnecting = isWalletConnecting;
        HideWalletConnectLoading();
        if (wasConnecting)
        {
            ShowTransactionStatus($"Wallet connection failed:\n\n{error}");
        }
        else
        {
            ShowTransactionStatus($"Wallet error:\n\n{error}");
        }
    }

    private void OnBackClicked()
    {
        if (!string.IsNullOrWhiteSpace(backSceneName) && Application.CanStreamedLevelBeLoaded(backSceneName))
        {
            SceneManager.LoadScene(backSceneName);
            return;
        }

        Debug.LogError($"ShopUIController: Unable to load back scene '{backSceneName}'. Check Build Settings.");
    }

    #endregion

    #region UI Helpers

    private void ShowLoading(string message)
    {
        if (loadingOverlay != null)
            loadingOverlay.SetActive(true);
        if (loadingText != null)
            loadingText.text = message;
    }

    private void HideLoading()
    {
        if (loadingOverlay != null)
            loadingOverlay.SetActive(false);
    }

    private void ShowTransactionStatus(string message)
    {
        if (isLoading && loadingOverlay != null && transactionPanel == loadingOverlay)
        {
            QueueTransactionStatus(message);
            return;
        }

        pendingTransactionMessage = null;
        if (transactionPanel != null)
            transactionPanel.SetActive(true);
        if (transactionStatusText != null)
            transactionStatusText.text = message;
    }

    private void RefreshWalletBalance()
    {
        if (walletBalanceText == null)
            return;

        if (WalletManager.Instance?.IsConnected != true)
        {
            UpdateWalletBalanceTextDisconnected();
            return;
        }

        walletBalanceText.text = "Balance: fetching...";

        ShopAPIService.Instance.GetWalletBalance(
            data =>
            {
                walletBalanceText.text = $"Balance: {data.balanceEth} SepoliaETH";
            },
            error =>
            {
                walletBalanceText.text = "Balance: unavailable";
                Debug.LogWarning($"Failed to fetch wallet balance: {error}");
            });
    }

    private void UpdateWalletBalanceTextDisconnected()
    {
        if (walletBalanceText != null)
            walletBalanceText.text = "No wallet connected";
    }

    private Sprite GetIconSprite(string itemId)
    {
        if (itemIcons == null || string.IsNullOrWhiteSpace(itemId))
            return null;

        foreach (var mapping in itemIcons)
        {
            if (string.Equals(mapping.itemId, itemId, StringComparison.OrdinalIgnoreCase))
                return mapping.sprite;
        }

        return null;
    }

    private void QueueTransactionStatus(string message)
    {
        pendingTransactionMessage = message;
    }

    private void FlushPendingTransactionStatus()
    {
        if (string.IsNullOrEmpty(pendingTransactionMessage))
            return;

        var message = pendingTransactionMessage;
        pendingTransactionMessage = null;
        ShowTransactionStatus(message);
    }

    private void ShowWalletConnectLoading(string message)
    {
        isWalletConnecting = true;

        if (walletConnectOverlay != null)
        {
            walletConnectOverlay.SetActive(true);
            if (walletConnectText != null)
                walletConnectText.text = message;
            return;
        }

        walletConnectUsesLoadingOverlay = true;
        ShowLoading(message);
    }

    private void HideWalletConnectLoading()
    {
        if (!isWalletConnecting)
            return;

        isWalletConnecting = false;

        if (walletConnectOverlay != null)
        {
            walletConnectOverlay.SetActive(false);
        }
        else if (walletConnectUsesLoadingOverlay && !isLoading)
        {
            HideLoading();
        }

        walletConnectUsesLoadingOverlay = false;
    }

    #endregion
}
