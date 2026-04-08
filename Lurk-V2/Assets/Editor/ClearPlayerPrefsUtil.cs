using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Utility to clear PlayerPrefs (login state, settings, etc.)
/// Use from Unity menu: Tools → Clear PlayerPrefs
/// </summary>
public class ClearPlayerPrefsUtil : MonoBehaviour
{
#if UNITY_EDITOR
    [MenuItem("Tools/Clear All PlayerPrefs")]
    public static void ClearAllPlayerPrefs()
    {
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
        Debug.Log("[UTIL] All PlayerPrefs cleared! Login state reset.");
    }

    [MenuItem("Tools/Clear Login State Only")]
    public static void ClearLoginState()
    {
        PlayerPrefs.DeleteKey("Auth_LoggedIn");
        PlayerPrefs.DeleteKey("Auth_CurrentUser");
        PlayerPrefs.Save();
        Debug.Log("[UTIL] Login state cleared!");
    }
#endif
}
