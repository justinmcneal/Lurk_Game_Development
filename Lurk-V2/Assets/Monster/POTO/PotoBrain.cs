using UnityEngine;
using UnityEngine.AI;

public class PotoBrain : MonoBehaviour, IStaggerable
{
    private enum PotoState
    {
        Dormant,
        Idle,
        Hunt
    }

    [Header("References")]
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private Transform player;
    [SerializeField] private EscalationManager escalation;

    [Header("Activation")]
    [Tooltip("If true, Poto stays dormant until escalation says hunter-aware or chase-active.")]
    [SerializeField] private bool useEscalationActivation = true;
    [SerializeField] private bool hideWhenDormant = true;

    [Header("Vision")]
    [SerializeField] private float visionRange = 55f;
    [SerializeField, Range(10f, 180f)] private float viewAngle = 110f;
    [SerializeField] private LayerMask lineOfSightMask = ~0;
    [SerializeField] private float eyeHeightOffset = 1.6f;
    [SerializeField] private float loseSightGraceSeconds = 1.2f;

    [Header("Movement")]
    [SerializeField] private float idleWanderRadius = 8f;
    [SerializeField] private float idleWanderInterval = 0.9f;
    [SerializeField] private float idleMinWanderDistance = 2f;
    [SerializeField] private float arriveDistance = 1.5f;

    [Header("Patrol Waypoints (Larry-Style)")]
    [SerializeField] private Transform[] patrolWaypoints;
    [SerializeField] private Transform patrolWaypointRoot;
    [SerializeField] private bool usePatrolWaypointRootChildren = true;
    [SerializeField] private bool patrolDuringIdle = true;
    [SerializeField] private bool idleWanderUsesHuntSpeed = true;
    [SerializeField] private bool patrolUsesHuntSpeed = true;
    [SerializeField] private bool useRandomPatrolOrder = true;
    [SerializeField] private bool pauseAtPatrolWaypoints = false;
    [SerializeField] private float patrolWaitTime = 0.25f;
    [SerializeField] private float patrolSpeedMultiplier = 1f;
    [SerializeField] private float roamingSpeedMultiplier = 1.7f;

    [Header("Chaos Chase")]
    [SerializeField] private bool forceDirectChaseInChaos = true;
    [SerializeField] private float huntSpeedMultiplier = 1.25f;
    [SerializeField] private float chaosChaseSpeedMultiplier = 1.25f;

    [Header("Speed Tuning (Map Scale)")]
    [SerializeField] private float minimumHuntAgentSpeed = 8f;
    [SerializeField] private float minimumChaosAgentSpeed = 9f;
    [SerializeField] private bool matchPlayerSprintSpeed = true;
    [SerializeField] private float speedVsPlayerSprint = 1.15f;
    [SerializeField] private float accelerationTime = 0.2f;
    [SerializeField] private float angularSpeed = 540f;
    [SerializeField] private bool disableAutoBraking = true;

    [Header("NavMesh Safety")]
    [SerializeField] private float navMeshSnapDistance = 6f;
    [SerializeField] private float destinationUpdateInterval = 0.08f;
    [SerializeField] private float destinationRepathThreshold = 0.2f;

    [Header("Teleport Ambush (No Vents)")]
    [SerializeField] private bool enableTeleportAmbush = true;
    [SerializeField] private float teleportCooldown = 10f;
    [SerializeField] private float minTeleportDistanceFromPlayer = 7f;
    [SerializeField] private float maxTeleportDistanceFromPlayer = 16f;
    [SerializeField] private float teleportProbeRadius = 5f;
    [SerializeField] private float teleportBehindBias = 0.75f;
    [SerializeField] private int teleportProbeAttempts = 8;

    [Header("Counterplay")]
    [Tooltip("Remote stun works via IStaggerable. No noise/decoy reactions are used.")]
    [SerializeField] private float staggerRecoverDelay = 0f;

    private PotoState state = PotoState.Dormant;
    private Vector3 lastKnownPlayerPos;
    private float lastSeenPlayerTime = -999f;
    private float nextIdleWanderTime;
    private float nextTeleportTime;
    private float staggeredUntilTime;
    private Renderer[] cachedRenderers;
    private Collider[] cachedColliders;
    private Vector3 lastRequestedDestination;
    private float nextDestinationUpdateTime;
    private bool hasRequestedDestination;
    private bool isWaitingAtPatrolPoint;
    private float patrolWaitEndTime;
    private int currentPatrolIndex;
    private int baseAgentAreaMask = NavMesh.AllAreas;
    private float baseAgentSpeed = 3.5f;
    private PlayerController cachedPlayerController;
    private bool isChaosPhase;

