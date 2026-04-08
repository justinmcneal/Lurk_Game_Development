using UnityEngine;

[DisallowMultipleComponent]
public class PlayerLocomotionState : MonoBehaviour
{
    public Vector2 MoveInput { get; private set; }
    public bool JumpPressedThisFrame { get; private set; }
    public bool WantsToSprint { get; private set; }

    public bool IsSprinting { get; private set; }
    public bool IsCrouching { get; private set; }
    public bool IsGrounded { get; private set; }

    public float HorizontalSpeed { get; private set; }
    public float VerticalSpeed { get; private set; }

    public bool IsMoving => HorizontalSpeed > 0.01f;

    public void SetInput(Vector2 moveInput, bool jumpPressedThisFrame, bool wantsToSprint)
    {
        MoveInput = moveInput;
        JumpPressedThisFrame = jumpPressedThisFrame;
        WantsToSprint = wantsToSprint;
    }

    public void SetStance(bool isCrouching)
    {
        IsCrouching = isCrouching;
    }

    public void SetMotorState(bool isGrounded, float horizontalSpeed, float verticalSpeed, bool isSprinting)
    {
        IsGrounded = isGrounded;
        HorizontalSpeed = Mathf.Max(0f, horizontalSpeed);
        VerticalSpeed = verticalSpeed;
        IsSprinting = isSprinting;
    }
}
