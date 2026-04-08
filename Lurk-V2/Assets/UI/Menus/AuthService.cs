using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Authentication service that communicates with the Node.js backend.
/// Handles login, register, logout, and automatic token refresh.
/// Singleton pattern - persists across scenes.
/// </summary>
public class AuthService : MonoBehaviour
{
    #region Singleton
    
    private static AuthService _instance;
    public static AuthService Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("AuthService");
                _instance = go.AddComponent<AuthService>();
                DontDestroyOnLoad(go);
            }
            return _instance;
        }
    }
    
    #endregion
    
    #region Configuration
    
    [Header("Backend Configuration")]
    [SerializeField] private string baseUrl = "http://localhost:3000/api";
    
    public string BaseUrl => baseUrl;
    
    [Header("Token Settings")]
    [SerializeField] private float tokenRefreshBufferSeconds = 60f; // Refresh 1 min before expiry
    
    #endregion
    
    #region State
    
    public string AccessToken { get; private set; }
    public string RefreshToken { get; private set; }
    public UserData CurrentUser { get; private set; }
    public bool IsLoggedIn => !string.IsNullOrEmpty(AccessToken) && CurrentUser != null;
    public DateTime? TokenExpiresAt { get; private set; }
    
    private Coroutine _autoRefreshCoroutine;
    
    #endregion
    
    #region Events
    
    public event Action OnLoginSuccess;
    public event Action OnLogout;
    public event Action<string> OnAuthError;
    
    #endregion
    
    #region Constants
    
    private const string PREF_ACCESS_TOKEN = "Auth_AccessToken";
    private const string PREF_REFRESH_TOKEN = "Auth_RefreshToken";
    private const string PREF_TOKEN_EXPIRY = "Auth_TokenExpiry";
    private const string PREF_USER_DATA = "Auth_UserData";
    
    #endregion
    
    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        
        _instance = this;
        DontDestroyOnLoad(gameObject);
        
        // Try to restore session from PlayerPrefs
        LoadStoredSession();
    }
    
    private void OnDestroy()
    {
        if (_autoRefreshCoroutine != null)
        {
            StopCoroutine(_autoRefreshCoroutine);
        }
    }
    
    #region Public API
    
    /// <summary>
    /// Register a new user account.
    /// </summary>
    public void Register(string username, string password, string email, Action<bool, string> callback)
    {
        StartCoroutine(RegisterCoroutine(username, password, email, callback));
    }
    
    /// <summary>
    /// Login with username and password.
    /// </summary>
    public void Login(string username, string password, Action<bool, string> callback)
    {
        StartCoroutine(LoginCoroutine(username, password, callback));
    }
    
    /// <summary>
    /// Logout and revoke tokens.
    /// </summary>
    public void Logout(Action<bool> callback = null)
    {
        StartCoroutine(LogoutCoroutine(callback));
    }
    
    /// <summary>
    /// Get current user profile from server.
    /// </summary>
    public void GetCurrentUser(Action<UserData, string> callback)
    {
        StartCoroutine(GetMeCoroutine(callback));
    }
    
    /// <summary>
    /// Check session status on server.
    /// </summary>
    public void CheckSession(Action<SessionInfo, string> callback)
    {
        StartCoroutine(GetSessionCoroutine(callback));
    }
    
    /// <summary>
    /// Make an authenticated request with automatic 401 retry.
    /// </summary>
    public void AuthenticatedRequest(string endpoint, string method, string jsonBody, Action<string, string> callback)
    {
        StartCoroutine(AuthenticatedRequestCoroutine(endpoint, method, jsonBody, callback, false));
    }
    
    #endregion
    
    #region Coroutines
    
    private IEnumerator RegisterCoroutine(string username, string password, string email, Action<bool, string> callback)
    {
        var request = new RegisterRequest
        {
            username = username,
            password = password,
            email = string.IsNullOrWhiteSpace(email) ? string.Empty : email.Trim()
        };
        
        string json = JsonUtility.ToJson(request);
        
        using (var www = CreatePostRequest($"{baseUrl}/auth/register", json))
        {
            yield return www.SendWebRequest();
            
            if (www.result == UnityWebRequest.Result.Success)
            {
                var response = JsonUtility.FromJson<AuthResponse>(www.downloadHandler.text);
                
                if (response.success)
                {
                    HandleSuccessfulAuth(response);
                    callback?.Invoke(true, null);
                }
                else
                {
                    callback?.Invoke(false, response.error ?? "Registration failed");
                }
            }
            else
            {
                string error = ParseError(www);
                callback?.Invoke(false, error);
            }
        }
    }
    
    private IEnumerator LoginCoroutine(string username, string password, Action<bool, string> callback)
    {
        var request = new LoginRequest
        {
            username = username,
            password = password,
            deviceId = SystemInfo.deviceUniqueIdentifier
        };
        
        string json = JsonUtility.ToJson(request);
        
        using (var www = CreatePostRequest($"{baseUrl}/auth/login", json))
        {
            yield return www.SendWebRequest();
            
            if (www.result == UnityWebRequest.Result.Success)
            {
                var response = JsonUtility.FromJson<AuthResponse>(www.downloadHandler.text);
                
                if (response.success)
                {
                    HandleSuccessfulAuth(response);
                    callback?.Invoke(true, null);
                }
                else
                {
                    callback?.Invoke(false, response.error ?? "Login failed");
                }
            }
            else
            {
                string error = ParseError(www);
                callback?.Invoke(false, error);
            }
        }
    }
    
    private IEnumerator LogoutCoroutine(Action<bool> callback)
    {
        if (!string.IsNullOrEmpty(AccessToken) && !string.IsNullOrEmpty(RefreshToken))
        {
            var request = new LogoutRequest { refreshToken = RefreshToken };
            string json = JsonUtility.ToJson(request);
            
            using (var www = CreatePostRequest($"{baseUrl}/auth/logout", json, AccessToken))
            {
                yield return www.SendWebRequest();
                // Don't care about response - clear local state anyway
            }
        }
        
        ClearSession();
        callback?.Invoke(true);
    }
    
    private IEnumerator RefreshTokenCoroutine(Action<bool> callback)
    {
        if (string.IsNullOrEmpty(RefreshToken))
        {
            callback?.Invoke(false);
            yield break;
        }
        
        var request = new RefreshRequest { refreshToken = RefreshToken };
        string json = JsonUtility.ToJson(request);
        
        using (var www = CreatePostRequest($"{baseUrl}/auth/refresh", json))
        {
            yield return www.SendWebRequest();
            
            if (www.result == UnityWebRequest.Result.Success)
            {
                var response = JsonUtility.FromJson<AuthResponse>(www.downloadHandler.text);
                
                if (response.success)
                {
                    AccessToken = response.accessToken;
                    RefreshToken = response.refreshToken;
                    TokenExpiresAt = ParseExpiryDate(response.expiresAt);
                    
                    if (response.user != null)
                    {
                        CurrentUser = response.user;
                    }
                    
                    SaveSession();
                    callback?.Invoke(true);
                    Debug.Log("[AuthService] Token refreshed successfully");
                }
                else
                {
                    Debug.LogWarning($"[AuthService] Token refresh failed: {response.error}");
                    ClearSession();
                    callback?.Invoke(false);
                }
            }
            else
            {
                Debug.LogWarning($"[AuthService] Token refresh request failed: {www.error}");
                ClearSession();
                callback?.Invoke(false);
            }
        }
    }
    
    private IEnumerator GetMeCoroutine(Action<UserData, string> callback)
    {
        yield return AuthenticatedRequestCoroutine("/auth/me", "GET", null, (response, error) =>
        {
            if (error != null)
            {
                callback?.Invoke(null, error);
                return;
            }
            
            var meResponse = JsonUtility.FromJson<MeResponse>(response);
            if (meResponse.success && meResponse.user != null)
            {
                CurrentUser = meResponse.user;
                SaveSession();
                callback?.Invoke(meResponse.user, null);
            }
            else
            {
                callback?.Invoke(null, meResponse.error ?? "Failed to get user");
            }
        }, false);
    }
    
    private IEnumerator GetSessionCoroutine(Action<SessionInfo, string> callback)
    {
        yield return AuthenticatedRequestCoroutine("/auth/session", "GET", null, (response, error) =>
        {
            if (error != null)
            {
                callback?.Invoke(null, error);
                return;
            }
            
            var sessionResponse = JsonUtility.FromJson<SessionResponse>(response);
            if (sessionResponse.success)
            {
                var info = new SessionInfo
                {
                    isAuthenticated = sessionResponse.isAuthenticated,
                    user = sessionResponse.user,
                    expiresAt = sessionResponse.expiresAt
                };
                callback?.Invoke(info, null);
            }
            else
            {
                callback?.Invoke(null, sessionResponse.error ?? "Failed to get session");
            }
        }, false);
    }
    
    private IEnumerator AuthenticatedRequestCoroutine(string endpoint, string method, string jsonBody, Action<string, string> callback, bool isRetry)
    {
        if (string.IsNullOrEmpty(AccessToken))
        {
            callback?.Invoke(null, "Not authenticated");
            yield break;
        }
        
        string url = endpoint.StartsWith("http") ? endpoint : $"{baseUrl}{endpoint}";
        
        UnityWebRequest www;
        if (method == "GET")
        {
            www = UnityWebRequest.Get(url);
        }
        else
        {
            www = CreatePostRequest(url, jsonBody, AccessToken);
            www.method = method;
        }
        
        www.SetRequestHeader("Authorization", $"Bearer {AccessToken}");
        
        using (www)
        {
            yield return www.SendWebRequest();
            
            // Handle 401 - try refresh once
            if (www.responseCode == 401 && !isRetry)
            {
                Debug.Log("[AuthService] Got 401, attempting token refresh...");
                
                bool refreshed = false;
                yield return RefreshTokenCoroutine(success => refreshed = success);
                
                if (refreshed)
                {
                    // Retry the original request
                    yield return AuthenticatedRequestCoroutine(endpoint, method, jsonBody, callback, true);
                    yield break;
                }
                else
                {
                    callback?.Invoke(null, "Session expired. Please login again.");
                    OnAuthError?.Invoke("Session expired");
                    yield break;
                }
            }
            
            if (www.result == UnityWebRequest.Result.Success)
            {
                callback?.Invoke(www.downloadHandler.text, null);
            }
            else
            {
                string error = ParseError(www);
                callback?.Invoke(null, error);
            }
        }
    }
    
    private IEnumerator AutoRefreshCoroutine()
    {
        while (true)
        {
            if (TokenExpiresAt.HasValue && !string.IsNullOrEmpty(RefreshToken))
            {
                var timeUntilExpiry = TokenExpiresAt.Value - DateTime.UtcNow;
                
                if (timeUntilExpiry.TotalSeconds <= tokenRefreshBufferSeconds)
                {
                    Debug.Log("[AuthService] Token expiring soon, refreshing...");
                    yield return RefreshTokenCoroutine(_ => { });
                }
            }
            
            yield return new WaitForSeconds(30f); // Check every 30 seconds
        }
    }
    
    #endregion
    
    #region Helpers
    
    private UnityWebRequest CreatePostRequest(string url, string json, string authToken = null)
    {
        var www = new UnityWebRequest(url, "POST");
        
        if (!string.IsNullOrEmpty(json))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            www.uploadHandler = new UploadHandlerRaw(bodyRaw);
        }
        
        www.downloadHandler = new DownloadHandlerBuffer();
        www.SetRequestHeader("Content-Type", "application/json");
        
        if (!string.IsNullOrEmpty(authToken))
        {
            www.SetRequestHeader("Authorization", $"Bearer {authToken}");
        }
        
        return www;
    }
    
    private string ParseError(UnityWebRequest www)
    {
        if (www.downloadHandler != null && !string.IsNullOrEmpty(www.downloadHandler.text))
        {
            try
            {
                var errorResponse = JsonUtility.FromJson<ErrorResponse>(www.downloadHandler.text);
                if (!string.IsNullOrEmpty(errorResponse.error))
                {
                    return errorResponse.error;
                }
            }
            catch { }
        }
        
        if (www.result == UnityWebRequest.Result.ConnectionError)
        {
            return "Cannot connect to server. Check your internet connection.";
        }
        
        return www.error ?? "Unknown error occurred";
    }
    
    private void HandleSuccessfulAuth(AuthResponse response)
    {
        AccessToken = response.accessToken;
        RefreshToken = response.refreshToken;
        CurrentUser = response.user;
        TokenExpiresAt = ParseExpiryDate(response.expiresAt);
        
        SaveSession();
        StartAutoRefresh();
        
        OnLoginSuccess?.Invoke();
        Debug.Log($"[AuthService] Logged in as: {CurrentUser?.username}");
    }
    
    private DateTime? ParseExpiryDate(string isoDate)
    {
        if (string.IsNullOrEmpty(isoDate)) return null;
        
        if (DateTime.TryParse(isoDate, null, System.Globalization.DateTimeStyles.RoundtripKind, out var result))
        {
            return result.ToUniversalTime();
        }
        
        return null;
    }
    
    private void StartAutoRefresh()
    {
        if (_autoRefreshCoroutine != null)
        {
            StopCoroutine(_autoRefreshCoroutine);
        }
        _autoRefreshCoroutine = StartCoroutine(AutoRefreshCoroutine());
    }
    
    private void SaveSession()
    {
        PlayerPrefs.SetString(PREF_ACCESS_TOKEN, AccessToken ?? "");
        PlayerPrefs.SetString(PREF_REFRESH_TOKEN, RefreshToken ?? "");
        PlayerPrefs.SetString(PREF_TOKEN_EXPIRY, TokenExpiresAt?.ToString("o") ?? "");
        
        if (CurrentUser != null)
        {
            PlayerPrefs.SetString(PREF_USER_DATA, JsonUtility.ToJson(CurrentUser));
        }
        
        PlayerPrefs.Save();
    }
    
    private void LoadStoredSession()
    {
        AccessToken = PlayerPrefs.GetString(PREF_ACCESS_TOKEN, "");
        RefreshToken = PlayerPrefs.GetString(PREF_REFRESH_TOKEN, "");
        
        string expiryStr = PlayerPrefs.GetString(PREF_TOKEN_EXPIRY, "");
        if (!string.IsNullOrEmpty(expiryStr))
        {
            TokenExpiresAt = ParseExpiryDate(expiryStr);
        }
        
        string userJson = PlayerPrefs.GetString(PREF_USER_DATA, "");
        if (!string.IsNullOrEmpty(userJson))
        {
            try
            {
                CurrentUser = JsonUtility.FromJson<UserData>(userJson);
            }
            catch { }
        }
        
        // If we have a refresh token, start auto-refresh
        if (!string.IsNullOrEmpty(RefreshToken))
        {
            StartAutoRefresh();
            Debug.Log($"[AuthService] Session restored for: {CurrentUser?.username}");
        }
    }
    
    private void ClearSession()
    {
        if (WalletManager.Instance != null)
        {
            WalletManager.Instance.DisconnectWallet();
        }

        AccessToken = null;
        RefreshToken = null;
        CurrentUser = null;
        TokenExpiresAt = null;
        
        if (_autoRefreshCoroutine != null)
        {
            StopCoroutine(_autoRefreshCoroutine);
            _autoRefreshCoroutine = null;
        }
        
        PlayerPrefs.DeleteKey(PREF_ACCESS_TOKEN);
        PlayerPrefs.DeleteKey(PREF_REFRESH_TOKEN);
        PlayerPrefs.DeleteKey(PREF_TOKEN_EXPIRY);
        PlayerPrefs.DeleteKey(PREF_USER_DATA);
        PlayerPrefs.Save();
        
        OnLogout?.Invoke();
        Debug.Log("[AuthService] Session cleared");
    }
    
    #endregion
}

