using System.Collections;
using UnityEngine;

/// <summary>
/// Recovers Unity audio output when the system playback device changes or fails temporarily.
/// This targets editor/runtime messages like:
/// "FMOD failed to switch back to normal output... Error initializing output device."
/// </summary>
public class AudioDeviceRecovery : MonoBehaviour
{
    [SerializeField] private bool recoverOnFocus = true;
    [SerializeField] private float initialDelaySeconds = 0.1f;
    [SerializeField] private float retryDelaySeconds = 0.35f;
    [SerializeField] private int maxRetries = 3;

    private static AudioDeviceRecovery instance;
    private bool recovering;
    private bool pendingRecovery;
    private bool hasFocus = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        if (instance != null)
            return;

        GameObject go = new GameObject("[Audio] Device Recovery");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<AudioDeviceRecovery>();
    }

    private void OnEnable()
    {
        AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;
    }

    private void OnDisable()
    {
        AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        this.hasFocus = hasFocus;
        if (!recoverOnFocus || !hasFocus)
            return;

        if (pendingRecovery)
        {
            pendingRecovery = false;
            RequestRecovery();
        }
    }

    private void OnAudioConfigurationChanged(bool deviceWasChanged)
    {
        if (!deviceWasChanged)
            return;

        pendingRecovery = true;
        if (hasFocus)
        {
            pendingRecovery = false;
            RequestRecovery();
        }
    }

    private void RequestRecovery()
    {
        if (!isActiveAndEnabled || recovering || AudioListener.pause)
            return;

        StartCoroutine(RecoverRoutine());
    }

    private IEnumerator RecoverRoutine()
    {
        recovering = true;

        if (initialDelaySeconds > 0f)
            yield return new WaitForSecondsRealtime(initialDelaySeconds);

        int attempts = Mathf.Max(1, maxRetries);
        for (int i = 0; i < attempts; i++)
        {
            AudioConfiguration cfg = AudioSettings.GetConfiguration();
            bool resetOk = AudioSettings.Reset(cfg);
            if (resetOk)
            {
                recovering = false;
                yield break;
            }

            if (retryDelaySeconds > 0f)
                yield return new WaitForSecondsRealtime(retryDelaySeconds);
        }

        Debug.LogWarning("[AudioDeviceRecovery] Audio output reset retries exhausted.");
        recovering = false;
    }
}
