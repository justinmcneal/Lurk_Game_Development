using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Creates deliberate audio misdirection during Escalate/Chaos phases.
/// Plays phantom sounds from the wrong direction to confuse the player.
/// Examples: footsteps from the opposite direction of Larry, breathing behind player, etc.
/// </summary>
public class AudioMisdirectionController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private EscalationManager escalation;
    [SerializeField] private Transform player;
    [SerializeField] private Transform larry;
    [SerializeField] private AudioMixerGroup sfxMixerGroup;

    [Header("Phantom Footsteps")]
    [Tooltip("Footstep sounds to play from wrong directions")]
    [SerializeField] private AudioClip[] phantomFootstepClips;
    
    [Tooltip("Chance per second to trigger phantom footsteps")]
    [Range(0f, 0.5f)]
    [SerializeField] private float phantomFootstepChance = 0.05f;
    
    [Tooltip("Volume for phantom footsteps")]
    [SerializeField] private float phantomFootstepVolume = 0.25f;
    
    [Tooltip("Distance from player for phantom sounds")]
    [SerializeField] private float phantomDistance = 8f;

    [Header("Opposite Direction Sounds")]
    [Tooltip("Clips for sounds that play opposite of Larry's position")]
    [SerializeField] private AudioClip[] oppositeDirectionClips;
    
    [Tooltip("Chance to play opposite sound when Larry makes noise")]
    [Range(0f, 1f)]
    [SerializeField] private float oppositeChance = 0.3f;
    
    [Tooltip("Volume for opposite direction sounds")]
    [SerializeField] private float oppositeVolume = 0.3f;

    [Header("Behind Player Sounds")]
    [Tooltip("Creepy sounds that always play behind the player")]
    [SerializeField] private AudioClip[] behindPlayerClips;
    
    [Tooltip("Interval range for behind-player sounds")]
    [SerializeField] private Vector2 behindIntervalRange = new Vector2(20f, 45f);
    
    [Tooltip("Volume for behind sounds")]
    [SerializeField] private float behindVolume = 0.2f;
    
    [Tooltip("Distance behind player")]
    [SerializeField] private float behindDistance = 5f;

    [Header("Distant Mimicry")]
    [Tooltip("Mimics Larry's sounds but from a different location")]
    [SerializeField] private AudioClip[] mimicryClips;
    
    [Tooltip("Chance to trigger mimicry when Larry vocalizes")]
    [Range(0f, 0.5f)]
    [SerializeField] private float mimicryChance = 0.15f;
    
    [Tooltip("Volume for mimicry (quieter = more distant)")]
    [SerializeField] private float mimicryVolume = 0.15f;

    [Header("Phase Settings")]
    [Tooltip("Misdirection intensity multiplier in Chaos phase")]
    [SerializeField] private float chaosIntensityMultiplier = 1.5f;

    // Audio sources
    private AudioSource phantomSource;
    private AudioSource oppositeSource;
    private AudioSource behindSource;
    private AudioSource mimicrySource;

    // Timing
    private float nextBehindTime;
    private float lastPhantomTime;

    // State
    private bool isPhaseActive;
    private bool isChaosPhase;

    private void Awake()
    {
        phantomSource = CreateAudioSource("Phantom", 1f, 15f);
        oppositeSource = CreateAudioSource("Opposite", 1f, 20f);
        behindSource = CreateAudioSource("Behind", 0.9f, 12f);
        mimicrySource = CreateAudioSource("Mimicry", 1f, 30f);
    }

    private AudioSource CreateAudioSource(string name, float spatialBlend, float maxDist)
    {
        var go = new GameObject($"Misdirect_{name}");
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
        // Find references
        if (escalation == null)
            escalation = FindFirstObjectByType<EscalationManager>();
        if (player == null)
            player = GameObject.FindGameObjectWithTag("Player")?.transform;
        if (larry == null)
            larry = FindLarry();

        // Subscribe to events
        if (escalation != null)
        {
            escalation.OnPhaseChanged += OnPhaseChanged;
            if (escalation.CurrentPhase != null)
                OnPhaseChanged(escalation.CurrentPhase);
        }

        // Subscribe to Larry hearing events to trigger opposite sounds
        LarryBrain.OnLarryHeardNoise += OnLarryHeardNoise;

        // Schedule first behind-player sound
        ScheduleNextBehindSound();
    }

    private void OnDestroy()
    {
        if (escalation != null)
            escalation.OnPhaseChanged -= OnPhaseChanged;
        
        LarryBrain.OnLarryHeardNoise -= OnLarryHeardNoise;
    }

    private void OnPhaseChanged(EscalationPhaseSO phase)
    {
        if (phase == null) return;
        
        isPhaseActive = phase.hunterAware;
        isChaosPhase = phase.chaseActive;
    }

    private void OnLarryHeardNoise(string source, float intensity)
    {
        if (!isPhaseActive) return;
        if (larry == null || player == null) return;

        // Chance to play a sound from opposite direction of Larry
        float chance = oppositeChance * (isChaosPhase ? chaosIntensityMultiplier : 1f);
        
        if (Random.value < chance)
        {
            PlayOppositeDirectionSound();
        }
    }

    private void Update()
    {
        if (!isPhaseActive || player == null) return;

        // Phantom footsteps
        TryPlayPhantomFootsteps();

        // Behind-player sounds
        if (Time.time >= nextBehindTime)
        {
            PlayBehindSound();
            ScheduleNextBehindSound();
        }
    }

    private void TryPlayPhantomFootsteps()
    {
        if (phantomFootstepClips == null || phantomFootstepClips.Length == 0) return;
        if (phantomSource.isPlaying) return;
        if (Time.time - lastPhantomTime < 3f) return; // Cooldown

        float chance = phantomFootstepChance * (isChaosPhase ? chaosIntensityMultiplier : 1f);
        
        if (Random.value < chance * Time.deltaTime)
        {
            // Random direction around player (not where Larry is)
            Vector3 randomDir = GetRandomDirectionAwayFromLarry();
            Vector3 pos = player.position + randomDir * phantomDistance;
            
            AudioClip clip = phantomFootstepClips[Random.Range(0, phantomFootstepClips.Length)];
            
            phantomSource.transform.position = pos;
            phantomSource.PlayOneShot(clip, phantomFootstepVolume);
            lastPhantomTime = Time.time;
            
            Debug.Log($"[MISDIRECT] Phantom footsteps at {pos}");
        }
    }

    private Vector3 GetRandomDirectionAwayFromLarry()
    {
        if (larry == null)
        {
            // Random direction if no Larry
            return new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized;
        }

        // Get direction to Larry
        Vector3 toLarry = (larry.position - player.position).normalized;
        toLarry.y = 0f;

        // 50% chance: opposite direction, 50% chance: perpendicular
        if (Random.value < 0.5f)
        {
            // Opposite direction
            return -toLarry;
        }
        else
        {
            // Perpendicular (left or right)
            Vector3 perp = Vector3.Cross(toLarry, Vector3.up);
            return Random.value < 0.5f ? perp : -perp;
        }
    }

    private void PlayOppositeDirectionSound()
    {
        if (oppositeDirectionClips == null || oppositeDirectionClips.Length == 0) return;
        if (larry == null || player == null) return;

        // Position opposite of Larry
        Vector3 toLarry = (larry.position - player.position).normalized;
        Vector3 opposite = player.position - toLarry * phantomDistance;
        opposite += Random.insideUnitSphere * 2f; // Add uncertainty
        opposite.y = player.position.y;

        AudioClip clip = oppositeDirectionClips[Random.Range(0, oppositeDirectionClips.Length)];
        
        oppositeSource.transform.position = opposite;
        oppositeSource.PlayOneShot(clip, oppositeVolume);
        
        Debug.Log($"[MISDIRECT] Opposite direction sound at {opposite} (Larry is at {larry.position})");
    }

    private void PlayBehindSound()
    {
        if (behindPlayerClips == null || behindPlayerClips.Length == 0) return;
        if (player == null) return;

        // Get camera/player forward direction
        Camera cam = Camera.main;
        Vector3 forward = cam != null ? cam.transform.forward : player.forward;
        forward.y = 0f;
        forward.Normalize();

        // Position behind player
        Vector3 behind = player.position - forward * behindDistance;
        behind += Random.insideUnitSphere * 1.5f;
        behind.y = player.position.y;

        AudioClip clip = behindPlayerClips[Random.Range(0, behindPlayerClips.Length)];
        
        behindSource.transform.position = behind;
        behindSource.PlayOneShot(clip, behindVolume);
        
        Debug.Log($"[MISDIRECT] Behind player sound at {behind}");
    }

    private void ScheduleNextBehindSound()
    {
        float interval = Random.Range(behindIntervalRange.x, behindIntervalRange.y);
        
        // Faster in Chaos phase
        if (isChaosPhase)
            interval /= chaosIntensityMultiplier;
        
        nextBehindTime = Time.time + interval;
    }

    /// <summary>
    /// Play a mimicry sound that imitates Larry from a different location.
    /// Call this from LarryVoice when Larry vocalizes.
    /// </summary>
    public void TryPlayMimicry(Vector3 larryPosition)
    {
        if (!isPhaseActive) return;
        if (mimicryClips == null || mimicryClips.Length == 0) return;
        if (player == null) return;

        if (Random.value < mimicryChance)
        {
            // Random position away from both player and Larry
            Vector3 randomDir = GetRandomDirectionAwayFromLarry();
            Vector3 pos = player.position + randomDir * Random.Range(15f, 30f);
            pos.y = player.position.y;

            AudioClip clip = mimicryClips[Random.Range(0, mimicryClips.Length)];
            
            mimicrySource.transform.position = pos;
            mimicrySource.PlayOneShot(clip, mimicryVolume);
            
            Debug.Log($"[MISDIRECT] Mimicry sound at {pos}");
        }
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