#region Data Contracts

// These match the backend exactly

[Serializable]
public class RegisterRequest
{
    public string username;
    public string password;
    public string email;
    public string displayName;
}

[Serializable]
public class LoginRequest
{
    public string username;
    public string password;
    public string deviceId;
}

[Serializable]
public class RefreshRequest
{
    public string refreshToken;
}

[Serializable]
public class LogoutRequest
{
    public string refreshToken;
    public bool allDevices;
}

[Serializable]
public class AuthResponse
{
    public bool success;
    public string error;
    public UserData user;
    public string accessToken;
    public string refreshToken;
    public string expiresAt;
}

[Serializable]
public class MeResponse
{
    public bool success;
    public string error;
    public UserData user;
}

[Serializable]
public class SessionResponse
{
    public bool success;
    public string error;
    public bool isAuthenticated;
    public UserData user;
    public string expiresAt;
}

[Serializable]
public class ErrorResponse
{
    public bool success;
    public string error;
    public string code;
}

[Serializable]
public class UserData
{
    public string id;
    public string username;
    public string email;
    public string displayName;
    public string role;
    public string createdAt;
    public string lastLoginAt;
}

[Serializable]
public class SessionInfo
{
    public bool isAuthenticated;
    public UserData user;
    public string expiresAt;
}

#endregion
