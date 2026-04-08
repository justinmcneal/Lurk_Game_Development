using UnityEngine;
using UnityEngine.Audio;

public class LoginAudioController : MonoBehaviour{
    [Header("Routing")]
    public AudioMixerGroup sfxMixerGroup;

    [Header("Sources")]
    public AudioSource uiSource;
    public AudioSource ambienceSource;

    [Header("Clips")]
    public AudioClip hoverClip;
    public AudioClip clickClip;
    public AudioClip denyClip;
    public AudioClip ambienceLoop;

    [Header("Volumes")]
    [Range(0f, 1f)] public float hoverVol = 0.25f;
    [Range(0f, 1f)] public float clickVol = 0.55f;
    [Range(0f, 1f)] public float denyVol = 0.65f;
    [Range(0f, 1f)] public float ambienceVol = 0.35f;

    private void Awake(){
        Configure(uiSource, loop: false);
        Configure(ambienceSource, loop: true);
    }

    private void Configure(AudioSource src, bool loop){
        if (!src) return;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.loop = loop;
        if (sfxMixerGroup) src.outputAudioMixerGroup = sfxMixerGroup;
    }

    public void StartAmbience(){
        if (!ambienceSource || !ambienceLoop) return;
        ambienceSource.clip = ambienceLoop;
        ambienceSource.volume = ambienceVol;
        if (!ambienceSource.isPlaying) ambienceSource.Play();
    }

    public void StopAmbience(){
        if (ambienceSource && ambienceSource.isPlaying) ambienceSource.Stop();
    }

    public void PlayHover(){
        if (!uiSource || !hoverClip) return;
        uiSource.PlayOneShot(hoverClip, hoverVol);
    }

    public void PlayClick(){
        if (!uiSource || !clickClip) return;
        uiSource.PlayOneShot(clickClip, clickVol);
    }

    public void PlayDeny(){
        if (!uiSource || !denyClip) return;
        uiSource.PlayOneShot(denyClip, denyVol);
    }
}