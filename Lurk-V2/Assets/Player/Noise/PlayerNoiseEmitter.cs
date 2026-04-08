using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerNoiseEmitter : MonoBehaviour
{
    [Header("Step Noise")]
    [Tooltip("How often footstep noise can emit while moving (seconds).")]
    [SerializeField] private float stepIntervalWalk = 0.55f;

    [Tooltip("How often footstep noise can emit while sprinting (seconds).")]
    [SerializeField] private float stepIntervalSprint = 0.35f;

    [Header("Noise Values")]
    [SerializeField] private float walkRadius = 12f;
    [SerializeField] private float sprintRadius = 25f;
    [SerializeField] private float jumpRadius = 18f;
    [SerializeField] private float grabRadius = 10f;
    [SerializeField] private float crouchRadius = 5f;

    [SerializeField] private float walkIntensity = 0.4f;
    [SerializeField] private float sprintIntensity = 0.9f;
    [SerializeField] private float jumpIntensity = 0.7f;
    [SerializeField] private float grabIntensity = 0.35f;
    [SerializeField] private float crouchIntensity = 0.15f;

    [Header("Detection")]
    [Tooltip("Minimum movement speed required to count as moving for steps.")]
    [SerializeField] private float minMoveSpeedForSteps = 0.2f;

    private CharacterController cc;
    private Rigidbody rb;
    private PlayerController playerController;
    private PlayerLocomotionState locomotionState;

    private float stepTimer;

    private void Awake()
    {
        cc = GetComponent<CharacterController>();
        rb = GetComponent<Rigidbody>();
        playerController = GetComponent<PlayerController>();
        locomotionState = GetComponent<PlayerLocomotionState>();
    }

    private void Update()
    {
        float speed = locomotionState != null ? locomotionState.HorizontalSpeed : GetHorizontalSpeed();
        bool isSprinting = locomotionState != null ? locomotionState.IsSprinting : GetFallbackSprintState();

        bool isCrouching = locomotionState != null
            ? locomotionState.IsCrouching
            : (playerController != null && playerController.IsCrouching);

        if (speed >= minMoveSpeedForSteps)
        {
            stepTimer += Time.deltaTime;

            float interval = isSprinting ? stepIntervalSprint : stepIntervalWalk;
            if (stepTimer >= interval)
            {
                stepTimer = 0f;

                if (isCrouching)
                    EmitCrouchStep();
                else if (isSprinting)
                    EmitSprintStep();
                else
                    EmitWalkStep();
            }
        }
        else
        {
            stepTimer = 0f;
        }

        if (WasJumpPressedThisFrame())
            EmitJump();

        if (WasGrabPressedThisFrame())
            EmitGrab();
    }

    private bool GetFallbackSprintState()
    {
        if (KeybindManager.Instance != null)
            return KeybindManager.Instance.IsPressed(KeybindManager.ACTION_SPRINT);

        return Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
    }

    private bool WasJumpPressedThisFrame()
    {
        if (locomotionState != null && locomotionState.JumpPressedThisFrame)
            return true;

        if (KeybindManager.Instance != null)
            return KeybindManager.Instance.WasPressedThisFrame(KeybindManager.ACTION_JUMP);

        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
    }

    private bool WasGrabPressedThisFrame()
    {
        if (KeybindManager.Instance != null)
            return KeybindManager.Instance.WasPressedThisFrame(KeybindManager.ACTION_EQUIP);

        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
    }

    private float GetHorizontalSpeed()
    {
        if (cc != null)
        {
            Vector3 v = cc.velocity;
            v.y = 0f;
            return v.magnitude;
        }

        if (rb != null)
        {
            Vector3 v = rb.linearVelocity;
            v.y = 0f;
            return v.magnitude;
        }

        return 0f;
    }

    private void EmitCrouchStep()
    {
        NoiseBus.Emit(transform.position, crouchRadius, crouchIntensity, "Crouch");
    }

    private void EmitWalkStep()
    {
        NoiseBus.Emit(transform.position, walkRadius, walkIntensity, "Walk");
    }

    private void EmitSprintStep()
    {
        NoiseBus.Emit(transform.position, sprintRadius, sprintIntensity, "Sprint");
    }

    public void EmitJump()
    {
        NoiseBus.Emit(transform.position, jumpRadius, jumpIntensity, "Jump");
    }

    public void EmitGrab()
    {
        NoiseBus.Emit(transform.position, grabRadius, grabIntensity, "Grab");
    }
}