    private void Awake()
    {
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        cachedColliders = GetComponentsInChildren<Collider>(true);

        if (agent == null) agent = GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            baseAgentAreaMask = agent.areaMask;
            baseAgentSpeed = Mathf.Max(0.5f, agent.speed);
            if (disableAutoBraking)
                agent.autoBraking = false;
            if (angularSpeed > 0f)
                agent.angularSpeed = angularSpeed;
        }

        TryPopulatePatrolWaypointsFromRoot();

        if (escalation == null) escalation = FindFirstObjectByType<EscalationManager>();
        if (player == null) player = GameObject.FindGameObjectWithTag("Player")?.transform;
        if (player != null)
            cachedPlayerController = player.GetComponentInParent<PlayerController>();
    }

    private void OnEnable()
    {
        if (escalation != null)
            escalation.OnPhaseChanged += OnPhaseChanged;

        EnsureAgentOnNavMesh();
    }

    private void OnDisable()
    {
        if (escalation != null)
            escalation.OnPhaseChanged -= OnPhaseChanged;
    }

    private void Start()
    {
        if (!useEscalationActivation || escalation == null || escalation.CurrentPhase == null)
        {
            SetState(PotoState.Idle);
            return;
        }

        ApplyPhase(escalation.CurrentPhase);
        ApplyDormantPresentation();
    }

    private void Update()
    {
        if (agent == null || player == null || state == PotoState.Dormant)
            return;

        if (!EnsureAgentOnNavMesh())
            return;

        if (Time.time < staggeredUntilTime)
        {
            agent.isStopped = true;
            return;
        }

        agent.isStopped = false;

        if (isChaosPhase && forceDirectChaseInChaos)
        {
            lastKnownPlayerPos = player.position;
            lastSeenPlayerTime = Time.time;
            if (state != PotoState.Hunt)
                SetState(PotoState.Hunt);
        }

        bool seesPlayerNow = CanSeePlayer(out Vector3 seenPos);
        if (seesPlayerNow)
        {
            lastKnownPlayerPos = seenPos;
            lastSeenPlayerTime = Time.time;
            SetState(PotoState.Hunt);
        }

        if (state == PotoState.Hunt)
        {
            UpdateHunt();
        }
        else
        {
            UpdateIdle();
        }
    }

    public void ApplyStagger(float durationSeconds)
    {
        float duration = Mathf.Max(0f, durationSeconds + staggerRecoverDelay);
        if (duration <= 0f)
            return;

        staggeredUntilTime = Mathf.Max(staggeredUntilTime, Time.time + duration);
        if (agent != null)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        Debug.Log($"[POTO] Staggered for {duration:0.00}s");
    }

    private void UpdateIdle()
    {
        if (patrolDuringIdle && patrolWaypoints != null && patrolWaypoints.Length > 0)
        {
            PatrolBehavior();
            return;
        }

        if (Time.time < nextIdleWanderTime)
            return;

        nextIdleWanderTime = Time.time + Mathf.Max(0.5f, idleWanderInterval);
        if (TryPickPointNear(transform.position, Mathf.Max(2f, idleWanderRadius), out Vector3 target, Mathf.Max(0.5f, idleMinWanderDistance)))
        {
            float wanderSpeedMultiplier = idleWanderUsesHuntSpeed
                ? GetCurrentRoamSpeedMultiplier()
                : 1f;
            MoveTowardsPoint(target, wanderSpeedMultiplier);
        }
    }

    private void UpdateHunt()
    {
        if (isChaosPhase && forceDirectChaseInChaos)
        {
            // In chaos, keep hard pressure on player even without vision lock.
            lastKnownPlayerPos = player.position;
            lastSeenPlayerTime = Time.time;

            float chaosDistToPlayer = Vector3.Distance(transform.position, player.position);
            if (chaosDistToPlayer > arriveDistance * 0.5f)
                MoveTowardsPoint(player.position, Mathf.Max(1f, chaosChaseSpeedMultiplier));
            else
                MoveTowardsPoint(player.position, Mathf.Max(1f, chaosChaseSpeedMultiplier));

            if (enableTeleportAmbush && Time.time >= nextTeleportTime)
            {
                if (TryTeleportAmbush())
                    nextTeleportTime = Time.time + Mathf.Max(0.5f, teleportCooldown);
            }

            return;
        }

        // Lost visual lock for too long -> drop to idle.
        if (Time.time - lastSeenPlayerTime > loseSightGraceSeconds)
        {
            SetState(PotoState.Idle);
            return;
        }

        float distToLastKnown = Vector3.Distance(transform.position, lastKnownPlayerPos);
        if (distToLastKnown > arriveDistance)
            MoveTowardsPoint(lastKnownPlayerPos, Mathf.Max(0.1f, huntSpeedMultiplier));
        else
            StopMovement();

        // Free teleport ambush without vent dependency.
        if (enableTeleportAmbush && Time.time >= nextTeleportTime)
        {
            if (TryTeleportAmbush())
            {
                nextTeleportTime = Time.time + Mathf.Max(0.5f, teleportCooldown);
            }
        }
    }

    private bool TryTeleportAmbush()
    {
        Vector3 toPoto = (transform.position - player.position);
        toPoto.y = 0f;
        Vector3 away = toPoto.sqrMagnitude > 0.0001f ? toPoto.normalized : -player.forward;

        // Bias teleport positions behind player to create ambush pressure.
        Vector3 preferredDir = Vector3.Slerp(player.forward, away, Mathf.Clamp01(teleportBehindBias)).normalized;

        for (int i = 0; i < Mathf.Max(1, teleportProbeAttempts); i++)
        {
            Vector3 randomDir = Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * preferredDir;
            float dist = Random.Range(minTeleportDistanceFromPlayer, maxTeleportDistanceFromPlayer);
            Vector3 probe = player.position + randomDir * dist;

            if (!TryPickPointNear(probe, teleportProbeRadius, out Vector3 navPos))
                continue;

            float playerDist = Vector3.Distance(player.position, navPos);
            if (playerDist < minTeleportDistanceFromPlayer || playerDist > maxTeleportDistanceFromPlayer + teleportProbeRadius)
                continue;

            agent.Warp(navPos);
            MoveTowardsPoint(lastKnownPlayerPos, GetCurrentHuntSpeedMultiplier());
            Debug.Log("[POTO] Teleport ambush!");
            return true;
        }

        return false;
    }

    private bool CanSeePlayer(out Vector3 playerPos)
    {
        playerPos = player.position;

        Vector3 origin = transform.position + Vector3.up * eyeHeightOffset;
        Vector3 target = player.position + Vector3.up * eyeHeightOffset;
        Vector3 toTarget = target - origin;

        float dist = toTarget.magnitude;
        if (dist > visionRange || dist <= 0.001f)
            return false;

        Vector3 dir = toTarget / dist;
        float angle = Vector3.Angle(transform.forward, dir);
        if (angle > viewAngle * 0.5f)
            return false;

        if (Physics.Raycast(origin, dir, out RaycastHit hit, dist, lineOfSightMask, QueryTriggerInteraction.Ignore))
        {
            return hit.transform == player || hit.transform.IsChildOf(player);
        }

        return false;
    }

    private bool TryPickPointNear(Vector3 center, float radius, out Vector3 result, float minDistanceFromCenter = 0f)
    {
        float safeRadius = Mathf.Max(1f, radius);
        float safeMinDistance = Mathf.Clamp(minDistanceFromCenter, 0f, safeRadius * 0.95f);

        // Try random offsets first so idle movement actually roams.
        for (int i = 0; i < 12; i++)
        {
            Vector2 circle = Random.insideUnitCircle.normalized * Random.Range(safeMinDistance, safeRadius);
            Vector3 probe = center + new Vector3(circle.x, 0f, circle.y);
            if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, Mathf.Max(1f, safeRadius * 0.5f), NavMesh.AllAreas))
                continue;

            Vector3 planarDelta = hit.position - center;
            planarDelta.y = 0f;
            if (planarDelta.magnitude < safeMinDistance)
                continue;

            result = hit.position;
            return true;
        }

        if (NavMesh.SamplePosition(center, out NavMeshHit nearHit, safeRadius, NavMesh.AllAreas))
        {
            result = nearHit.position;
            return true;
        }

        // Last fallback: random probes around center.
        for (int i = 0; i < 6; i++)
        {
            Vector2 circle = Random.insideUnitCircle * safeRadius;
            Vector3 probe = center + new Vector3(circle.x, 0f, circle.y);
            if (NavMesh.SamplePosition(probe, out NavMeshHit hit, safeRadius, NavMesh.AllAreas))
            {
                result = hit.position;
                return true;
            }
        }

        result = center;
        return false;
    }

    private void OnPhaseChanged(EscalationPhaseSO phase)
    {
        ApplyPhase(phase);
    }

    private void ApplyPhase(EscalationPhaseSO phase)
    {
        if (!useEscalationActivation)
        {
            isChaosPhase = false;
            SetState(PotoState.Idle);
            return;
        }

        if (phase == null)
        {
            isChaosPhase = false;
            SetState(PotoState.Dormant);
            return;
        }

        isChaosPhase = IsChaosPhase(phase);
        bool shouldActivate = ShouldActivateFromPhase(phase);

        if (shouldActivate)
            SetState(PotoState.Idle);
        else
            SetState(PotoState.Dormant);
    }

    private static bool ShouldActivateFromPhase(EscalationPhaseSO phase)
    {
        if (phase == null)
            return false;

        if (phase.hunterAware || phase.chaseActive)
            return true;

        string phaseName = phase.phaseName;
        if (string.IsNullOrWhiteSpace(phaseName))
            return false;

        // Fallback for scenes/assets where flags are not wired correctly.
        if (phaseName.IndexOf("escalat", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (phaseName.IndexOf("chaos", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (phaseName.IndexOf("hunt", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (phaseName.IndexOf("chase", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        return false;
    }

    private static bool IsChaosPhase(EscalationPhaseSO phase)
    {
        if (phase == null)
            return false;

        if (phase.chaseActive)
            return true;

        string phaseName = phase.phaseName;
        if (string.IsNullOrWhiteSpace(phaseName))
            return false;

        if (phaseName.IndexOf("chaos", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        if (phaseName.IndexOf("chase", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        return false;
    }

    private void SetState(PotoState next)
    {
        state = next;
        if (agent != null)
        {
            if (state == PotoState.Dormant)
            {
                StopMovement();
                isWaitingAtPatrolPoint = false;
            }
            else
            {
                agent.isStopped = false;
            }
        }

        ApplyDormantPresentation();
    }

    public void Configure(Transform playerRef)
    {
        player = playerRef;
    }

    private void ApplyDormantPresentation()
    {
        if (!hideWhenDormant)
            return;

        bool shouldShow = state != PotoState.Dormant;

        if (cachedRenderers != null)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                Renderer renderer = cachedRenderers[i];
                if (renderer != null)
                    renderer.enabled = shouldShow;
            }
        }

        if (cachedColliders != null)
        {
            for (int i = 0; i < cachedColliders.Length; i++)
            {
                Collider col = cachedColliders[i];
                if (col != null)
                    col.enabled = shouldShow;
            }
        }
    }

    private void PatrolBehavior()
    {
        if (patrolWaypoints == null || patrolWaypoints.Length == 0)
            return;

        if (isWaitingAtPatrolPoint)
        {
            if (pauseAtPatrolWaypoints && Time.time < patrolWaitEndTime)
            {
                StopMovement();
                return;
            }

            isWaitingAtPatrolPoint = false;
            MoveToNextPatrolIndex();
        }

        if (currentPatrolIndex < 0 || currentPatrolIndex >= patrolWaypoints.Length)
            currentPatrolIndex = 0;

        Transform targetWaypoint = patrolWaypoints[currentPatrolIndex];
        if (targetWaypoint == null)
        {
            MoveToNextPatrolIndex();
            return;
        }

        float speedMultiplier = patrolUsesHuntSpeed
            ? GetCurrentRoamSpeedMultiplier()
            : Mathf.Max(0.1f, patrolSpeedMultiplier);
        MoveTowardsPoint(targetWaypoint.position, speedMultiplier);

        float dist = Vector3.Distance(
            new Vector3(transform.position.x, 0f, transform.position.z),
            new Vector3(targetWaypoint.position.x, 0f, targetWaypoint.position.z));

        if (dist <= arriveDistance)
        {
            if (pauseAtPatrolWaypoints && patrolWaitTime > 0f)
            {
                isWaitingAtPatrolPoint = true;
                patrolWaitEndTime = Time.time + Mathf.Max(0f, patrolWaitTime);
            }
            else
            {
                MoveToNextPatrolIndex();
            }
        }
    }

    private void MoveToNextPatrolIndex()
    {
        if (patrolWaypoints == null || patrolWaypoints.Length == 0)
            return;

        if (useRandomPatrolOrder && patrolWaypoints.Length > 1)
        {
            int nextIndex = currentPatrolIndex;
            while (nextIndex == currentPatrolIndex)
                nextIndex = Random.Range(0, patrolWaypoints.Length);
            currentPatrolIndex = nextIndex;
            return;
        }

        currentPatrolIndex = (currentPatrolIndex + 1) % patrolWaypoints.Length;
    }

    private void MoveTowardsPoint(Vector3 target, float speedMultiplier)
    {
        if (agent == null)
            return;

        if (!EnsureAgentOnNavMesh())
            return;

        agent.isStopped = false;
        agent.speed = Mathf.Max(0.5f, baseAgentSpeed * Mathf.Max(0.1f, speedMultiplier));
        if (disableAutoBraking)
            agent.autoBraking = false;
        if (angularSpeed > 0f)
            agent.angularSpeed = angularSpeed;

        float safeAccelTime = Mathf.Max(0.05f, accelerationTime);
        agent.acceleration = Mathf.Max(8f, agent.speed / safeAccelTime);

        bool shouldUpdateDestination =
            Time.time >= nextDestinationUpdateTime &&
            (!hasRequestedDestination ||
             (lastRequestedDestination - target).sqrMagnitude >= destinationRepathThreshold * destinationRepathThreshold);

        if (!shouldUpdateDestination)
            return;

        if (!NavMesh.SamplePosition(target, out NavMeshHit navHit, Mathf.Max(1f, idleWanderRadius), baseAgentAreaMask))
            return;

        agent.SetDestination(navHit.position);
        lastRequestedDestination = navHit.position;
        hasRequestedDestination = true;
        nextDestinationUpdateTime = Time.time + Mathf.Max(0.02f, destinationUpdateInterval);
    }

    private float GetCurrentHuntSpeedMultiplier()
    {
        bool chaosLike = isChaosPhase && forceDirectChaseInChaos;
        float configuredMultiplier = chaosLike ? chaosChaseSpeedMultiplier : huntSpeedMultiplier;
        float multiplier = Mathf.Max(0.1f, configuredMultiplier);

        float absoluteFloor = chaosLike ? minimumChaosAgentSpeed : minimumHuntAgentSpeed;
        if (matchPlayerSprintSpeed)
        {
            if (cachedPlayerController == null && player != null)
                cachedPlayerController = player.GetComponentInParent<PlayerController>();

            if (cachedPlayerController != null)
                absoluteFloor = Mathf.Max(absoluteFloor, cachedPlayerController.sprintSpeed * Mathf.Max(0.1f, speedVsPlayerSprint));
        }

        if (baseAgentSpeed > 0.01f)
            multiplier = Mathf.Max(multiplier, absoluteFloor / baseAgentSpeed);

        return multiplier;
    }

    private float GetCurrentRoamSpeedMultiplier()
    {
        return Mathf.Max(0.1f, GetCurrentHuntSpeedMultiplier() * Mathf.Max(0.1f, roamingSpeedMultiplier));
    }

    private void StopMovement()
    {
        if (agent == null)
            return;
        if (!agent.isOnNavMesh)
            return;

        agent.isStopped = true;
        agent.ResetPath();
        hasRequestedDestination = false;
    }

    private bool EnsureAgentOnNavMesh()
    {
        if (agent == null)
            return false;

        if (agent.isOnNavMesh)
            return true;

        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, Mathf.Max(0.5f, navMeshSnapDistance), baseAgentAreaMask))
        {
            agent.Warp(hit.position);
            return agent.isOnNavMesh;
        }

        return false;
    }

    private void TryPopulatePatrolWaypointsFromRoot()
    {
        if (!usePatrolWaypointRootChildren || patrolWaypointRoot == null)
            return;

        int childCount = patrolWaypointRoot.childCount;
        if (childCount <= 0)
            return;

        Transform[] children = new Transform[childCount];
        int count = 0;

        for (int i = 0; i < childCount; i++)
        {
            Transform child = patrolWaypointRoot.GetChild(i);
            if (child == null)
                continue;

            children[count] = child;
            count++;
        }

        if (count <= 0)
            return;

        if (count != children.Length)
        {
            Transform[] compact = new Transform[count];
            for (int i = 0; i < count; i++)
                compact[i] = children[i];
            patrolWaypoints = compact;
            return;
        }

        patrolWaypoints = children;
    }
}
