using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using System.Collections;

/// <summary>
/// Login / Signup UI controller.
/// Two panels: Login and SignUp, toggleable.
/// Uses AuthService for backend authentication.
/// On success → loads StartScene.
/// </summary>
public class LoginUI : MonoBehaviour
{
    [Header("Login Panel")]
    [SerializeField] private GameObject loginPanel;
    [SerializeField] private TMP_InputField loginUsernameField;
    [SerializeField] private TMP_InputField loginPasswordField;
    [SerializeField] private Button loginButton;
    [SerializeField] private Button goToSignUpButton;
    [SerializeField] private Button forgotPasswordButton;

    [Header("Sign Up Panel")]
    [SerializeField] private GameObject signUpPanel;
    [SerializeField] private TMP_InputField signUpUsernameField;
    [SerializeField] private TMP_InputField signUpEmailField;
    [SerializeField] private TMP_InputField signUpPasswordField;
    [SerializeField] private TMP_InputField signUpConfirmPasswordField;
    [SerializeField] private Button signUpButton;
    [SerializeField] private Button goToLoginButton;
    [SerializeField] private Toggle acknowledgeToggle;

    [Header("Feedback")]
    [SerializeField] private TextMeshProUGUI errorText;
    [SerializeField] private TextMeshProUGUI loadingText;
    [SerializeField] private float errorDisplayTime = 3f;

    [Header("Scene")]
    [SerializeField] private string nextSceneName = "StartScene";

    [Header("Offline Mode")]
    [Tooltip("If true, falls back to local auth when server is unavailable")]
    [SerializeField] private bool allowOfflineMode = true;

    private Coroutine errorCoroutine;
    private bool isLoading = false;

    private void Start()
    {
        // Show cursor
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Hide loading indicator
        SetLoading(false);

        // If already logged in via AuthService, skip to next scene
        if (AuthService.Instance.IsLoggedIn)
        {
            Debug.Log("[LoginUI] Already logged in, loading next scene...");
            SceneManager.LoadScene(nextSceneName);
            return;
        }

        // Wire buttons
        loginButton?.onClick.AddListener(OnLoginClicked);
        signUpButton?.onClick.AddListener(OnSignUpClicked);
        goToSignUpButton?.onClick.AddListener(ShowSignUpPanel);
        goToLoginButton?.onClick.AddListener(ShowLoginPanel);
        acknowledgeToggle?.onValueChanged.AddListener(OnAcknowledgeToggleChanged);
        forgotPasswordButton?.onClick.AddListener(OnForgotPasswordClicked);

        // Start on login panel
        ShowLoginPanel();
        ClearError();
    }

    public void OnLoginClicked()
    {
        if (isLoading) return;

        string username = loginUsernameField?.text?.Trim();
        string password = loginPasswordField?.text;

        // Client-side validation
        if (string.IsNullOrWhiteSpace(username))
        {
            ShowError("Username is required.");
            return;
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            ShowError("Password is required.");
            return;
        }

        SetLoading(true);
        ClearError();

        AuthService.Instance.Login(username, password, (success, error) =>
        {
            SetLoading(false);

            if (success)
            {
                Debug.Log("[LoginUI] Login successful!");
                SceneManager.LoadScene(nextSceneName);
            }
            else
            {
                // Try offline mode if enabled and server unreachable
                if (allowOfflineMode && error != null && error.Contains("connect"))
                {
                    TryOfflineLogin(username, password);
                }
                else
                {
                    ShowError(error ?? "Login failed");
                }
            }
        });
    }

    public void OnSignUpClicked()
    {
        if (isLoading) return;

        string username = signUpUsernameField?.text?.Trim();
        string password = signUpPasswordField?.text;
        string confirmPassword = signUpConfirmPasswordField?.text;
        string email = signUpEmailField?.text?.Trim();

        // Client-side validation
        if (string.IsNullOrWhiteSpace(username))
        {
            ShowError("Username is required.");
            return;
        }

        if (username.Length < 3)
        {
            ShowError("Username must be at least 3 characters.");
            return;
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            ShowError("Password is required.");
            return;
        }

        if (password.Length < 6)
        {
            ShowError("Password must be at least 6 characters.");
            return;
        }

        if (password != confirmPassword)
        {
            ShowError("Passwords do not match.");
            return;
        }

        if (acknowledgeToggle != null && !acknowledgeToggle.isOn)
        {
            ShowError("You must acknowledge the risks before registering.");
            return;
        }

        SetLoading(true);
        ClearError();

        AuthService.Instance.Register(username, password, email, (success, error) =>
        {
            SetLoading(false);

            if (success)
            {
                Debug.Log("[LoginUI] Registration successful!");
                SceneManager.LoadScene(nextSceneName);
            }
            else
            {
                // Try offline mode if enabled and server unreachable
                if (allowOfflineMode && error != null && error.Contains("connect"))
                {
                    TryOfflineSignUp(username, password);
                }
                else
                {
                    ShowError(error ?? "Registration failed");
                }
            }
        });
    }

