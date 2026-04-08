using UnityEngine;

public class LarryBrain : MonoBehaviour, IStaggerable
{
    private enum LarryState
    {
        Disabled,       // Scout
        Investigate,    // Escalate (listening)
        Hunt,           // Chaos (aggressive)
        Charge          // Phase 3 commit burst
    }

    [Header("References")]
    [SerializeField] private EscalationManager escalation;
    [SerializeField] private LarryMotor motor;
    [SerializeField] private LarryVoice voice;
    [SerializeField] private Transform player;

    [Header("Hearing")]
    [Tooltip("Minimum intensity required for Larry to care.")]
    [SerializeField] private float minIntensityToReact = 0.2f;

    [Tooltip("If true, Larry only reacts if distance <= NoiseEvent.radius.")]
    [SerializeField] private bool useNoiseRadius = true;

    [Header("Behavior")]
    [Tooltip("How close Larry must get to the target point to consider it 'reached'.")]
    [SerializeField] private float arriveDistance = 1.2f;

    [Tooltip("How long Larry keeps investigating after the last noise (seconds).")]
    [SerializeField] private float investigateMemorySeconds = 6f;

    [Tooltip("How long Larry keeps hunting after last noise (seconds).")]
    [SerializeField] private float huntMemorySeconds = 12f;

    [Header("Charge (Phase 3)")]
    [SerializeField] private float chargeTriggerDistance = 10f;
    [SerializeField] private float chargeDuration = 2.0f;
    [SerializeField] private float chargeCooldown = 3.5f;
    [SerializeField] private float chargeSpeedMultiplier = 1.8f;

    [Header("Vocalization")]
    [SerializeField] private float tauntIntervalMin = 6f;
    [SerializeField] private float tauntIntervalMax = 11f;
    [SerializeField] private float closeGrowlDistance = 3.2f;
    [SerializeField] private float closeGrowlCooldown = 2.5f;

    [Header("Phase 2 - Investigate Behavior")]
    [SerializeField] private float investigateSoundIntervalMin = 8f;
    [SerializeField] private float investigateSoundIntervalMax = 15f;
    [SerializeField] private float investigatePauseChance = 0.3f; // 30% chance to pause
    [SerializeField] private float investigatePauseDuration = 2f;

    [Header("Phase 3 - Hunt Behavior")]
    [SerializeField] private float huntTauntIntervalMin = 4f;
    [SerializeField] private float huntTauntIntervalMax = 8f;
    [SerializeField] private float aggressiveGrowlDistance = 5f;

    [Header("Patrol System (Idle Behavior)")]
    [Tooltip("Waypoints Larry patrols when he has no sound to investigate. Leave empty to disable patrol.")]
    [SerializeField] private Transform[] patrolWaypoints;
    
    [Tooltip("Speed multiplier for patrol movement (relative to investigate/hunt speed)")]
    [SerializeField] private float patrolSpeedMultiplier = 0.6f;
    
    [Tooltip("How long Larry waits at each waypoint before moving to the next")]
    [SerializeField] private float patrolWaitTime = 3f;
    
    [Tooltip("If true, chooses next waypoint randomly instead of sequentially. Makes patrol unpredictable.")]
    [SerializeField] private bool useRandomPatrolOrder = false;
    
    [Tooltip("If true, patrol during Investigate phase when no sound detected")]
    [SerializeField] private bool patrolDuringInvestigate = true;
    
    [Tooltip("If true, patrol during Hunt phase when sound trail goes cold")]
    [SerializeField] private bool patrolDuringHunt = false;

    [Header("Visibility")]
    [Tooltip("Hide Larry's renderers during Scout phase (Disabled state)")]
    [SerializeField] private bool hideWhenDisabled = true;
    private Renderer[] cachedRenderers;
    private Collider[] cachedColliders;

    private LarryState state = LarryState.Disabled;

    private Vector3 lastHeardPos;
    private float lastHeardTime;
    private bool hasHeardAnything;

    private float chargeEndTime;
    private float nextChargeAllowedTime;

    private float nextTauntTime;
    private float nextCloseGrowlTime;
    private float nextInvestigateSoundTime;
    private float investigatePauseEndTime;
    private bool isPaused;
    private float staggeredUntilTime;

    // Patrol tracking
    private int currentPatrolIndex = 0;
    private int previousPatrolIndex = -1; // Track last waypoint to avoid immediate repeats
    private float patrolWaitEndTime = 0f;
    private bool isWaitingAtPatrolPoint = false;

