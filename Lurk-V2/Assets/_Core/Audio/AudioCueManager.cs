using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public class AudioCueManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private OxygenManager oxygen;
    [SerializeField] private Transform player;

    [Header("Cues")]
    [SerializeField] private List<AudioCueSO> cues = new();

    [Header("Audio Mixer")]
    [SerializeField] private AudioMixerGroup specimenMixerGroup; // Assign Specimen group

    private readonly HashSet<AudioCueSO> firedCues = new();

    private AudioSource oneShotSource;

    private void Awake()
    {
        if (oxygen == null)
            oxygen = FindFirstObjectByType<OxygenManager>();

        if (player == null)
            player = GameObject.FindGameObjectWithTag("Player")?.transform;

        oneShotSource = gameObject.AddComponent<AudioSource>();
        oneShotSource.spatialBlend = 1f; // 3D sound
        oneShotSource.rolloffMode = AudioRolloffMode.Linear;
        oneShotSource.minDistance = 1f;
        oneShotSource.maxDistance = 20f;

        // Route to mixer
        if (specimenMixerGroup != null)
        {
            oneShotSource.outputAudioMixerGroup = specimenMixerGroup;
        }
    }

    private void Update()
    {
        if (oxygen == null || player == null) return;

        float oxygenPercent = oxygen.OxygenPercentRemaining;

        foreach (var cue in cues)
        {
            if (cue == null) continue;

            if (cue.fireOnce && firedCues.Contains(cue))
                continue;

            if (oxygenPercent <= cue.triggerAtOxygenPercent)
            {
                PlayCue(cue);
                firedCues.Add(cue);
            }
        }
    }

    private void PlayCue(AudioCueSO cue)
    {
        if (cue.clip == null)
        {
            Debug.LogWarning($"[AUDIO CUE] {cue.cueName} has no AudioClip assigned!");
            return;
        }

        Vector3 pos = player.position;

        if (!cue.playNearPlayer)
        {
            Vector2 offset2D = Random.insideUnitCircle * cue.randomOffsetRadius;
            pos += new Vector3(offset2D.x, 0f, offset2D.y);
        }

        oneShotSource.transform.position = pos;
        oneShotSource.PlayOneShot(cue.clip, cue.volume);

        Debug.Log($"[AUDIO CUE] {cue.cueName} at {pos}");
    }
}
