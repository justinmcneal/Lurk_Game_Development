using UnityEngine;

[DisallowMultipleComponent]
public class PlayerAnimationDriver : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private PlayerLocomotionState locomotionState;

    [Header("Speed Sampling")]
    [SerializeField] private float speedSmoothTime = 0.12f;
    [SerializeField] private float maxSampledSpeed = 8f;

    [Header("Animator Parameters")]
    [SerializeField] private string speedParam = "Speed";
    [SerializeField] private string isMovingParam = "IsMoving";
    [SerializeField] private string isSprintingParam = "IsSprinting";
    [SerializeField] private string isGroundedParam = "IsGrounded";
    [SerializeField] private string isCrouchingParam = "IsCrouching";
    [SerializeField] private string verticalSpeedParam = "VerticalSpeed";

    private float smoothedSpeed;
    private float speedVelocity;

    private int speedHash;
    private int isMovingHash;
    private int isSprintingHash;
    private int isGroundedHash;
    private int isCrouchingHash;
    private int verticalSpeedHash;

    private bool hasSpeed;
    private bool hasIsMoving;
    private bool hasIsSprinting;
    private bool hasIsGrounded;
    private bool hasIsCrouching;
    private bool hasVerticalSpeed;

    private RuntimeAnimatorController cachedController;

    private void Reset()
    {
        animator = FindPreferredAnimator();
        locomotionState = GetComponent<PlayerLocomotionState>();
    }

    private void Awake()
    {
        if (animator == null)
            animator = FindPreferredAnimator();

        if (locomotionState == null)
            locomotionState = GetComponent<PlayerLocomotionState>();

        TryRepairAnimatorBindings();

        RebuildParameterCache();
    }

    private void OnEnable()
    {
        smoothedSpeed = 0f;
        speedVelocity = 0f;
        TryRepairAnimatorBindings();
        RefreshCacheIfControllerChanged();
    }

    public void Configure(Animator animatorRef, PlayerLocomotionState state)
    {
        if (animatorRef != null)
            animator = animatorRef;

        if (state != null)
            locomotionState = state;

        TryRepairAnimatorBindings();

        RebuildParameterCache();
    }

    public void RebuildParameterCache()
    {
        speedHash = Animator.StringToHash(speedParam);
        isMovingHash = Animator.StringToHash(isMovingParam);
        isSprintingHash = Animator.StringToHash(isSprintingParam);
        isGroundedHash = Animator.StringToHash(isGroundedParam);
        isCrouchingHash = Animator.StringToHash(isCrouchingParam);
        verticalSpeedHash = Animator.StringToHash(verticalSpeedParam);

        cachedController = animator != null ? animator.runtimeAnimatorController : null;

        hasSpeed = HasParam(speedParam, AnimatorControllerParameterType.Float);
        hasIsMoving = HasParam(isMovingParam, AnimatorControllerParameterType.Bool);
        hasIsSprinting = HasParam(isSprintingParam, AnimatorControllerParameterType.Bool);
        hasIsGrounded = HasParam(isGroundedParam, AnimatorControllerParameterType.Bool);
        hasIsCrouching = HasParam(isCrouchingParam, AnimatorControllerParameterType.Bool);
        hasVerticalSpeed = HasParam(verticalSpeedParam, AnimatorControllerParameterType.Float);
    }

    public void Tick()
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            TryRepairAnimatorBindings();

        if (animator == null || locomotionState == null)
            return;

        if (animator.runtimeAnimatorController == null)
            return;

        RefreshCacheIfControllerChanged();

        float targetSpeed = locomotionState.HorizontalSpeed;
        if (maxSampledSpeed > 0f)
            targetSpeed = Mathf.Clamp(targetSpeed, 0f, maxSampledSpeed);

        smoothedSpeed = Mathf.SmoothDamp(smoothedSpeed, targetSpeed, ref speedVelocity, speedSmoothTime);

        if (hasSpeed)
            animator.SetFloat(speedHash, smoothedSpeed);

        if (hasIsMoving)
            animator.SetBool(isMovingHash, locomotionState.IsMoving);

        if (hasIsSprinting)
            animator.SetBool(isSprintingHash, locomotionState.IsSprinting);

        if (hasIsGrounded)
            animator.SetBool(isGroundedHash, locomotionState.IsGrounded);

        if (hasIsCrouching)
            animator.SetBool(isCrouchingHash, locomotionState.IsCrouching);

        if (hasVerticalSpeed)
            animator.SetFloat(verticalSpeedHash, locomotionState.VerticalSpeed);
    }

    private bool HasParam(string paramName, AnimatorControllerParameterType type)
    {
        if (animator == null || string.IsNullOrWhiteSpace(paramName))
            return false;

        // Prevent Unity warning: "Animator is not playing an AnimatorController"
        if (animator.runtimeAnimatorController == null)
            return false;

        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter p = parameters[i];
            if (p.name == paramName && p.type == type)
                return true;
        }

        return false;
    }

    private void RefreshCacheIfControllerChanged()
    {
        if (animator == null)
            return;

        RuntimeAnimatorController current = animator.runtimeAnimatorController;
        if (current == cachedController)
            return;

        RebuildParameterCache();
    }

    private Animator FindPreferredAnimator()
    {
        Animator[] animators = GetComponentsInChildren<Animator>(true);
        Animator best = null;
        int bestScore = int.MinValue;

        for (int i = 0; i < animators.Length; i++)
        {
            Animator candidate = animators[i];
            if (candidate == null)
                continue;

            int score = 0;
            if (candidate.gameObject != gameObject)
                score += 4;
            if (candidate.runtimeAnimatorController != null)
                score += 3;
            if (HasValidAvatar(candidate))
                score += 6;

            if (score <= bestScore)
                continue;

            bestScore = score;
            best = candidate;
        }

        return best;
    }

    private void TryRepairAnimatorBindings()
    {
        if (animator == null)
            animator = FindPreferredAnimator();

        if (animator == null)
            return;

        bool changed = false;

        if (animator.runtimeAnimatorController == null)
        {
            RuntimeAnimatorController fallbackController = FindFallbackController();
            if (fallbackController != null)
            {
                animator.runtimeAnimatorController = fallbackController;
                changed = true;
            }
        }

        if (!HasValidAvatar(animator))
        {
            Avatar fallbackAvatar = FindFallbackAvatar();
            if (fallbackAvatar != null)
            {
                animator.avatar = fallbackAvatar;
                changed = true;
            }
        }

        if (animator.applyRootMotion)
        {
            animator.applyRootMotion = false;
            changed = true;
        }

        if (changed)
            RebuildParameterCache();
    }

    private RuntimeAnimatorController FindFallbackController()
    {
        Animator[] animators = GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator candidate = animators[i];
            if (candidate == null || candidate == animator)
                continue;

            if (candidate.runtimeAnimatorController != null)
                return candidate.runtimeAnimatorController;
        }

        return null;
    }

    private Avatar FindFallbackAvatar()
    {
        Animator[] animators = GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator candidate = animators[i];
            if (candidate == null)
                continue;

            if (HasValidAvatar(candidate))
                return candidate.avatar;
        }

        return null;
    }

    private static bool HasValidAvatar(Animator targetAnimator)
    {
        if (targetAnimator == null || targetAnimator.avatar == null)
            return false;

        return targetAnimator.avatar.isValid;
    }
}