    /// <summary>
    /// Event fired when Larry hears a noise (for UI prompts, etc).
    /// Parameters: noise source name, intensity
    /// </summary>
    public static event System.Action<string, float> OnLarryHeardNoise;

    private void Awake()
    {
        // Cache renderers and colliders for visibility/interaction toggling
        cachedRenderers = GetComponentsInChildren<Renderer>();
        cachedColliders = GetComponentsInChildren<Collider>();

        if (escalation == null)
            escalation = FindFirstObjectByType<EscalationManager>();

        if (motor == null)
            motor = GetComponent<LarryMotor>();

        if (voice == null)
            voice = GetComponent<LarryVoice>();

        if (player == null)
            player = GameObject.FindGameObjectWithTag("Player")?.transform;
    }

    private void OnEnable()
    {
        NoiseBus.OnNoiseEmitted += OnNoiseHeard;

        if (escalation != null)
        {
            escalation.OnPhaseChanged += OnPhaseChanged;
            escalation.OnHunterAware += OnHunterAware;
            escalation.OnChaseStart += OnChaseStart;
        }
    }

    private void OnDisable()
    {
        NoiseBus.OnNoiseEmitted -= OnNoiseHeard;

        if (escalation != null)
        {
            escalation.OnPhaseChanged -= OnPhaseChanged;
            escalation.OnHunterAware -= OnHunterAware;
            escalation.OnChaseStart -= OnChaseStart;
        }
    }

    private void Start()
    {
        // Initialize from current phase
        if (escalation != null && escalation.CurrentPhase != null)
            ApplyPhase(escalation.CurrentPhase);
        else
            SetState(LarryState.Disabled);

        // Ensure visibility is correct on startup (in case state didn't change)
        SetVisibility(state != LarryState.Disabled);
    }

    private void Update()
    {
        if (state == LarryState.Disabled || motor == null)
            return;

        if (Time.time < staggeredUntilTime)
        {
            motor.Stop();
            return;
        }

        // CHARGE: commit to locked target for duration
        if (state == LarryState.Charge)
        {
            motor.MoveTowards(lastHeardPos, hunting: true, speedMultiplier: chargeSpeedMultiplier);

            if (Time.time >= chargeEndTime)
                SetState(LarryState.Hunt);

            return;
        }

        // Forget after memory window (Investigate/Hunt)
        float memory = state == LarryState.Hunt ? huntMemorySeconds : investigateMemorySeconds;

        if (hasHeardAnything && Time.time - lastHeardTime > memory)
        {
            hasHeardAnything = false;
            Debug.Log("[LARRY] Lost the trail (silence).");
        }

        // ============ PHASE 2 - INVESTIGATE BEHAVIOR ============
        if (state == LarryState.Investigate)
        {
            UpdateInvestigateBehavior();
            return;
        }

        // ============ PHASE 3 - HUNT BEHAVIOR ============
        if (state == LarryState.Hunt && player != null)
        {
            UpdateHuntBehavior();
        }
    }

    public void ApplyStagger(float durationSeconds)
    {
        if (state == LarryState.Disabled)
            return;

        float duration = Mathf.Max(0f, durationSeconds);
        if (duration <= 0f)
            return;

        staggeredUntilTime = Mathf.Max(staggeredUntilTime, Time.time + duration);
        motor?.Stop();
        Debug.Log($"[LARRY] Staggered for {duration:0.00}s");
    }

    private void UpdateInvestigateBehavior()
    {
        // Check for random pause (creepy hesitation)
        if (isPaused)
        {
            if (Time.time >= investigatePauseEndTime)
            {
                isPaused = false;
            }
            else
            {
                // Just stand there menacingly
                motor.Stop();
                return;
            }
        }

        // Random chance to pause mid-movement (creepy)
        if (hasHeardAnything && Random.value < investigatePauseChance * Time.deltaTime)
        {
            isPaused = true;
            investigatePauseEndTime = Time.time + investigatePauseDuration;
            Debug.Log("[LARRY] *pauses and listens*");
            return;
        }

        // Occasional eerie sounds during investigation
        if (Time.time >= nextInvestigateSoundTime)
        {
            ScheduleNextInvestigateSound();
            voice?.PlayInvestigateSound();
        }

        // Move toward last heard position OR patrol if no sound
        if (hasHeardAnything)
        {
            motor.MoveTowards(lastHeardPos, hunting: false);

            float dist = Vector3.Distance(
                new Vector3(transform.position.x, 0f, transform.position.z),
                new Vector3(lastHeardPos.x, 0f, lastHeardPos.z)
            );

            if (dist <= arriveDistance)
            {
                // Reached sound point -> wait and listen
                motor.Stop();
            }
        }
        else if (patrolDuringInvestigate)
        {
            // PATROL when no sound detected
            PatrolBehavior();
        }
        else
        {
            motor.Stop();
        }
    }

