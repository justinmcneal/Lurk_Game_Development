using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public class WalletManager : MonoBehaviour
{
    public static WalletManager Instance { get; private set; }

    [Header("MetaMask Config")]
#if UNITY_ANDROID || UNITY_IOS
    [SerializeField] private string walletConnectDeepLink = "https://metamask.app.link/wc";
#endif

    [Header("Desktop Wallet Bridge")]
    [SerializeField] private bool enableDesktopWalletBridge = true;
    [SerializeField] private float desktopSessionPollIntervalSeconds = 2f;
    [SerializeField] private float desktopSessionTimeoutSeconds = 180f;

    public string ConnectedAddress { get; private set; }
    public bool IsConnected => !string.IsNullOrEmpty(ConnectedAddress);

    public event Action<string> OnWalletConnected;
    public event Action OnWalletDisconnected;
    public event Action<string> OnTransactionError;

    private string currentNonce;
    private string baseUrl => AuthService.Instance?.BaseUrl ?? "http://localhost:3000/api";
    private Action<string> pendingTxCallback;
    private Action<string> pendingTxErrorCallback;
    private bool isDesktopSessionActive;
    private Coroutine desktopSessionCoroutine;
    private bool cancelDesktopSessionRequested;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        SetWalletManagerGameObjectWebGL(gameObject.name);
#endif
        LoadLinkedWallet();
    }

    #region Wallet Connection

    public void ConnectWallet()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        ConnectWalletWebGL();
#elif UNITY_ANDROID || UNITY_IOS
        Application.OpenURL(walletConnectDeepLink);
#else
        if (!enableDesktopWalletBridge)
        {
            OnTransactionError?.Invoke("Desktop wallet bridge is disabled in WalletManager.");
            return;
        }

        if (AuthService.Instance == null || !AuthService.Instance.IsLoggedIn)
        {
            OnTransactionError?.Invoke("You must be logged in before linking a wallet.");
            return;
        }

        if (isDesktopSessionActive)
        {
            OnTransactionError?.Invoke("A wallet action is already in progress.");
            return;
        }

        cancelDesktopSessionRequested = false;
        desktopSessionCoroutine = StartCoroutine(StartDesktopConnectSessionCoroutine());
#endif
    }

    public void DisconnectWallet()
    {
        CancelDesktopSession();
        ConnectedAddress = null;
        PlayerPrefs.DeleteKey("linked_wallet");
        PlayerPrefs.Save();
        OnWalletDisconnected?.Invoke();
        StartCoroutine(UnlinkWalletCoroutine());
    }

    #endregion

#if UNITY_WEBGL
    [System.Runtime.InteropServices.DllImport("__Internal")]
    private static extern void SetWalletManagerGameObjectWebGL(string gameObjectName);

    [System.Runtime.InteropServices.DllImport("__Internal")]
    private static extern void ConnectWalletWebGL();

    [System.Runtime.InteropServices.DllImport("__Internal")]
    private static extern void SignMessageWebGL(string message);

    [System.Runtime.InteropServices.DllImport("__Internal")]
    private static extern void SendTransactionWebGL(string to, string valueWei, string data);

    // Called from wallet.jslib with the connected address
    public void OnWalletConnectedFromJS(string address)
    {
        if (string.IsNullOrEmpty(address))
        {
            OnTransactionError?.Invoke("No wallet address returned.");
            return;
        }

        ConnectedAddress = address;
        StartCoroutine(GetNonceAndSign(address));
    }

    // Called from wallet.jslib with a signature string
    public void OnSignatureReceived(string signature)
    {
        if (string.IsNullOrEmpty(ConnectedAddress))
        {
            OnTransactionError?.Invoke("Wallet address missing before signature.");
            return;
        }

        if (string.IsNullOrEmpty(signature))
        {
            OnWalletConnected?.Invoke(ConnectedAddress);
            return;
        }

        StartCoroutine(LinkWalletCoroutine(ConnectedAddress, signature, currentNonce));
    }

    // Called from wallet.jslib when a tx hash is available
    public void OnTransactionSentFromJS(string txHash)
    {
        if (string.IsNullOrEmpty(txHash))
        {
            var message = "Transaction hash not returned by wallet.";
            OnTransactionError?.Invoke(message);
            pendingTxErrorCallback?.Invoke(message);
        }
        else
        {
            pendingTxCallback?.Invoke(txHash);
        }

        pendingTxCallback = null;
        pendingTxErrorCallback = null;
    }

    // Called from wallet.jslib when tx fails
    public void OnTransactionErrorFromJS(string error)
    {
        var message = string.IsNullOrEmpty(error) ? "Transaction failed." : error;
        OnTransactionError?.Invoke(message);
        pendingTxErrorCallback?.Invoke(message);
        pendingTxCallback = null;
        pendingTxErrorCallback = null;
    }
