using UnityEngine;

[DisallowMultipleComponent]
public class PlayerLook : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private PlayerInputReader input;
    [SerializeField] private bool useSettingsManager = true;
    [SerializeField] private float mouseSensitivity = 50f;
    [SerializeField] private float sensitivityScale = 0.02f;
    [SerializeField] private float lookSmoothing = 18f;
    [SerializeField] private float minPitch = -80f;
    [SerializeField] private float maxPitch = 80f;
    [SerializeField] private float maxRawDeltaPerFrame = 120f;

    private float xRotation;
    private float targetXRotation;
    private bool subscribedToControlSettings;
    private bool subscribedToDisplaySettings;

    private void Reset()
    {
        playerCamera = GetComponentInChildren<Camera>(true);
        input = GetComponent<PlayerInputReader>();
    }

    private void OnEnable()
    {
        RefreshSettingsSubscription();
        ApplySensitivityFromSettings();
        SyncPitchFromCamera();
    }

    private void OnDisable()
    {
        if (subscribedToControlSettings && SettingsManager.Instance != null)
        {
            SettingsManager.Instance.OnControlsSettingsChanged -= OnControlsSettingsChanged;
            subscribedToControlSettings = false;
        }

        if (subscribedToDisplaySettings && SettingsManager.Instance != null)
        {
            SettingsManager.Instance.OnDisplaySettingsChanged -= OnDisplaySettingsChanged;
            subscribedToDisplaySettings = false;
        }
    }

    public void Configure(Camera cameraRef, PlayerInputReader inputReader, float sensitivity, bool useSettings)
    {
        if (cameraRef != null)
            playerCamera = cameraRef;

        if (inputReader != null)
            input = inputReader;

        mouseSensitivity = sensitivity;
        useSettingsManager = useSettings;

        RefreshSettingsSubscription();
        ApplySensitivityFromSettings();
        ApplyDisplaySettings();
        SyncPitchFromCamera();
    }

    public void Tick()
    {
        if (playerCamera == null || input == null)
            return;

        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        Vector2 delta = input.LookDelta;
        delta.x = Mathf.Clamp(delta.x, -maxRawDeltaPerFrame, maxRawDeltaPerFrame);
        delta.y = Mathf.Clamp(delta.y, -maxRawDeltaPerFrame, maxRawDeltaPerFrame);

        float sens = mouseSensitivity * sensitivityScale;

        float mouseX = delta.x * sens;
        float mouseY = delta.y * sens;

        targetXRotation -= mouseY;
        targetXRotation = Mathf.Clamp(targetXRotation, minPitch, maxPitch);

        float smoothT = 1f - Mathf.Exp(-lookSmoothing * Time.deltaTime);
        xRotation = Mathf.Lerp(xRotation, targetXRotation, smoothT);

        playerCamera.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        transform.Rotate(Vector3.up * mouseX);
    }

    private void RefreshSettingsSubscription()
    {
        bool canSubscribe = useSettingsManager && SettingsManager.Instance != null;

        if (canSubscribe && !subscribedToControlSettings)
        {
            SettingsManager.Instance.OnControlsSettingsChanged += OnControlsSettingsChanged;
            subscribedToControlSettings = true;
        }

        if (canSubscribe && !subscribedToDisplaySettings)
        {
            SettingsManager.Instance.OnDisplaySettingsChanged += OnDisplaySettingsChanged;
            subscribedToDisplaySettings = true;
        }

        if (!canSubscribe && SettingsManager.Instance != null)
        {
            if (subscribedToControlSettings)
            {
                SettingsManager.Instance.OnControlsSettingsChanged -= OnControlsSettingsChanged;
                subscribedToControlSettings = false;
            }

            if (subscribedToDisplaySettings)
            {
                SettingsManager.Instance.OnDisplaySettingsChanged -= OnDisplaySettingsChanged;
                subscribedToDisplaySettings = false;
            }
        }
    }

    private void ApplySensitivityFromSettings()
    {
        if (useSettingsManager && SettingsManager.Instance != null)
            mouseSensitivity = SettingsManager.Instance.Sensitivity;
    }

    private void OnControlsSettingsChanged()
    {
        ApplySensitivityFromSettings();
    }

    private void OnDisplaySettingsChanged()
    {
        ApplyDisplaySettings();
    }

    private void ApplyDisplaySettings()
    {
        if (!useSettingsManager || SettingsManager.Instance == null || playerCamera == null)
            return;

        playerCamera.fieldOfView = SettingsManager.Instance.CameraFOV;
    }

    private void SyncPitchFromCamera()
    {
        if (playerCamera == null)
            return;

        float pitch = playerCamera.transform.localEulerAngles.x;
        if (pitch > 180f)
            pitch -= 360f;

        xRotation = Mathf.Clamp(pitch, minPitch, maxPitch);
        targetXRotation = xRotation;
        playerCamera.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }
}
