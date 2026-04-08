using UnityEngine;
using UnityEngine.Audio;
using System.Collections.Generic;

/// <summary>
/// Manages environmental audio alerts during Escalate/Chaos phases.
/// Triggers floor creaks, distant rustling, pipe groans, etc. based on:
/// - Player movement
/// - Larry proximity
/// - Random intervals
/// </summary>
public class EnvironmentalAlertManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private EscalationManager escalation;
    [SerializeField] private Transform player;
    [SerializeField] private Transform larry;
    [SerializeField] private AudioMixerGroup sfxMixerGroup;

    [Header("Floor Creaks (Player Movement)")]
    [Tooltip("Clips for floor creaking when player moves")]
    [SerializeField] private AudioClip[] floorCreakClips;
    
    [Tooltip("Chance per second to play creak while moving")]
    [Range(0f, 1f)]
    [SerializeField] private float creakChancePerSecond = 0.15f;
    
    [Tooltip("Volume range for creaks")]
    [SerializeField] private Vector2 creakVolumeRange = new Vector2(0.2f, 0.4f);

    [Header("Distant Rustling (Ambient)")]
    [Tooltip("Clips for distant rustling/shuffling")]
    [SerializeField] private AudioClip[] rustlingClips;
    
    [Tooltip("Interval range for random rustling")]
    [SerializeField] private Vector2 rustlingIntervalRange = new Vector2(8f, 20f);
    
    [Tooltip("Distance range for rustling sound spawn")]
    [SerializeField] private Vector2 rustlingDistanceRange = new Vector2(10f, 25f);
    
    [Tooltip("Volume for rustling")]
    [SerializeField] private float rustlingVolume = 0.25f;

    [Header("Larry Proximity Sounds")]
    [Tooltip("Clips for when Larry is nearby (distant thuds, scraping)")]
    [SerializeField] private AudioClip[] proximityClips;
    
    [Tooltip("Distance threshold to trigger proximity sounds")]
    [SerializeField] private float proximityTriggerDistance = 15f;
    
    [Tooltip("Cooldown between proximity sounds")]
    [SerializeField] private float proximityCooldown = 8f;
    
    [Tooltip("Volume for proximity sounds")]
    [SerializeField] private float proximityVolume = 0.35f;

    [Header("Metal Stress Sounds")]
    [Tooltip("Clips for metal stress/settling (pipes, walls)")]
    [SerializeField] private AudioClip[] metalStressClips;
    
    [Tooltip("Interval range for metal stress sounds")]
    [SerializeField] private Vector2 metalStressIntervalRange = new Vector2(15f, 35f);
    
    [Tooltip("Volume for metal stress")]
    [SerializeField] private float metalStressVolume = 0.3f;

    [Header("Phase Control")]
    [Tooltip("Only active during Escalate phase")]
    [SerializeField] private bool escalatePhaseOnly = false;

    // Audio sources for different sound types
    private AudioSource creakSource;
    private AudioSource ambientSource;
    private AudioSource proximitySource;

    // Timing
    private float nextRustlingTime;
    private float nextMetalStressTime;
    private float lastProximityTime;
    private Vector3 lastPlayerPos;

    // State
    private bool isPhaseActive;
    private bool isPlayerMoving;

    private void Awake()
    {
        // Create audio sources
        creakSource = CreateAudioSource("FloorCreak", spatialBlend: 0.7f, maxDist: 10f);
        ambientSource = CreateAudioSource("Ambient", spatialBlend: 1f, maxDist: 30f);
        proximitySource = CreateAudioSource("Proximity", spatialBlend: 1f, maxDist: 25f);
    }

    private AudioSource CreateAudioSource(string name, float spatialBlend, float maxDist)
    {
        var go = new GameObject($"EnvAlert_{name}");
        go.transform.SetParent(transform);
        
        var source = go.AddComponent<AudioSource>();
        source.spatialBlend = spatialBlend;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.maxDistance = maxDist;
        source.playOnAwake = false;
        
        if (sfxMixerGroup != null)
            source.outputAudioMixerGroup = sfxMixerGroup;
        
        return source;
    }

    private void Start()
    {
        // Find references if not assigned
        if (escalation == null)
            escalation = FindFirstObjectByType<EscalationManager>();
        if (player == null)
            player = GameObject.FindGameObjectWithTag("Player")?.transform;
        if (larry == null)
            larry = FindLarry();

        // Subscribe to phase changes
        if (escalation != null)
        {
            escalation.OnPhaseChanged += OnPhaseChanged;
            if (escalation.CurrentPhase != null)
                OnPhaseChanged(escalation.CurrentPhase);
        }

        // Initialize timers
        ScheduleNextRustling();
        ScheduleNextMetalStress();

        if (player != null)
            lastPlayerPos = player.position;
    }

    private void OnDestroy()
    {
        if (escalation != null)
            escalation.OnPhaseChanged -= OnPhaseChanged;
    }

    private void OnPhaseChanged(EscalationPhaseSO phase)
    {
        if (phase == null) return;

        if (escalatePhaseOnly)
        {
            // Only active during Escalate (hunterAware but not chasing)
            isPhaseActive = phase.hunterAware && !phase.chaseActive;
        }
        else
        {
            // Active during both Escalate and Chaos
            isPhaseActive = phase.hunterAware;
        }
    }

    private void Update()
    {
        if (!isPhaseActive || player == null) return;

        // Track player movement
        UpdatePlayerMovement();

        // Floor creaks while moving
        if (isPlayerMoving)
        {
            TryPlayFloorCreak();
        }

        // Random ambient rustling
        if (Time.time >= nextRustlingTime)
        {
            PlayRustling();
            ScheduleNextRustling();
        }

        // Random metal stress
        if (Time.time >= nextMetalStressTime)
        {
            PlayMetalStress();
            ScheduleNextMetalStress();
        }

        // Larry proximity sounds
        if (larry != null)
        {
            CheckLarryProximity();
        }
    }

    private void UpdatePlayerMovement()
    {
        float moveDelta = Vector3.Distance(player.position, lastPlayerPos);
        isPlayerMoving = moveDelta > 0.01f;
        lastPlayerPos = player.position;
    }

    private void TryPlayFloorCreak()
    {
        if (floorCreakClips == null || floorCreakClips.Length == 0) return;
        if (creakSource.isPlaying) return;

        // Random chance per frame, scaled by deltaTime
        if (Random.value < creakChancePerSecond * Time.deltaTime)
        {
            AudioClip clip = floorCreakClips[Random.Range(0, floorCreakClips.Length)];
            float volume = Random.Range(creakVolumeRange.x, creakVolumeRange.y);
            
            // Play slightly offset from player
            Vector3 pos = player.position + Random.insideUnitSphere * 2f;
            pos.y = player.position.y;
            
            creakSource.transform.position = pos;
            creakSource.PlayOneShot(clip, volume);
            
            Debug.Log($"[ENV ALERT] Floor creak at {pos}");
        }
    }

    private void PlayRustling()
    {
        if (rustlingClips == null || rustlingClips.Length == 0) return;

        AudioClip clip = rustlingClips[Random.Range(0, rustlingClips.Length)];
        
        // Random position around player
        Vector2 offset2D = Random.insideUnitCircle.normalized * 
                           Random.Range(rustlingDistanceRange.x, rustlingDistanceRange.y);
        Vector3 pos = player.position + new Vector3(offset2D.x, 0f, offset2D.y);
        
        ambientSource.transform.position = pos;
        ambientSource.PlayOneShot(clip, rustlingVolume);
        
        Debug.Log($"[ENV ALERT] Rustling at {pos}");
    }

    private void PlayMetalStress()
    {
        if (metalStressClips == null || metalStressClips.Length == 0) return;

        AudioClip clip = metalStressClips[Random.Range(0, metalStressClips.Length)];
        
        // Random position around player
        Vector2 offset2D = Random.insideUnitCircle.normalized * Random.Range(8f, 20f);
        Vector3 pos = player.position + new Vector3(offset2D.x, Random.Range(-2f, 5f), offset2D.y);
        
        ambientSource.transform.position = pos;
        ambientSource.PlayOneShot(clip, metalStressVolume);
        
        Debug.Log($"[ENV ALERT] Metal stress at {pos}");
    }

    private void CheckLarryProximity()
    {
        if (proximityClips == null || proximityClips.Length == 0) return;
        if (Time.time - lastProximityTime < proximityCooldown) return;

        float distance = Vector3.Distance(larry.position, player.position);
        
        if (distance <= proximityTriggerDistance)
        {
            AudioClip clip = proximityClips[Random.Range(0, proximityClips.Length)];
            
            // Play from Larry's general direction but offset
            Vector3 dirToLarry = (larry.position - player.position).normalized;
            Vector3 pos = player.position + dirToLarry * Random.Range(5f, 10f);
            pos += Random.insideUnitSphere * 3f; // Add some uncertainty
            
            proximitySource.transform.position = pos;
            proximitySource.PlayOneShot(clip, proximityVolume);
            
            lastProximityTime = Time.time;
            
            Debug.Log($"[ENV ALERT] Larry proximity sound at {pos} (Larry dist: {distance:0.0}m)");
        }
    }

    private void ScheduleNextRustling()
    {
        nextRustlingTime = Time.time + Random.Range(rustlingIntervalRange.x, rustlingIntervalRange.y);
    }

    private void ScheduleNextMetalStress()
    {
        nextMetalStressTime = Time.time + Random.Range(metalStressIntervalRange.x, metalStressIntervalRange.y);
    }

    /// <summary>
    /// Find Larry by LarryBrain component (avoids requiring "Larry" tag).
    /// </summary>
    private Transform FindLarry()
    {
        var larryBrain = FindFirstObjectByType<LarryBrain>();
        return larryBrain != null ? larryBrain.transform : null;
    }
}
