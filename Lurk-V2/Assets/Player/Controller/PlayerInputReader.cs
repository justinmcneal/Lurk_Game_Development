using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class PlayerInputReader : MonoBehaviour
{
    [SerializeField] private bool useKeybindManager = true;

    public Vector2 MoveInput { get; private set; }
    public Vector2 LookDelta { get; private set; }
    public bool WantsToSprint { get; private set; }
    public bool WantsToCrouch { get; private set; }
    public bool JumpPressedThisFrame { get; private set; }

    public void Configure(bool useKeybind)
    {
        useKeybindManager = useKeybind;
    }

    public void Tick()
    {
        Vector2 moveInput = Vector2.zero;
        LookDelta = Vector2.zero;
        WantsToSprint = false;
        WantsToCrouch = false;
        JumpPressedThisFrame = false;

        if (useKeybindManager && KeybindManager.Instance != null)
        {
            if (KeybindManager.Instance.IsPressed(KeybindManager.ACTION_LEFT)) moveInput.x -= 1f;
            if (KeybindManager.Instance.IsPressed(KeybindManager.ACTION_RIGHT)) moveInput.x += 1f;
            if (KeybindManager.Instance.IsPressed(KeybindManager.ACTION_FORWARD)) moveInput.y += 1f;
            if (KeybindManager.Instance.IsPressed(KeybindManager.ACTION_BACKWARD)) moveInput.y -= 1f;

            WantsToSprint = KeybindManager.Instance.IsPressed(KeybindManager.ACTION_SPRINT);
            WantsToCrouch = KeybindManager.Instance.IsPressed(KeybindManager.ACTION_CROUCH);
            JumpPressedThisFrame = KeybindManager.Instance.WasPressedThisFrame(KeybindManager.ACTION_JUMP);
        }
        else if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed) moveInput.x -= 1f;
            if (Keyboard.current.dKey.isPressed) moveInput.x += 1f;
            if (Keyboard.current.wKey.isPressed) moveInput.y += 1f;
            if (Keyboard.current.sKey.isPressed) moveInput.y -= 1f;

            WantsToSprint = Keyboard.current.leftShiftKey.isPressed;
            WantsToCrouch = Keyboard.current.leftCtrlKey.isPressed;
            JumpPressedThisFrame = Keyboard.current.spaceKey.wasPressedThisFrame;
        }

        MoveInput = Vector2.ClampMagnitude(moveInput, 1f);

        if (Mouse.current != null)
            LookDelta = Mouse.current.delta.ReadValue();

        if (!TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Move))
            MoveInput = Vector2.zero;

        if (!TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Look))
            LookDelta = Vector2.zero;

        if (!TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Sprint))
            WantsToSprint = false;

        if (!TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Crouch))
            WantsToCrouch = false;

        if (!TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Jump))
            JumpPressedThisFrame = false;
    }
}

