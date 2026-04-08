using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
public class PotoAnimatorDriver : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private Transform root;
    [SerializeField] private NavMeshAgent movementAgent;

    [Header("Speed Sampling")]
    [SerializeField] private float maxSampledSpeed = 14f;
    [SerializeField] private float speedSmoothTime = 0.12f;
    [SerializeField] private bool normalizeSpeed = true;
    [SerializeField] private bool useNavMeshVelocity = true;

    [Header("Animator Parameters")]
    [SerializeField] private string speedParam = "Speed";
    [SerializeField] private string attackTriggerParam = "Attack";

    private Vector3 lastPosition;
    private float smoothedSpeed;
    private float speedVelocity;

    private int speedHash;
    private int attackTriggerHash;

    private bool hasSpeed;
    private bool hasAttackTrigger;
    private RuntimeAnimatorController cachedController;

    private void Reset()
    {
        animator = GetComponentInChildren<Animator>(true);
        root = transform;
        movementAgent = GetComponentInParent<NavMeshAgent>();
    }

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>(true);

        if (root == null)
            root = transform;

        EnsureAnimatorOnRoot();

        if (movementAgent == null)
            movementAgent = GetComponentInParent<NavMeshAgent>();

        if (animator != null)
            animator.applyRootMotion = false;

        CacheHashes();
        CacheParameterPresence();
    }

    private void OnEnable()
    {
        lastPosition = root != null ? root.position : transform.position;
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
        float rawSpeed = (root.position - lastPosition).magnitude / dt;
        lastPosition = root.position;

        if (useNavMeshVelocity && movementAgent != null && movementAgent.enabled)
        {
            // NavMesh velocity is more reliable than transform delta when animation rig hierarchy differs from movement root.
            float navSpeed = movementAgent.velocity.magnitude;
            if (movementAgent.isOnNavMesh)
                navSpeed = Mathf.Max(navSpeed, movementAgent.desiredVelocity.magnitude);
            rawSpeed = Mathf.Max(rawSpeed, navSpeed);
        }

        if (maxSampledSpeed > 0f)
            rawSpeed = Mathf.Clamp(rawSpeed, 0f, maxSampledSpeed);

        float targetSpeed = rawSpeed;
        if (normalizeSpeed && maxSampledSpeed > 0.001f)
            targetSpeed = rawSpeed / maxSampledSpeed;

        smoothedSpeed = Mathf.SmoothDamp(smoothedSpeed, targetSpeed, ref speedVelocity, speedSmoothTime);

        if (hasSpeed)
            animator.SetFloat(speedHash, smoothedSpeed);
    }

    public void TriggerAttack()
    {
        if (animator == null || !hasAttackTrigger)
            return;

        animator.SetTrigger(attackTriggerHash);
    }

    public void ConfigureRuntime(Animator animatorRef, Transform rootRef)
    {
        animator = animatorRef;
        root = rootRef;
        EnsureAnimatorOnRoot();
        if (movementAgent == null)
            movementAgent = GetComponentInParent<NavMeshAgent>();
        lastPosition = root != null ? root.position : transform.position;
        smoothedSpeed = 0f;
        speedVelocity = 0f;

        if (animator != null)
            animator.applyRootMotion = false;

        CacheHashes();
        CacheParameterPresence();
    }

    private void CacheHashes()
    {
        speedHash = Animator.StringToHash(speedParam);
        attackTriggerHash = Animator.StringToHash(attackTriggerParam);
    }

    private void CacheParameterPresence()
    {
        cachedController = animator != null ? animator.runtimeAnimatorController : null;

        hasSpeed = HasParam(speedParam, AnimatorControllerParameterType.Float);
        hasAttackTrigger = HasParam(attackTriggerParam, AnimatorControllerParameterType.Trigger);
    }

    private bool HasParam(string paramName, AnimatorControllerParameterType type)
    {
        if (animator == null || string.IsNullOrWhiteSpace(paramName))
            return false;

        if (animator.runtimeAnimatorController == null)
            return false;

        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter parameter = parameters[i];
            if (parameter.name == paramName && parameter.type == type)
                return true;
        }

        return false;
    }

    private void RefreshCacheIfControllerChanged()
    {
        if (animator == null)
            return;

        RuntimeAnimatorController currentController = animator.runtimeAnimatorController;
        if (currentController == cachedController)
            return;

        CacheParameterPresence();
    }

    private void EnsureAnimatorOnRoot()
    {
        if (animator == null || root == null)
            return;

        if (animator.transform == root)
            return;

        Animator sourceAnimator = animator;
        Animator rootAnimator = root.GetComponent<Animator>();
        if (rootAnimator == null)
            rootAnimator = root.gameObject.AddComponent<Animator>();

        rootAnimator.runtimeAnimatorController = sourceAnimator.runtimeAnimatorController;
        rootAnimator.avatar = sourceAnimator.avatar;
        rootAnimator.cullingMode = sourceAnimator.cullingMode;
        rootAnimator.updateMode = sourceAnimator.updateMode;
        rootAnimator.applyRootMotion = sourceAnimator.applyRootMotion;
        rootAnimator.speed = sourceAnimator.speed;

        sourceAnimator.enabled = false;
        animator = rootAnimator;
    }
}