    private void UpdateHuntBehavior()
    {
        float distToPlayer = Vector3.Distance(transform.position, player.position);

        // Close growl - more frequent in Phase 3
        if (distToPlayer <= closeGrowlDistance && Time.time >= nextCloseGrowlTime)
        {
            nextCloseGrowlTime = Time.time + closeGrowlCooldown;
            voice?.PlayCloseGrowl();
        }
        // Aggressive growl at medium range
        else if (distToPlayer <= aggressiveGrowlDistance && distToPlayer > closeGrowlDistance)
        {
            if (Time.time >= nextCloseGrowlTime)
            {
                nextCloseGrowlTime = Time.time + closeGrowlCooldown * 1.5f; // Slightly longer cooldown
                voice?.PlayCloseGrowl();
            }
        }

        // More frequent taunts during hunt
        if (Time.time >= nextTauntTime)
        {
            ScheduleNextTaunt();
            voice?.PlayChaseTaunt();
        }

        // Charge trigger
        if (Time.time >= nextChargeAllowedTime && distToPlayer <= chargeTriggerDistance)
        {
            StartCharge(player.position);
            return;
        }

        // Move toward last heard position OR patrol if trail is cold
        if (hasHeardAnything)
        {
            motor.MoveTowards(lastHeardPos, hunting: true);

            float dist = Vector3.Distance(
                new Vector3(transform.position.x, 0f, transform.position.z),
                new Vector3(lastHeardPos.x, 0f, lastHeardPos.z)
            );

            if (dist <= arriveDistance)
            {
                // Reached sound point -> hold
                motor.Stop();
            }
        }
        else if (patrolDuringHunt)
        {
            // PATROL when sound trail goes cold (aggressive patrol)
            PatrolBehavior(hunting: true);
        }
        else
        {
            motor.Stop();
        }
    }

    private void OnNoiseHeard(NoiseBus.NoiseEvent e)
    {
        if (state == LarryState.Disabled)
            return;

        if (e.intensity < minIntensityToReact)
            return;

        if (useNoiseRadius)
        {
            float dist = Vector3.Distance(transform.position, e.position);
            if (dist > e.radius)
                return;
        }

        // In Hunt/Charge, we still use noise as "last known position"
        lastHeardPos = e.position;
        lastHeardTime = Time.time;
        hasHeardAnything = true;

        // Fire event for UI prompts
        OnLarryHeardNoise?.Invoke(e.source, e.intensity);

        Debug.Log($"[LARRY] Heard noise: {e.source} (intensity={e.intensity:0.00}) -> moving to sound");
    }

    private void OnPhaseChanged(EscalationPhaseSO phase)
    {
        if (phase == null) return;
        ApplyPhase(phase);
    }

    private void OnHunterAware()
    {
        Debug.Log("[LARRY] Hunter aware signal received.");
        voice?.PlayHunterAwareOnce();
    }

    private void OnChaseStart()
    {
        Debug.Log("[LARRY] Chase start signal received.");
        voice?.PlayChaseTaunt();
        ScheduleNextTaunt();
    }

    private void ApplyPhase(EscalationPhaseSO phase)
    {
        if (phase.chaseActive)
        {
            SetState(LarryState.Hunt);
        }
        else if (phase.hunterAware)
        {
            SetState(LarryState.Investigate);
        }
        else
        {
            SetState(LarryState.Disabled);
        }
    }

    private void SetState(LarryState newState)
    {
        if (state == newState) return;

        state = newState;

        // Toggle visibility based on state
        SetVisibility(state != LarryState.Disabled);

        if (state == LarryState.Disabled)
        {
            hasHeardAnything = false;
            nextTauntTime = 0f;
            nextCloseGrowlTime = 0f;
            nextInvestigateSoundTime = 0f;
            isPaused = false;
            isWaitingAtPatrolPoint = false; // Reset patrol wait state
            motor?.Stop();
            voice?.StopAllSounds();
        }

        if (state == LarryState.Investigate)
        {
            ScheduleNextInvestigateSound();
            isPaused = false;
        }

        if (state == LarryState.Hunt)
        {
            ScheduleNextTaunt();
            isPaused = false;
        }

        Debug.Log($"[LARRY] State -> {state}");
    }

