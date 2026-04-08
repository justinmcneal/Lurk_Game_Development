using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class LarryMotor : MonoBehaviour
{
    [Header("Speeds")]
    [Tooltip("Phase 2: Slow, methodical movement")]
    public float investigateSpeed = 1.4f;
    
    [Tooltip("Phase 3: Aggressive pursuit speed")]
    public float huntSpeed = 3.8f;

    [Header("Turn")]
    [Tooltip("Phase 2 turn speed (slower, creepier)")]
    public float investigateTurnSpeed = 180f;
    
    [Tooltip("Phase 3 turn speed (snappy, aggressive)")]
    public float huntTurnSpeed = 400f;

    [Header("Movement Feel")]
    [SerializeField] private float accelerationTime = 0.3f;

    [Header("NavMesh")]
    [Tooltip("How far from this GameObject to search for a nearby NavMesh position if Larry starts off-mesh.")]
    [SerializeField] private float navMeshSnapDistance = 4f;

    [Tooltip("How often destination updates are allowed (seconds).")]
    [SerializeField] private float destinationUpdateInterval = 0.08f;

    [Tooltip("Minimum target movement before we recompute path destination.")]
    [SerializeField] private float destinationRepathThreshold = 0.2f;

    private NavMeshAgent agent;
    private Vector3 lastRequestedDestination;
    private float nextDestinationUpdateTime;
    private bool hasRequestedDestination;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (agent == null)
            agent = gameObject.AddComponent<NavMeshAgent>();
        ConfigureAgentDefaults();
    }

    private void OnEnable()
    {
        if (agent == null)
            agent = GetComponent<NavMeshAgent>();
        if (agent == null)
            agent = gameObject.AddComponent<NavMeshAgent>();

        ConfigureAgentDefaults();
        SnapToNavMeshIfNeeded();
    }

    private void ConfigureAgentDefaults()
    {
        if (agent == null)
            return;

        // We rotate manually so Investigate and Hunt can have different turn feels.
        agent.updateRotation = false;
        agent.autoBraking = true;

        // Calling isStopped before the agent is on a NavMesh throws in Unity.
        if (agent.isOnNavMesh)
            agent.isStopped = true;
    }

    // speedMultiplier lets Charge move faster without changing huntSpeed permanently
    public void MoveTowards(Vector3 target, bool hunting, float speedMultiplier = 1f)
    {
        if (agent == null)
            return;

        if (!agent.isOnNavMesh)
            SnapToNavMeshIfNeeded();

        if (!agent.isOnNavMesh)
            return;

        Vector3 to = target - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.0001f)
        {
            Stop();
            return;
        }

        float turnSpeed = hunting ? huntTurnSpeed : investigateTurnSpeed;
        float baseSpeed = hunting ? huntSpeed : investigateSpeed;
        float targetSpeed = baseSpeed * speedMultiplier;
        float acceleration = accelerationTime <= 0.001f ? 999f : targetSpeed / accelerationTime;

        agent.acceleration = acceleration;
        agent.speed = targetSpeed;
        agent.isStopped = false;

        if (Time.time >= nextDestinationUpdateTime &&
            (!hasRequestedDestination ||
             (lastRequestedDestination - target).sqrMagnitude >= destinationRepathThreshold * destinationRepathThreshold))
        {
            agent.SetDestination(target);
            lastRequestedDestination = target;
            hasRequestedDestination = true;
            nextDestinationUpdateTime = Time.time + destinationUpdateInterval;
        }

        // Rotate toward movement direction from pathing (fallback to target vector).
        Vector3 lookDir = agent.desiredVelocity.sqrMagnitude > 0.001f
            ? agent.desiredVelocity
            : to;
        lookDir.y = 0f;
        if (lookDir.sqrMagnitude < 0.0001f)
            return;

        Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
    }

    public void Stop()
    {
        if (agent == null)
            return;

        if (!agent.isOnNavMesh)
            return;

        agent.isStopped = true;
        agent.ResetPath();
        agent.velocity = Vector3.zero;
        hasRequestedDestination = false;
    }

    private void SnapToNavMeshIfNeeded()
    {
        if (agent == null || agent.isOnNavMesh)
            return;

        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, navMeshSnapDistance, NavMesh.AllAreas))
        {
            agent.Warp(hit.position);
        }
    }
} 
