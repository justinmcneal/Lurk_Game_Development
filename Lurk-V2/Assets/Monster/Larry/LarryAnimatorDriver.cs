using UnityEngine;

[DisallowMultipleComponent]
public class LarryAnimatorDriver : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private Transform root;

    [Header("Speed Sampling")]
    [SerializeField] private float maxSampledSpeed = 8f;
    [SerializeField] private float speedSmoothTime = 0.12f;
    [SerializeField] private float movingThreshold = 0.05f;
    [SerializeField] private float huntSpeedThreshold = 2.5f;
    [SerializeField] private float chargeSpeedThreshold = 5.0f;

    [Header("Animator Parameters")]
    [SerializeField] private string speedParam = "Speed";
    [SerializeField] private string isMovingParam = "IsMoving";
    [SerializeField] private string isHuntingParam = "IsHunting";
    [SerializeField] private string isChargingParam = "IsCharging";
    [SerializeField] private string attackTriggerParam = "Attack";

    private Vector3 lastPos;
    private float smoothedSpeed;
    private float speedVelocity;

    private int speedHash;
    private int isMovingHash;
    private int isHuntingHash;
    private int isChargingHash;
    private int attackTriggerHash;

    private bool hasSpeed;
    private bool hasIsMoving;
    private bool hasIsHunting;
    private bool hasIsCharging;
    private bool hasAttackTrigger;

    private RuntimeAnimatorController cachedController;

    private void Reset()
    {
        animator = GetComponentInChildren<Animator>();
        root = transform;
    }

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (root == null)
            root = transform;

        if (animator != null)
            animator.applyRootMotion = false;

        CacheParameterHashes();
        CacheParameterPresence();
    }

    private void OnEnable()
    {
        lastPos = root != null ? root.position : transform.position;
        smoothedSpeed = 0f;
        speedVelocity = 0f;
        RefreshCacheIfControllerChanged();
    }

    private void Update()
    {
        if (animator == null || root == null)
            return;

        RefreshCacheIfControllerChanged();

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        float rawSpeed = (root.position - lastPos).magnitude / dt;
        lastPos = root.position;

        if (maxSampledSpeed > 0f)
            rawSpeed = Mathf.Clamp(rawSpeed, 0f, maxSampledSpeed);

        smoothedSpeed = Mathf.SmoothDamp(smoothedSpeed, rawSpeed, ref speedVelocity, speedSmoothTime);

        if (hasSpeed)
            animator.SetFloat(speedHash, smoothedSpeed);

        if (hasIsMoving)
            animator.SetBool(isMovingHash, smoothedSpeed > movingThreshold);

        if (hasIsHunting)
            animator.SetBool(isHuntingHash, smoothedSpeed >= huntSpeedThreshold);

        if (hasIsCharging)
            animator.SetBool(isChargingHash, smoothedSpeed >= chargeSpeedThreshold);
    }

    public void TriggerAttack()
    {
        if (animator == null || !hasAttackTrigger)
            return;

        animator.SetTrigger(attackTriggerHash);
    }

    private void CacheParameterHashes()
    {
        speedHash = Animator.StringToHash(speedParam);
        isMovingHash = Animator.StringToHash(isMovingParam);
        isHuntingHash = Animator.StringToHash(isHuntingParam);
        isChargingHash = Animator.StringToHash(isChargingParam);
        attackTriggerHash = Animator.StringToHash(attackTriggerParam);
    }

    private void CacheParameterPresence()
    {
        cachedController = animator != null ? animator.runtimeAnimatorController : null;

        hasSpeed = HasParam(speedParam, AnimatorControllerParameterType.Float);
        hasIsMoving = HasParam(isMovingParam, AnimatorControllerParameterType.Bool);
        hasIsHunting = HasParam(isHuntingParam, AnimatorControllerParameterType.Bool);
        hasIsCharging = HasParam(isChargingParam, AnimatorControllerParameterType.Bool);
        hasAttackTrigger = HasParam(attackTriggerParam, AnimatorControllerParameterType.Trigger);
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

        CacheParameterPresence();
    }
}
