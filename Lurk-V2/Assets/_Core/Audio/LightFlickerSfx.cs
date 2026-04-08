using UnityEngine;
using UnityEngine.Audio;

[DisallowMultipleComponent]
public class LightFlickerSfx : MonoBehaviour
{
    [SerializeField] private AudioSource source;
    [SerializeField] private bool autoCreateDedicatedSource = true;
    [SerializeField] private AudioMixerGroup sfxMixerGroup;
    [SerializeField] private bool fallbackToSettingsSfxMultiplier = true;
    [SerializeField] private bool allowRandomizedFlickerParticipation = true;
    [SerializeField] [Range(0f, 1f)] private float flickerParticipationChance = 0.35f;
    [SerializeField] private AudioClip flickerClip;
    [SerializeField] [Range(0f, 1f)] private float volume = 0.6f;
    [SerializeField] private Vector2 intervalRange = new Vector2(1.2f, 3f);
    [SerializeField] private Vector2 intervalScaleRange = new Vector2(0.85f, 1.5f);
    [SerializeField] private Vector2 initialDelayRange = new Vector2(0.25f, 6f);

    private float nextPlayTime;
    private float intervalScale = 1f;

    private void Awake()
    {
        InitializeFlickerBehavior();

        bool createdDedicatedSource = false;

        if (source == null)
        {
            if (autoCreateDedicatedSource)
            {
                GameObject sourceObject = new GameObject("LightFlickerSfxSource");
                sourceObject.transform.SetParent(transform, false);
                source = sourceObject.AddComponent<AudioSource>();
                createdDedicatedSource = true;
            }
            else
            {
                source = GetComponent<AudioSource>();
            }
        }

        if (source == null)
        {
            source = gameObject.AddComponent<AudioSource>();
            createdDedicatedSource = true;
        }

        // Only force 3D/local settings on sources owned by this component.
        // If a shared/global source is assigned in Inspector, keep its existing setup.
        if (createdDedicatedSource)
        {
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 2f;
            source.maxDistance = 16f;
        }

        if (sfxMixerGroup != null)
            source.outputAudioMixerGroup = sfxMixerGroup;
    }

    private void Update()
    {
        if (flickerClip == null || source == null)
            return;

        if (Time.time < nextPlayTime)
            return;

        if (allowRandomizedFlickerParticipation && Random.value > flickerParticipationChance)
        {
            ScheduleNextPlay();
            return;
        }

        float playbackVolume = volume;
        if (fallbackToSettingsSfxMultiplier && source.outputAudioMixerGroup == null && SettingsManager.Instance != null)
            playbackVolume *= SettingsManager.Instance.GetEffectiveSFXVolume();

        source.PlayOneShot(flickerClip, playbackVolume);
        ScheduleNextPlay();
    }

    private void ScheduleNextPlay()
    {
        float min = Mathf.Max(0.05f, intervalRange.x * intervalScale);
        float max = Mathf.Max(min, intervalRange.y * intervalScale);
        nextPlayTime = Time.time + Random.Range(min, max);
    }

    private void InitializeFlickerBehavior()
    {
        float seed = GetStableSeed();
        Random.State previousState = Random.state;
        Random.InitState(Mathf.RoundToInt(seed * 100000f));

        intervalScale = Random.Range(
            Mathf.Max(0.1f, intervalScaleRange.x),
            Mathf.Max(Mathf.Max(0.1f, intervalScaleRange.x), intervalScaleRange.y));

        float initialMin = Mathf.Max(0f, initialDelayRange.x);
        float initialMax = Mathf.Max(initialMin, initialDelayRange.y);
        nextPlayTime = Time.time + Random.Range(initialMin, initialMax);

        Random.state = previousState;
    }

    private float GetStableSeed()
    {
        Vector3 position = transform.position;
        unchecked
        {
            int hash = 17;
            hash = (hash * 31) + Mathf.RoundToInt(position.x * 100f);
            hash = (hash * 31) + Mathf.RoundToInt(position.y * 100f);
            hash = (hash * 31) + Mathf.RoundToInt(position.z * 100f);
            return Mathf.Abs(hash);
        }
    }
}
