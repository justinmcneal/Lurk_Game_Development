using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

public class ShopAPIService : MonoBehaviour
{
    private static ShopAPIService _instance;
    public static ShopAPIService Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("ShopAPIService");
                _instance = go.AddComponent<ShopAPIService>();
                DontDestroyOnLoad(go);
            }
            return _instance;
        }
    }

    private string baseUrl => AuthService.Instance?.BaseUrl ?? "http://localhost:3000/api";

    [Serializable]
    public class WalletBalanceData
    {
        public string address;
        public string balanceWei;
        public string balanceEth;
    }

    [Serializable]
    private class WalletBalanceResponse
    {
        public bool success;
        public string error;
        public WalletBalanceData data;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    #region Shop Items

    public void GetShopItems(Action<List<ShopItemResponse>> onSuccess, Action<string> onError)
    {
        StartCoroutine(GetShopItemsCoroutine(onSuccess, onError));
    }

    private IEnumerator GetShopItemsCoroutine(
        Action<List<ShopItemResponse>> onSuccess,
        Action<string> onError)
    {
        using var request = UnityWebRequest.Get($"{baseUrl}/shop/items");
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(request.error);
            yield break;
        }

        try
        {
            var response = JsonUtility.FromJson<ShopItemsResponse>(request.downloadHandler.text);
            if (response.success)
                onSuccess?.Invoke(response.data);
            else
                onError?.Invoke("Failed to fetch shop items");
        }
        catch (Exception e)
        {
            onError?.Invoke(e.Message);
        }
    }

    #endregion

    #region Inventory

    public void GetInventory(Action<List<InventoryItem>> onSuccess, Action<string> onError)
    {
        StartCoroutine(GetInventoryCoroutine(onSuccess, onError));
    }

    private IEnumerator GetInventoryCoroutine(
        Action<List<InventoryItem>> onSuccess,
        Action<string> onError)
    {
        using var request = UnityWebRequest.Get($"{baseUrl}/inventory");
        AddAuthHeader(request);
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(request.error);
            yield break;
        }

        try
        {
            var response = JsonUtility.FromJson<InventoryResponse>(request.downloadHandler.text);
            if (response.success)
                onSuccess?.Invoke(response.data);
            else
                onError?.Invoke("Failed to fetch inventory");
        }
        catch (Exception e)
        {
            onError?.Invoke(e.Message);
        }
    }

    public void GetOwnedItemIds(Action<List<string>> onSuccess, Action<string> onError)
    {
        StartCoroutine(GetOwnedItemIdsCoroutine(onSuccess, onError));
    }

    private IEnumerator GetOwnedItemIdsCoroutine(
        Action<List<string>> onSuccess,
        Action<string> onError)
    {
        using var request = UnityWebRequest.Get($"{baseUrl}/inventory/owned");
        AddAuthHeader(request);
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(request.error);
            yield break;
        }

        try
        {
            var response = JsonUtility.FromJson<OwnedItemsResponse>(request.downloadHandler.text);
            if (response.success)
                onSuccess?.Invoke(response.data);
            else
                onError?.Invoke("Failed to fetch owned items");
        }
        catch (Exception e)
        {
            onError?.Invoke(e.Message);
        }
    }

    #endregion

    #region Purchases

    public void SubmitPurchase(
        string itemId, 
        string txHash, 
        string walletAddress,
        Action<PurchaseData> onSuccess, 
        Action<string> onError)
    {
        StartCoroutine(SubmitPurchaseCoroutine(itemId, txHash, walletAddress, onSuccess, onError));
    }

    private IEnumerator SubmitPurchaseCoroutine(
        string itemId,
        string txHash,
        string walletAddress,
        Action<PurchaseData> onSuccess,
        Action<string> onError)
    {
        var requestBody = new PurchaseRequest
        {
            itemId = itemId,
            txHash = txHash,
            walletAddress = walletAddress
        };

        var json = JsonUtility.ToJson(requestBody);
        using var request = new UnityWebRequest($"{baseUrl}/shop/purchase", "POST");
        request.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        AddAuthHeader(request);

        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(request.error);
            yield break;
        }

        try
        {
            var response = JsonUtility.FromJson<PurchaseResponse>(request.downloadHandler.text);
            if (response.success)
                onSuccess?.Invoke(response.data);
            else
                onError?.Invoke(response.error ?? "Purchase failed");
        }
        catch (Exception e)
        {
            onError?.Invoke(e.Message);
        }
    }

    public void CheckPurchaseStatus(
        string txHash,
        Action<string> onSuccess,
        Action<string> onError)
    {
        StartCoroutine(CheckPurchaseStatusCoroutine(txHash, onSuccess, onError));
    }

    public void GetWalletBalance(
        Action<WalletBalanceData> onSuccess,
        Action<string> onError)
    {
        StartCoroutine(GetWalletBalanceCoroutine(onSuccess, onError));
    }

    private IEnumerator CheckPurchaseStatusCoroutine(
        string txHash,
        Action<string> onSuccess,
        Action<string> onError)
    {
        using var request = UnityWebRequest.Get($"{baseUrl}/shop/purchase/{UnityWebRequest.EscapeURL(txHash)}");
        AddAuthHeader(request);
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(request.error);
            yield break;
        }

        try
        {
            var response = JsonUtility.FromJson<PurchaseStatusResponse>(request.downloadHandler.text);
            if (response == null)
            {
                onError?.Invoke("Invalid status response.");
                yield break;
            }

            if (!response.success)
            {
                onError?.Invoke(response.error ?? "Failed to get purchase status");
                yield break;
            }

            if (string.IsNullOrEmpty(response.data?.status))
            {
                onError?.Invoke("Purchase status missing in response.");
                yield break;
            }

            onSuccess?.Invoke(response.data.status);
        }
        catch (Exception e)
        {
            onError?.Invoke(e.Message);
        }
    }

    private IEnumerator GetWalletBalanceCoroutine(
        Action<WalletBalanceData> onSuccess,
        Action<string> onError)
    {
        using var request = UnityWebRequest.Get($"{baseUrl}/wallet/balance");
        AddAuthHeader(request);
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(request.error);
            yield break;
        }

        try
        {
            var response = JsonUtility.FromJson<WalletBalanceResponse>(request.downloadHandler.text);
            if (response == null || !response.success || response.data == null)
            {
                onError?.Invoke(response?.error ?? "Failed to fetch wallet balance");
                yield break;
            }

            onSuccess?.Invoke(response.data);
        }
        catch (Exception e)
        {
            onError?.Invoke(e.Message);
        }
    }

    #endregion

    #region Helpers

    private void AddAuthHeader(UnityWebRequest request)
    {
        var token = AuthService.Instance?.AccessToken;
        if (!string.IsNullOrEmpty(token))
        {
            request.SetRequestHeader("Authorization", $"Bearer {token}");
        }
    }

    #endregion
}
