using UnityEngine;

/// <summary>
/// OFFLINE FALLBACK: Simple local auth using PlayerPrefs.
/// This is now only used as a fallback when the backend server is unavailable.
/// Primary authentication is handled by AuthService.cs which connects to the Node.js backend.
/// </summary>
public static class AuthManager
{
    private const string LOGGED_IN_KEY = "Auth_LoggedIn";
    private const string CURRENT_USER_KEY = "Auth_CurrentUser";

    /// <summary>
    /// Attempt to sign up a new user. Returns error message or null on success.
    /// </summary>
    public static string SignUp(string username, string password)
    {
        // Validation
        if (string.IsNullOrWhiteSpace(username))
            return "Username cannot be empty.";

        if (username.Length < 3)
            return "Username must be at least 3 characters.";

        if (string.IsNullOrWhiteSpace(password))
            return "Password cannot be empty.";

        if (password.Length < 4)
            return "Password must be at least 4 characters.";

        // Check if user already exists
        string key = "Auth_User_" + username.ToLower();
        if (PlayerPrefs.HasKey(key))
            return "Username already taken.";

        // Store user (hash the password)
        string hash = Hash(password);
        PlayerPrefs.SetString(key, hash);
        PlayerPrefs.Save();

        // Auto-login after signup
        SetLoggedIn(username);

        Debug.Log($"[AUTH] Signed up: {username}");
        return null; // success
    }

    /// <summary>
    /// Attempt to log in. Returns error message or null on success.
    /// </summary>
    public static string Login(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username))
            return "Username cannot be empty.";

        if (string.IsNullOrWhiteSpace(password))
            return "Password cannot be empty.";

        string key = "Auth_User_" + username.ToLower();
        if (!PlayerPrefs.HasKey(key))
            return "User not found.";

        string storedHash = PlayerPrefs.GetString(key);
        string inputHash = Hash(password);

        if (storedHash != inputHash)
            return "Incorrect password.";

        SetLoggedIn(username);
        Debug.Log($"[AUTH] Logged in: {username}");
        return null; // success
    }

    public static void Logout()
    {
        PlayerPrefs.DeleteKey(LOGGED_IN_KEY);
        PlayerPrefs.DeleteKey(CURRENT_USER_KEY);
        PlayerPrefs.Save();
    }

    public static bool IsLoggedIn => PlayerPrefs.GetInt(LOGGED_IN_KEY, 0) == 1;
    public static string CurrentUser => PlayerPrefs.GetString(CURRENT_USER_KEY, "");

    private static void SetLoggedIn(string username)
    {
        PlayerPrefs.SetInt(LOGGED_IN_KEY, 1);
        PlayerPrefs.SetString(CURRENT_USER_KEY, username);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Simple hash (not cryptographically secure - fine for local mock).
    /// Replace with proper hashing when you add a real backend.
    /// </summary>
    private static string Hash(string input)
    {
        int hash = 0;
        foreach (char c in input)
        {
            hash = hash * 31 + c;
        }
        return hash.ToString("X8");
    }
}