    private void OnForgotPasswordClicked()
    {
        ShowError("Feature coming soon!");
    }

    public void OnQuitClicked()
    {
        Debug.Log("[LoginUI] Quitting Game");
        Application.Quit();
    }

    private void TryOfflineLogin(string username, string password)
    {
        Debug.LogWarning("[LoginUI] Server unavailable, trying offline mode...");
        string error = AuthManager.Login(username, password);

        if (error != null)
        {
            ShowError($"Offline: {error}");
        }
        else
        {
            ShowError("Playing in offline mode (no server connection)");
            StartCoroutine(LoadSceneAfterDelay(1.5f));
        }
    }

    private void TryOfflineSignUp(string username, string password)
    {
        Debug.LogWarning("[LoginUI] Server unavailable, trying offline mode...");
        string error = AuthManager.SignUp(username, password);

        if (error != null)
        {
            ShowError($"Offline: {error}");
        }
        else
        {
            ShowError("Playing in offline mode (no server connection)");
            StartCoroutine(LoadSceneAfterDelay(1.5f));
        }
    }

    private IEnumerator LoadSceneAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        SceneManager.LoadScene(nextSceneName);
    }

    private void SetLoading(bool loading)
    {
        isLoading = loading;

        if (loginButton != null) loginButton.interactable = !loading;
        if (signUpButton != null) signUpButton.interactable = !loading && (acknowledgeToggle == null || acknowledgeToggle.isOn);

        if (loadingText != null)
        {
            loadingText.gameObject.SetActive(loading);
            loadingText.text = "Connecting...";
        }
    }

    public void ShowLoginPanel()
    {
        if (loginPanel != null) loginPanel.SetActive(true);
        if (signUpPanel != null) signUpPanel.SetActive(false);
        ClearError();
        ClearFields();
    }

    public void ShowSignUpPanel()
    {
        if (loginPanel != null) loginPanel.SetActive(false);
        if (signUpPanel != null) signUpPanel.SetActive(true);
        if (acknowledgeToggle != null) acknowledgeToggle.isOn = false;
        UpdateSignUpButtonState();
        ClearError();
        ClearFields();
    }

    private void OnAcknowledgeToggleChanged(bool isOn)
    {
        UpdateSignUpButtonState();
    }

    private void UpdateSignUpButtonState()
    {
        if (signUpButton != null)
            signUpButton.interactable = acknowledgeToggle == null || acknowledgeToggle.isOn;
    }

    private void ShowError(string message)
    {
        if (errorText == null) return;

        errorText.text = message;
        errorText.color = new Color(1f, 0.3f, 0.3f, 1f); // Red
        errorText.gameObject.SetActive(true);

        if (errorCoroutine != null)
            StopCoroutine(errorCoroutine);
        errorCoroutine = StartCoroutine(HideErrorAfterDelay());
    }

    private IEnumerator HideErrorAfterDelay()
    {
        yield return new WaitForSeconds(errorDisplayTime);
        ClearError();
    }

    private void ClearError()
    {
        if (errorText != null)
        {
            errorText.text = "";
            errorText.gameObject.SetActive(false);
        }
    }

    private void ClearFields()
    {
        if (loginUsernameField != null) loginUsernameField.text = "";
        if (loginPasswordField != null) loginPasswordField.text = "";
        if (signUpUsernameField != null) signUpUsernameField.text = "";
        if (signUpPasswordField != null) signUpPasswordField.text = "";
        if (signUpConfirmPasswordField != null) signUpConfirmPasswordField.text = "";
        if (acknowledgeToggle != null) acknowledgeToggle.isOn = false;
        UpdateSignUpButtonState();
    }

    private void OnDestroy()
    {
        loginButton?.onClick.RemoveListener(OnLoginClicked);
        signUpButton?.onClick.RemoveListener(OnSignUpClicked);
        goToSignUpButton?.onClick.RemoveListener(ShowSignUpPanel);
        goToLoginButton?.onClick.RemoveListener(ShowLoginPanel);
        acknowledgeToggle?.onValueChanged.RemoveListener(OnAcknowledgeToggleChanged);
        forgotPasswordButton?.onClick.RemoveListener(OnForgotPasswordClicked);
    }
}
