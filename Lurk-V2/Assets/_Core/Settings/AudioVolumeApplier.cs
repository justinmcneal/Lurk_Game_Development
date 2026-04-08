using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Audio Volume Applier - AudioMixer Integration
/// Attach to any AudioSource to route it to the correct AudioMixer group.
/// The mixer handles volume control globally via exposed parameters.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class AudioVolumeApplier : MonoBehaviour
{
    [Header("Mixer Groups")]
    [Tooltip("Assign the corresponding AudioMixer group for this category")]
    [SerializeField] private AudioMixerGroup mixerGroup;

    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        
        // Route this AudioSource to the correct mixer group
        if (mixerGroup != null)
        {
            audioSource.outputAudioMixerGroup = mixerGroup;
            Debug.Log($"[AudioVolumeApplier] {gameObject.name} routed to mixer group: {mixerGroup.name}");
        }
        else
        {
            Debug.LogWarning($"[AudioVolumeApplier] No mixer group assigned for {gameObject.name}! Audio will not be controlled by settings.");
        }
    }

    /// <summary>
    /// Change the mixer group at runtime if needed.
    /// </summary>
    public void SetMixerGroup(AudioMixerGroup group)
    {
        mixerGroup = group;
        if (audioSource != null && group != null)
        {
            audioSource.outputAudioMixerGroup = group;
        }
    }
}
