using UnityEngine;

[DisallowMultipleComponent]
public class PlayerMotor : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CharacterController controller;
    [SerializeField] private PlayerInputReader input;
    [SerializeField] private PlayerLocomotionState locomotionState;
    [SerializeField] private StaminaManager stamina;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float sprintSpeed = 8f;
    [SerializeField] private float crouchSpeed = 2.5f;
    [SerializeField] private float jumpForce = 1.8f;
    [SerializeField] private float gravity = -9.81f;
    [SerializeField] private bool scaleMovementWithPlayerTransform = true;
    [SerializeField] private float speedMultiplier = 1f;

    private float yVelocity;
    public event System.Action OnJumpPerformed;

    private void Reset()
    {
        controller = GetComponent<CharacterController>();
        input = GetComponent<PlayerInputReader>();
        locomotionState = GetComponent<PlayerLocomotionState>();
        stamina = FindFirstObjectByType<StaminaManager>();
    }

    public void Configure(
        CharacterController characterController,
        PlayerInputReader inputReader,
        PlayerLocomotionState state,
        StaminaManager staminaManager,
        float walk,
        float sprint,
        float crouch,
        float jump,
        float gravityValue)
    {
        controller = characterController;
        input = inputReader;
        locomotionState = state;
        stamina = staminaManager;

        walkSpeed = walk;
        sprintSpeed = sprint;
        crouchSpeed = crouch;
        jumpForce = jump;
        gravity = gravityValue;
    }

    public void Tick()
    {
        if (controller == null || input == null || locomotionState == null)
            return;

        Vector2 moveInput = input.MoveInput;
        bool isMoving = moveInput.sqrMagnitude > 0.0001f;
        bool isCrouching = locomotionState.IsCrouching;

        bool canSprint = stamina != null && stamina.CanSprint();
        bool isSprinting = input.WantsToSprint && isMoving && canSprint && !isCrouching;

        if (isSprinting && stamina != null)
            stamina.TryDrainStamina(Time.deltaTime);

        float horizontalScale = GetHorizontalScaleMultiplier();
        float verticalScale = GetVerticalScaleMultiplier();
        float activeSpeedMultiplier = Mathf.Max(0.1f, speedMultiplier);
        float walk = walkSpeed * horizontalScale * activeSpeedMultiplier;
        float sprint = sprintSpeed * horizontalScale * activeSpeedMultiplier;
        float crouch = crouchSpeed * horizontalScale * activeSpeedMultiplier;
        float effectiveJumpForce = jumpForce * verticalScale;
        float effectiveGravity = gravity * verticalScale;

        float speed = isCrouching ? crouch : (isSprinting ? sprint : walk);

        Vector3 move = transform.right * moveInput.x + transform.forward * moveInput.y;
        move = Vector3.ClampMagnitude(move, 1f);

        if (controller.isGrounded)
        {
            if (yVelocity < 0f)
                yVelocity = -2f;

            if (input.JumpPressedThisFrame)
            {
                yVelocity = Mathf.Sqrt(effectiveJumpForce * -2f * effectiveGravity);
                OnJumpPerformed?.Invoke();
            }
        }

        yVelocity += effectiveGravity * Time.deltaTime;

        Vector3 velocity = move * speed + Vector3.up * yVelocity;
        controller.Move(velocity * Time.deltaTime);

        Vector3 horizontalVelocity = controller.velocity;
        horizontalVelocity.y = 0f;

        locomotionState.SetMotorState(
            controller.isGrounded,
            horizontalVelocity.magnitude,
            yVelocity,
            isSprinting);
    }

    public void SetSpeedMultiplier(float multiplier)
    {
        speedMultiplier = Mathf.Max(0.1f, multiplier);
    }

    public void ResetSpeedMultiplier()
    {
        speedMultiplier = 1f;
    }

    private float GetHorizontalScaleMultiplier()
    {
        if (!scaleMovementWithPlayerTransform)
            return 1f;

        Vector3 lossy = transform.lossyScale;
        float scale = Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z));
        if (scale <= 0.0001f)
            scale = Mathf.Abs(lossy.y);

        return Mathf.Max(1f, scale);
    }

    private float GetVerticalScaleMultiplier()
    {
        if (!scaleMovementWithPlayerTransform)
            return 1f;

        float scale = Mathf.Abs(transform.lossyScale.y);
        return Mathf.Max(1f, scale);
    }
}
