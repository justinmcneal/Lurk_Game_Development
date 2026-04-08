using UnityEngine;
using UnityEngine.Audio;
using TMPro;
using System.Collections;

/// <summary>
/// Creates a personalized whisper effect using the player's name.
/// Uses generic whisper audio + visual text overlay for maximum creepiness.
/// No pre-recorded name clips needed.
/// </summary>
public class NameWhisperController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private OxygenManager oxygen;
    [SerializeField] private AudioMixerGroup sfxMixerGroup;

    [Header("Whisper Audio")]
    [Tooltip("Generic creepy whisper sound (breathing, hissing, etc.)")]
    [SerializeField] private AudioClip whisperClip;
    
    [Tooltip("Optional: Additional whisper layers for variety")]
    [SerializeField] private AudioClip[] additionalWhispers;
    
    [SerializeField] private float whisperVolume = 0.4f;

    [Header("Name Display (Optional)")]
    [Tooltip("If assigned, shows the player's name as creepy fading text")]
    [SerializeField] private TextMeshProUGUI nameText;
    
    [SerializeField] private CanvasGroup nameCanvasGroup;
    [SerializeField] private float textFadeInDuration = 0.5f;
    [SerializeField] private float textHoldDuration = 1.5f;
    [SerializeField] private float textFadeOutDuration = 2f;

    [Header("Trigger Settings")]
    [Tooltip("Oxygen percentages at which whispers trigger (can trigger multiple times)")]
    [SerializeField] private float[] triggerAtPercents = { 0.80f, 0.60f, 0.40f };
    
    [SerializeField] private bool fireOnce = false;

    [Header("Spatial Audio")]
    [SerializeField] private Transform player;
    [SerializeField] private float whisperDistance = 3f;
    [Tooltip("Whisper comes from behind/side of player")]
    [SerializeField] private bool positionBehindPlayer = true;

    private AudioSource whisperSource;
    private int triggersUsed;
    private bool hasFiredOnce;
    private string playerName;

    private void Awake()
    {
        // Create audio source
        whisperSource = gameObject.AddComponent<AudioSource>();
        whisperSource.playOnAwake = false;
        whisperSource.loop = false;
        whisperSource.spatialBlend = 1f; // 3D
        whisperSource.minDistance = 1f;
        whisperSource.maxDistance = 15f;
        whisperSource.rolloffMode = AudioRolloffMode.Linear;
        
        if (sfxMixerGroup != null)
            whisperSource.outputAudioMixerGroup = sfxMixerGroup;
    }

    private void Start()
    {
        if (oxygen == null)
            oxygen = FindFirstObjectByType<OxygenManager>();

        if (player == null)
            player = GameObject.FindGameObjectWithTag("Player")?.transform;

        // Get player name from various sources
        playerName = GetPlayerName();

        // Hide name text initially
        if (nameCanvasGroup != null)
            nameCanvasGroup.alpha = 0f;

        if (nameText != null)
            nameText.text = "";

        Debug.Log($"[NameWhisper] Initialized with player name: '{playerName}'");
    }

    private void Update()
    {
        if (oxygen == null) return;
        if (fireOnce && hasFiredOnce) return;
        if (triggersUsed >= triggerAtPercents.Length) return;

        float percent = oxygen.OxygenPercentRemaining;

        // Check if we should trigger
        if (percent <= triggerAtPercents[triggersUsed])
        {
            triggersUsed++;
            TriggerWhisper();

            if (fireOnce)
                hasFiredOnce = true;
        }
    }

    /// <summary>
    /// Manually trigger a whisper effect.
    /// </summary>
    public void TriggerWhisper()
    {
        StartCoroutine(WhisperRoutine());
    }

    private IEnumerator WhisperRoutine()
    {
        // Position the whisper source
        if (player != null && positionBehindPlayer)
        {
            Vector3 behindPlayer = player.position - player.forward * whisperDistance;
            behindPlayer += player.right * Random.Range(-2f, 2f); // Slight side offset
            transform.position = behindPlayer;
        }
        else if (player != null)
        {
            // Random position around player
            Vector3 offset = Random.insideUnitSphere * whisperDistance;
            offset.y = 0;
            transform.position = player.position + offset;
        }

        // Play whisper audio
        if (whisperClip != null)
        {
            whisperSource.PlayOneShot(whisperClip, whisperVolume);
        }

        // Play additional whisper layer
        if (additionalWhispers != null && additionalWhispers.Length > 0)
        {
            int idx = Random.Range(0, additionalWhispers.Length);
            if (additionalWhispers[idx] != null)
            {
                yield return new WaitForSeconds(0.2f);
                whisperSource.PlayOneShot(additionalWhispers[idx], whisperVolume * 0.7f);
            }
        }

        // Show player name as creepy text overlay
        if (nameText != null && nameCanvasGroup != null && !string.IsNullOrEmpty(playerName))
        {
            yield return StartCoroutine(ShowNameText());
        }

        Debug.Log($"[NameWhisper] Whispered '{playerName}'");
    }

    private IEnumerator ShowNameText()
    {
        // Set the text with horror styling
        nameText.text = FormatCreepyText(playerName);

        // Fade in
        float elapsed = 0f;
        while (elapsed < textFadeInDuration)
        {
            nameCanvasGroup.alpha = Mathf.Lerp(0f, 1f, elapsed / textFadeInDuration);
            elapsed += Time.deltaTime;
            yield return null;
        }
        nameCanvasGroup.alpha = 1f;

        // Hold
        yield return new WaitForSeconds(textHoldDuration);

        // Fade out
        elapsed = 0f;
        while (elapsed < textFadeOutDuration)
        {
            nameCanvasGroup.alpha = Mathf.Lerp(1f, 0f, elapsed / textFadeOutDuration);
            elapsed += Time.deltaTime;
            yield return null;
        }
        nameCanvasGroup.alpha = 0f;
        nameText.text = "";
    }

    private string FormatCreepyText(string name)
    {
        // Random creepy formats
        string[] formats = {
            "{0}...",
            "{0}",
            "...{0}...",
            "{0}... I see you",
            "Hello, {0}",
            "{0}... come here",
            "{0}... where are you?",
            "Found you, {0}"
        };

        string format = formats[Random.Range(0, formats.Length)];
        return string.Format(format, name).ToLower();
    }

    private string GetPlayerName()
    {
        // Priority 1: Get from AuthService (your auth system)
        if (AuthService.Instance != null && AuthService.Instance.CurrentUser != null)
        {
            // Prefer displayName, fallback to username
            string displayName = AuthService.Instance.CurrentUser.displayName;
            if (!string.IsNullOrEmpty(displayName))
                return displayName;

            string username = AuthService.Instance.CurrentUser.username;
            if (!string.IsNullOrEmpty(username))
                return username;
        }

        // Priority 2: Check PlayerPrefs (manual override or cached)
        string name = PlayerPrefs.GetString("PlayerName", "");
        if (!string.IsNullOrEmpty(name))
            return name;

        // Priority 3: System username (development fallback)
        name = System.Environment.UserName;
        if (!string.IsNullOrEmpty(name))
            return name;

        // Fallback: Generic creepy address
        return "you";
    }

    /// <summary>
    /// Set the player name manually (call from your auth system).
    /// </summary>
    public void SetPlayerName(string name)
    {
        playerName = name;
        PlayerPrefs.SetString("PlayerName", name);
    }
}
