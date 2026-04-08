using UnityEngine;
using UnityEngine.SceneManagement;

public class AuthBootstrap : MonoBehaviour
{
    [SerializeField] private string loginSceneName = "LoginScene";
    [SerializeField] private string startSceneName = "StartScene";

    private void Awake()
    {
        var auth = AuthService.Instance;
        if (auth != null && auth.IsLoggedIn)
        {
            SceneManager.LoadScene(startSceneName);
        }
        else
        {
            SceneManager.LoadScene(loginSceneName);
        }
    }
}