#endif

    #region Wallet Linking (Backend)

    private IEnumerator GetNonceAndSign(string address)
    {
        using var request = UnityWebRequest.Get($"{baseUrl}/wallet/nonce/{address}");
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError("Failed to get nonce: " + request.error);
            OnWalletConnected?.Invoke(address);
            yield break;
        }

        var response = JsonUtility.FromJson<WalletNonceResponse>(request.downloadHandler.text);
        if (response.success)
        {
            currentNonce = response.data.nonce;
#if UNITY_WEBGL && !UNITY_EDITOR
            SignMessageWebGL(response.data.message);
#else
            // Non-WebGL linking uses desktop bridge flow and does not call this path.
            OnWalletConnected?.Invoke(address);
#endif
            yield break;
        }

        OnWalletConnected?.Invoke(address);
    }

    private IEnumerator LinkWalletCoroutine(string address, string signature, string nonce)
    {
        var requestBody = new WalletLinkRequest
        {
            address = address,
            signature = signature,
            nonce = nonce
        };

        var json = JsonUtility.ToJson(requestBody);
        using var request = new UnityWebRequest($"{baseUrl}/wallet/link", "POST");
        request.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");

        var token = AuthService.Instance?.AccessToken;
        if (!string.IsNullOrEmpty(token))
            request.SetRequestHeader("Authorization", $"Bearer {token}");

        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            Debug.Log($"Wallet linked to backend: {address}");
            PlayerPrefs.SetString("linked_wallet", address);
            PlayerPrefs.Save();
            OnWalletConnected?.Invoke(address);
        }
        else
        {
            Debug.LogWarning("Failed to link wallet to backend: " + request.error);
            OnWalletConnected?.Invoke(address);
        }
    }

    #endregion

    #region Transactions

    public void SendETH(string toAddress, string amountWei, Action<string> onTxHash, Action<string> onError)
    {
        if (!IsConnected)
        {
            onError?.Invoke("Wallet not connected");
            return;
        }

        pendingTxCallback = onTxHash;
        pendingTxErrorCallback = onError;

#if UNITY_WEBGL && !UNITY_EDITOR
        SendTransactionWebGL(toAddress, amountWei, "");
#else
        if (!enableDesktopWalletBridge)
        {
            FailPendingTransaction("Desktop wallet bridge is disabled in WalletManager.");
            return;
        }

        if (AuthService.Instance == null || !AuthService.Instance.IsLoggedIn)
        {
            FailPendingTransaction("You must be logged in before sending a blockchain transaction.");
            return;
        }

        if (isDesktopSessionActive)
        {
            FailPendingTransaction("Another wallet action is already in progress.");
            return;
        }

        cancelDesktopSessionRequested = false;
        desktopSessionCoroutine = StartCoroutine(StartDesktopTxSessionCoroutine(toAddress, amountWei));
#endif
    }

    #endregion

    #region Helpers

    private void LoadLinkedWallet()
    {
        var savedAddress = PlayerPrefs.GetString("linked_wallet", "");
        if (!string.IsNullOrEmpty(savedAddress))
        {
            StartCoroutine(VerifyLinkedWalletCoroutine(savedAddress));
        }
    }

    private IEnumerator VerifyLinkedWalletCoroutine(string address)
    {
        using var request = UnityWebRequest.Get($"{baseUrl}/wallet");
        var token = AuthService.Instance?.AccessToken;
        if (!string.IsNullOrEmpty(token))
            request.SetRequestHeader("Authorization", $"Bearer {token}");

        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            var response = JsonUtility.FromJson<WalletResponse>(request.downloadHandler.text);
            if (response.success && response.data?.address == address.ToLower())
            {
                ConnectedAddress = address;
                OnWalletConnected?.Invoke(address);
            }
            else
            {
                PlayerPrefs.DeleteKey("linked_wallet");
            }
        }
    }

    private IEnumerator UnlinkWalletCoroutine()
    {
        if (AuthService.Instance == null || !AuthService.Instance.IsLoggedIn)
        {
            yield break;
        }

        using var request = UnityWebRequest.Delete($"{baseUrl}/wallet");
        AddAuthHeader(request);
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"Failed to unlink wallet: {request.error}");
        }
    }

    #endregion

