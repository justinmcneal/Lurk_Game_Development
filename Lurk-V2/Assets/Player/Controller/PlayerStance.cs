using UnityEngine;

[DisallowMultipleComponent]
public class PlayerStance : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CharacterController controller;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private PlayerInputReader input;
    [SerializeField] private PlayerLocomotionState locomotionState;

    [Header("Crouch")]
    [SerializeField] private float standingHeight = 2f;
    [SerializeField] private float crouchHeight = 1.2f;
    [SerializeField] private float crouchTransitionSpeed = 8f;
    [SerializeField] private float standingCameraY = 0.8f;
    [SerializeField] private float crouchCameraY = 0.2f;
    [SerializeField] private float standingCameraZ = 0.08f;
    [SerializeField] private float crouchCameraZ = 0.04f;

    private float targetHeight;
    private float targetCameraY;
    private float targetCameraZ;
    private bool initialized;

    private void Reset()
    {
        controller = GetComponent<CharacterController>();
        playerCamera = GetComponentInChildren<Camera>(true);
        input = GetComponent<PlayerInputReader>();
        locomotionState = GetComponent<PlayerLocomotionState>();
    }

    public void Configure(
        CharacterController characterController,
        Camera cameraRef,
        PlayerInputReader inputReader,
        PlayerLocomotionState state,
        float standHeight,
        float crouchHeightValue,
        float transitionSpeed,
        float standCameraY,
        float crouchCameraYValue,
        float standCameraZ,
        float crouchCameraZValue)
    {
        controller = characterController;
        playerCamera = cameraRef;
        input = inputReader;
        locomotionState = state;

        standingHeight = standHeight;
        crouchHeight = crouchHeightValue;
        crouchTransitionSpeed = transitionSpeed;
        standingCameraY = standCameraY;
        crouchCameraY = crouchCameraYValue;
        standingCameraZ = standCameraZ;
        crouchCameraZ = crouchCameraZValue;

        initialized = false;
        InitializeTargets();
    }

    public void Tick()
    {
        if (controller == null || input == null || locomotionState == null)
            return;

        InitializeTargets();

        bool wantsCrouch = input.WantsToCrouch;
        bool isCurrentlyCrouching = locomotionState.IsCrouching;

        if (isCurrentlyCrouching && !wantsCrouch)
        {
            float checkDistance = Mathf.Max(standingHeight - crouchHeight, 0f);
            if (Physics.Raycast(transform.position, Vector3.up, checkDistance + 0.1f))
                wantsCrouch = true;
        }

        locomotionState.SetStance(wantsCrouch);

        targetHeight = wantsCrouch ? crouchHeight : standingHeight;
        targetCameraY = wantsCrouch ? crouchCameraY : standingCameraY;
        targetCameraZ = wantsCrouch ? crouchCameraZ : standingCameraZ;

        if (!Mathf.Approximately(controller.height, targetHeight))
        {
            float previousHeight = controller.height;
            controller.height = Mathf.MoveTowards(
                controller.height,
                targetHeight,
                crouchTransitionSpeed * Time.deltaTime);

            float heightDiff = controller.height - previousHeight;
            controller.center += new Vector3(0f, heightDiff / 2f, 0f);
        }

        if (playerCamera != null)
        {
            Vector3 camLocalPos = playerCamera.transform.localPosition;
            camLocalPos.y = Mathf.MoveTowards(camLocalPos.y, targetCameraY, crouchTransitionSpeed * Time.deltaTime);
            camLocalPos.z = Mathf.MoveTowards(camLocalPos.z, targetCameraZ, crouchTransitionSpeed * Time.deltaTime);
            playerCamera.transform.localPosition = camLocalPos;
        }
    }

    private void InitializeTargets()
    {
        if (initialized)
            return;

        bool isCrouching = locomotionState != null && locomotionState.IsCrouching;
        targetHeight = isCrouching ? crouchHeight : standingHeight;
        targetCameraY = isCrouching ? crouchCameraY : standingCameraY;
        targetCameraZ = isCrouching ? crouchCameraZ : standingCameraZ;
        initialized = true;
    }
}
