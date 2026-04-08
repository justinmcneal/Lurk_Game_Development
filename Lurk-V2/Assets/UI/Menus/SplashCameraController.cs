using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Subtle mouse-follow camera effect.
/// Place this on any camera to add parallax based on mouse position.
/// Works in any scene (Splash, Login, MainMenu, etc.)
/// </summary>
public class MouseFollowCamera : MonoBehaviour{
    [Header("Mouse Follow")]
    [SerializeField] private float maxRotationX = 3f;
    [SerializeField] private float maxRotationY = 5f;
    [SerializeField] private float followSpeed = 4f;

    [Header("Optional Drift")]
    [SerializeField] private bool enableIdleDrift = true;
    [SerializeField] private float driftSpeed = 0.3f;
    [SerializeField] private float driftAmount = 1f;

    [Header("Cursor Settings")]
    [SerializeField] private bool showCursor = true;

    private Vector3 baseRotation;

    private void Awake(){
        baseRotation = transform.eulerAngles;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = showCursor;
    }

    private void Update(){
        // New Input System safe mouse read
        Vector2 mousePos = Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        float mouseX = (mousePos.x / Screen.width - 0.5f) * 2f;
        float mouseY = (mousePos.y / Screen.height - 0.5f) * 2f;

        float targetY = baseRotation.y + mouseX * maxRotationY;
        float targetX = baseRotation.x - mouseY * maxRotationX;

        if (enableIdleDrift){
            targetY += Mathf.Sin(Time.time * driftSpeed) * driftAmount;
            targetX += Mathf.Cos(Time.time * driftSpeed * 0.7f) * driftAmount * 0.5f;
        }

        Vector3 targetEuler = new Vector3(targetX, targetY, baseRotation.z);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(targetEuler), followSpeed * Time.deltaTime);
    }
}

// Alias for backward compatibility with existing SplashScene setup
public class SplashCameraController : MouseFollowCamera { }