#if !UNITY_WEBGL || UNITY_EDITOR
    [Serializable]
    private class DesktopTxSessionRequest
    {
        public string to;
        public string valueWei;
    }

    private IEnumerator StartDesktopConnectSessionCoroutine()
    {
        using var request = new UnityWebRequest($"{baseUrl}/wallet/desktop/connect-session", "POST");
        request.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes("{}"));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        AddAuthHeader(request);

        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            OnTransactionError?.Invoke($"Failed to start desktop wallet session: {request.error}");
            yield break;
        }

        DesktopSessionCreateResponse response;
        try
        {
            response = JsonUtility.FromJson<DesktopSessionCreateResponse>(request.downloadHandler.text);
        }
        catch (Exception ex)
        {
            OnTransactionError?.Invoke($"Invalid desktop connect response: {ex.Message}");
            yield break;
        }

        if (response == null || !response.success || response.data == null)
        {
            OnTransactionError?.Invoke(response?.error ?? "Failed to create desktop connect session.");
            yield break;
        }

        if (string.IsNullOrEmpty(response.data.launchUrl))
        {
            OnTransactionError?.Invoke("Desktop connect session did not return a launch URL.");
            yield break;
        }

        Application.OpenURL(response.data.launchUrl);

        yield return PollDesktopSessionCoroutine(
            response.data.sessionId,
            OnDesktopConnectCompleted,
            error => OnTransactionError?.Invoke(error)
        );
        desktopSessionCoroutine = null;
    }

    private IEnumerator StartDesktopTxSessionCoroutine(string toAddress, string amountWei)
    {
        var payload = new DesktopTxSessionRequest
        {
            to = toAddress,
            valueWei = amountWei
        };

        var body = JsonUtility.ToJson(payload);
        using var request = new UnityWebRequest($"{baseUrl}/wallet/desktop/tx-session", "POST");
        request.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(body));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        AddAuthHeader(request);

        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            FailPendingTransaction($"Failed to start desktop transaction session: {request.error}");
            yield break;
        }

        DesktopSessionCreateResponse response;
        try
        {
            response = JsonUtility.FromJson<DesktopSessionCreateResponse>(request.downloadHandler.text);
        }
        catch (Exception ex)
        {
            FailPendingTransaction($"Invalid desktop tx response: {ex.Message}");
            yield break;
        }

        if (response == null || !response.success || response.data == null)
        {
            FailPendingTransaction(response?.error ?? "Failed to create desktop tx session.");
            yield break;
        }

        if (string.IsNullOrEmpty(response.data.launchUrl))
        {
            FailPendingTransaction("Desktop tx session did not return a launch URL.");
            yield break;
        }

        Application.OpenURL(response.data.launchUrl);

        yield return PollDesktopSessionCoroutine(
            response.data.sessionId,
            OnDesktopTxCompleted,
            FailPendingTransaction
        );
        desktopSessionCoroutine = null;
    }

    private IEnumerator PollDesktopSessionCoroutine(
        string sessionId,
        Action<DesktopSessionStatusData> onCompleted,
        Action<string> onError)
    {
        if (string.IsNullOrEmpty(sessionId))
        {
            onError?.Invoke("Desktop wallet session ID is missing.");
            yield break;
        }

        isDesktopSessionActive = true;
        var timeoutAt = Time.time + Mathf.Max(30f, desktopSessionTimeoutSeconds);

        while (Time.time < timeoutAt)
        {
            if (cancelDesktopSessionRequested)
            {
                isDesktopSessionActive = false;
                yield break;
            }

            using var request = UnityWebRequest.Get($"{baseUrl}/wallet/desktop/session/{sessionId}");
            AddAuthHeader(request);
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                isDesktopSessionActive = false;
                onError?.Invoke($"Failed to poll wallet session: {request.error}");
                yield break;
            }

            DesktopSessionStatusResponse response;
            try
            {
                response = JsonUtility.FromJson<DesktopSessionStatusResponse>(request.downloadHandler.text);
            }
            catch (Exception ex)
            {
                isDesktopSessionActive = false;
                onError?.Invoke($"Invalid wallet session status response: {ex.Message}");
                yield break;
            }

            if (response == null || !response.success || response.data == null)
            {
                isDesktopSessionActive = false;
                onError?.Invoke(response?.error ?? "Failed to read wallet session status.");
                yield break;
            }

            var status = response.data.status ?? string.Empty;
            if (status.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase))
            {
                isDesktopSessionActive = false;
                onCompleted?.Invoke(response.data);
                yield break;
            }

            if (status.Equals("FAILED", StringComparison.OrdinalIgnoreCase) ||
                status.Equals("EXPIRED", StringComparison.OrdinalIgnoreCase))
            {
                isDesktopSessionActive = false;
                onError?.Invoke(response.data.error ?? $"Desktop wallet session {status.ToLowerInvariant()}.");
                yield break;
            }

            yield return new WaitForSeconds(Mathf.Max(0.5f, desktopSessionPollIntervalSeconds));
        }

        isDesktopSessionActive = false;
        onError?.Invoke("Desktop wallet session timed out.");
    }

    private void OnDesktopConnectCompleted(DesktopSessionStatusData sessionData)
    {
        var address = sessionData?.walletAddress;
        if (string.IsNullOrEmpty(address))
        {
            OnTransactionError?.Invoke("Desktop connect session completed without a wallet address.");
            return;
        }

        ConnectedAddress = address;
        PlayerPrefs.SetString("linked_wallet", address);
        PlayerPrefs.Save();
        OnWalletConnected?.Invoke(address);
    }

    private void OnDesktopTxCompleted(DesktopSessionStatusData sessionData)
    {
        var txHash = sessionData?.txHash;
        if (string.IsNullOrEmpty(txHash))
        {
            FailPendingTransaction("Desktop tx session completed without a transaction hash.");
            return;
        }

        if (!string.IsNullOrEmpty(sessionData.walletAddress))
        {
            var incomingAddress = sessionData.walletAddress;
            var wasDifferent = !string.Equals(
                ConnectedAddress,
                incomingAddress,
                StringComparison.OrdinalIgnoreCase
            );

            ConnectedAddress = incomingAddress;
            PlayerPrefs.SetString("linked_wallet", incomingAddress);
            PlayerPrefs.Save();

            if (wasDifferent)
                OnWalletConnected?.Invoke(incomingAddress);
        }

        pendingTxCallback?.Invoke(txHash);
        pendingTxCallback = null;
        pendingTxErrorCallback = null;
    }
#endif

    private void AddAuthHeader(UnityWebRequest request)
    {
        var token = AuthService.Instance?.AccessToken;
        if (!string.IsNullOrEmpty(token))
        {
            request.SetRequestHeader("Authorization", $"Bearer {token}");
        }
    }

    private void CancelDesktopSession()
    {
        cancelDesktopSessionRequested = true;

        if (desktopSessionCoroutine != null)
        {
            StopCoroutine(desktopSessionCoroutine);
            desktopSessionCoroutine = null;
        }

        isDesktopSessionActive = false;
        pendingTxCallback = null;
        pendingTxErrorCallback = null;
    }

    private void FailPendingTransaction(string message)
    {
        OnTransactionError?.Invoke(message);
        pendingTxErrorCallback?.Invoke(message);
        pendingTxCallback = null;
        pendingTxErrorCallback = null;
    }
}
