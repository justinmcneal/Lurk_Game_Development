using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Makes an object subtly rotate/move based on mouse position,
/// creating a parallax effect similar to the camera but for scene objects.
/// </summary>
public class MouseParallaxObject : MonoBehaviour{
    [Header("Rotation Follow")]
    [SerializeField] private bool enableRotation = true;
    [SerializeField] private float maxRotationX = 2f;
    [SerializeField] private float maxRotationY = 3f;
    [SerializeField] private float rotationFollowSpeed = 3f;

    [Header("Position Follow (Parallax)")]
    [SerializeField] private bool enablePosition = true;
    [SerializeField] private float maxPositionX = 0.1f;
    [SerializeField] private float maxPositionY = 0.05f;
    [SerializeField] private float positionFollowSpeed = 2f;

    [Header("Optional Drift")]
    [SerializeField] private bool enableIdleDrift = false;
    [SerializeField] private float driftSpeed = 0.2f;
    [SerializeField] private float driftAmount = 0.5f;

    private Vector3 basePosition;
    private Vector3 baseRotation;

    private void Awake(){
        basePosition = transform.localPosition;
        baseRotation = transform.localEulerAngles;
    }

    private void Update(){
        // Get mouse position (New Input System)
        Vector2 mousePos = Mouse.current != null 
            ? Mouse.current.position.ReadValue() 
            : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        // Normalize to -1 to 1 range
        float mouseX = (mousePos.x / Screen.width - 0.5f) * 2f;
        float mouseY = (mousePos.y / Screen.height - 0.5f) * 2f;

        // Apply idle drift if enabled
        float driftX = 0f;
        float driftY = 0f;
        if (enableIdleDrift){
            driftX = Mathf.Sin(Time.time * driftSpeed) * driftAmount;
            driftY = Mathf.Cos(Time.time * driftSpeed * 0.7f) * driftAmount * 0.5f;
        }

        // Rotation follow
        if (enableRotation){
            float targetRotY = baseRotation.y + (mouseX + driftX) * maxRotationY;
            float targetRotX = baseRotation.x - (mouseY + driftY) * maxRotationX;

            Vector3 targetEuler = new Vector3(targetRotX, targetRotY, baseRotation.z);
            transform.localRotation = Quaternion.Slerp(
                transform.localRotation, 
                Quaternion.Euler(targetEuler), 
                rotationFollowSpeed * Time.deltaTime
            );
        }

        // Position follow (parallax offset)
        if (enablePosition){
            float targetPosX = basePosition.x + (mouseX + driftX) * maxPositionX;
            float targetPosY = basePosition.y + (mouseY + driftY) * maxPositionY;

            Vector3 targetPos = new Vector3(targetPosX, targetPosY, basePosition.z);
            transform.localPosition = Vector3.Lerp(
                transform.localPosition, 
                targetPos, 
                positionFollowSpeed * Time.deltaTime
            );
        }
    }
}