    private void StartCharge(Vector3 targetPos)
    {
        // Lock-on for charge duration
        lastHeardPos = targetPos;
        lastHeardTime = Time.time;
        hasHeardAnything = true;

        SetState(LarryState.Charge);

        chargeEndTime = Time.time + chargeDuration;
        nextChargeAllowedTime = Time.time + chargeCooldown;

        voice?.PlayChargeScream();

        Debug.Log("[LARRY] CHARGE!");
    }

    private void ScheduleNextTaunt()
    {
        // Use shorter intervals in Hunt mode
        if (state == LarryState.Hunt)
        {
            nextTauntTime = Time.time + Random.Range(huntTauntIntervalMin, huntTauntIntervalMax);
        }
        else
        {
            nextTauntTime = Time.time + Random.Range(tauntIntervalMin, tauntIntervalMax);
        }
    }

    /// <summary>
    /// Patrol behavior - Larry moves between waypoints when idle (no sound detected).
    /// </summary>
    /// <param name="hunting">If true, uses hunting speed; otherwise uses investigate speed</param>
    private void PatrolBehavior(bool hunting = false)
    {
        // No waypoints configured - do nothing
        if (patrolWaypoints == null || patrolWaypoints.Length == 0)
            return;

        // Waiting at current waypoint
        if (isWaitingAtPatrolPoint)
        {
            if (Time.time >= patrolWaitEndTime)
            {
                isWaitingAtPatrolPoint = false;
                
                // Move to next waypoint (sequential or random)
                if (useRandomPatrolOrder)
                {
                    // Random patrol - pick a random waypoint that's not the current one
                    previousPatrolIndex = currentPatrolIndex;
                    
                    if (patrolWaypoints.Length > 1)
                    {
                        // Avoid picking the same waypoint twice in a row
                        int newIndex;
                        do
                        {
                            newIndex = Random.Range(0, patrolWaypoints.Length);
                        } while (newIndex == currentPatrolIndex);
                        
                        currentPatrolIndex = newIndex;
                    }
                    
                    Debug.Log($"[LARRY] Moving to random patrol waypoint {currentPatrolIndex}");
                }
                else
                {
                    // Sequential patrol - move to next in order
                    currentPatrolIndex = (currentPatrolIndex + 1) % patrolWaypoints.Length;
                    Debug.Log($"[LARRY] Moving to patrol waypoint {currentPatrolIndex}");
                }
            }
            else
            {
                motor.Stop();
            }
            return; // Stay still while waiting
        }

        // Get current target waypoint
        Transform targetWaypoint = patrolWaypoints[currentPatrolIndex];
        if (targetWaypoint == null)
        {
            // Waypoint missing, skip to next
            if (useRandomPatrolOrder && patrolWaypoints.Length > 1)
            {
                // Pick a different random waypoint
                int newIndex;
                do
                {
                    newIndex = Random.Range(0, patrolWaypoints.Length);
                } while (newIndex == currentPatrolIndex);
                currentPatrolIndex = newIndex;
            }
            else
            {
                currentPatrolIndex = (currentPatrolIndex + 1) % patrolWaypoints.Length;
            }
            return;
        }

        // Move toward current waypoint
        motor.MoveTowards(targetWaypoint.position, hunting: hunting, speedMultiplier: patrolSpeedMultiplier);

        // Check if arrived at waypoint
        float dist = Vector3.Distance(
            new Vector3(transform.position.x, 0f, transform.position.z),
            new Vector3(targetWaypoint.position.x, 0f, targetWaypoint.position.z)
        );

        if (dist <= arriveDistance)
        {
            // Reached waypoint - wait before moving to next
            isWaitingAtPatrolPoint = true;
            patrolWaitEndTime = Time.time + patrolWaitTime;
            Debug.Log($"[LARRY] Arrived at patrol waypoint {currentPatrolIndex}, waiting {patrolWaitTime}s");
        }
    }

    private void ScheduleNextInvestigateSound()
    {
        nextInvestigateSoundTime = Time.time + Random.Range(investigateSoundIntervalMin, investigateSoundIntervalMax);
    }

    /// <summary>
    /// Show or hide Larry's renderers and disable colliders. Used to keep Larry invisible and non-lethal during Scout phase.
    /// </summary>
    private void SetVisibility(bool visible)
    {
        if (!hideWhenDisabled) return;

        foreach (var r in cachedRenderers)
        {
            if (r != null)
                r.enabled = visible;
        }

        foreach (var c in cachedColliders)
        {
            if (c != null)
                c.enabled = visible;
        }

        Debug.Log($"[LARRY] Visibility -> {(visible ? "VISIBLE" : "HIDDEN")}, Colliders -> {(visible ? "ENABLED" : "DISABLED")}");
    }

}
