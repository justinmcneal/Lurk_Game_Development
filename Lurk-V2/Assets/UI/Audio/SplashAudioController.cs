using UnityEngine;
using UnityEngine.Audio;

public class SplashAudioController : MonoBehaviour{
    [Header("Routing")]
    public AudioMixerGroup sfxMixerGroup;

    [Header("Audio Sources (2D)")]
    public AudioSource powerOnSource; // optional dedicated loop source
    public AudioSource mainSource;   // power/glitch/confirm
    public AudioSource tickSource;   // typing ticks (rapid fire)

    [Header("Clips")]
    public AudioClip powerOnClip;
    public AudioClip typeTickClip;
    public AudioClip glitchClip;
    public AudioClip confirmClip;

    [Header("Levels")]
    [Range(0f, 1f)] public float powerOnVol = 0.8f;
    [Range(0f, 1f)] public float tickVol = 0.25f;
    [Range(0f, 1f)] public float glitchVol = 0.7f;
    [Range(0f, 1f)] public float confirmVol = 0.6f;

    [Header("Tick Variation")]
    [Range(0.7f, 1.3f)] public float tickPitchMin = 0.95f;
    [Range(0.7f, 1.3f)] public float tickPitchMax = 1.05f;

    private void Reset(){
        // Auto-grab sources if placed on same object
        var sources = GetComponents<AudioSource>();
        if (sources.Length >= 1) mainSource = sources[0];
        if (sources.Length >= 2) tickSource = sources[1];
    }

    private void Awake(){
        ConfigureSource(mainSource);
        ConfigureSource(tickSource);
        ConfigureSource(powerOnSource);
    }

    private void ConfigureSource(AudioSource src){
        if (src == null) return;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        if (sfxMixerGroup != null) src.outputAudioMixerGroup = sfxMixerGroup;
    }

    public void PlayPowerOn(){
        if (powerOnClip == null) return;
        var source = EnsurePowerOnSource();
        if (source == null) return;

        source.pitch = 1f;
        source.loop = true;
        source.clip = powerOnClip;
        source.volume = powerOnVol;

        if (!source.isPlaying)
            source.Play();
    }

    public void PlayTypeTick(){
        if (tickSource == null || typeTickClip == null) return;
        tickSource.pitch = Random.Range(tickPitchMin, tickPitchMax);
        tickSource.PlayOneShot(typeTickClip, tickVol);
    }

    public void PlayGlitch(){
        if (mainSource == null || glitchClip == null) return;
        mainSource.pitch = 1f;
        mainSource.PlayOneShot(glitchClip, glitchVol);
    }

    public void PlayConfirm(){
        if (mainSource == null || confirmClip == null) return;
        mainSource.pitch = 1f;
        mainSource.PlayOneShot(confirmClip, confirmVol);
    }

    public void StopPowerOn(){
        if (powerOnSource == null) return;
        if (powerOnSource.isPlaying)
            powerOnSource.Stop();
    }

    private AudioSource EnsurePowerOnSource(){
        if (powerOnSource != null)
            return powerOnSource;

        powerOnSource = gameObject.AddComponent<AudioSource>();
        ConfigureSource(powerOnSource);
        return powerOnSource;
    }
}
