using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class RunStateManager : MonoBehaviour
{
    public enum RunState { Playing, Won, Dead }

    [SerializeField] private CanvasGroup fadeCanvas; // optional
    [SerializeField] private float fadeTime = 0.6f;
    [SerializeField] private float deathDisplayTime = 2.0f;
    [SerializeField] private float winDisplayTime = 3.0f;
    [SerializeField] private bool autoLoadStartSceneOnEnd = true;
    [SerializeField] private string endSceneName = "StartScene";
    [SerializeField] private bool pauseGameplayOnRunEnd = true;
    [SerializeField] private bool unlockCursorOnRunEnd = true;

    public RunState State { get; private set; } = RunState.Playing;
    public event System.Action<RunState> OnRunStateChanged;

    private Coroutine endRoutine;
    private bool pausedByRunState;
    private float cachedTimeScale = 1f;
    private bool cachedAudioPause;
    private CursorLockMode cachedCursorLockMode = CursorLockMode.Locked;
    private bool cachedCursorVisible;

    public void OnPlayerWon()
    {
        if (State != RunState.Playing) return;
        State = RunState.Won;
        Debug.Log("[RUN] WIN");
        OnRunStateChanged?.Invoke(State);
        ApplyEndStatePause();

        if (autoLoadStartSceneOnEnd)
        {
            if (endRoutine != null) StopCoroutine(endRoutine);
            endRoutine = StartCoroutine(EndRoutine(winDisplayTime));
        }
    }

    public void OnPlayerDied()
    {
        if (State != RunState.Playing) return;
        // In tutorial the TutorialProgressiveManager handles death (step restart).
        if (TutorialRuntimeGate.IsEnabled) return;
        State = RunState.Dead;
        Debug.Log("[RUN] DEAD");
        OnRunStateChanged?.Invoke(State);
        ApplyEndStatePause();

        if (autoLoadStartSceneOnEnd)
        {
            if (endRoutine != null) StopCoroutine(endRoutine);
            endRoutine = StartCoroutine(EndRoutine(deathDisplayTime));
        }
    }

    public void SetAutoLoadStartSceneOnEnd(bool enabled)
    {
        autoLoadStartSceneOnEnd = enabled;
        if (!enabled && endRoutine != null)
        {
            StopCoroutine(endRoutine);
            endRoutine = null;
        }
    }

    private void OnDestroy()
    {
        RestoreEndStatePauseIfOwned();
    }

    private IEnumerator EndRoutine(float displayTime)
    {
        // Fade to black
        yield return Fade(1f);
        
        // Wait for message to display
        yield return new WaitForSecondsRealtime(displayTime);

        // Reset to StartScene (index 0) or reload current scene
        if (string.IsNullOrWhiteSpace(endSceneName))
            endSceneName = "StartScene";

        RestoreEndStatePauseIfOwned();
        SceneManager.LoadScene(endSceneName);
    }

    private IEnumerator Fade(float target)
    {
        if (fadeCanvas == null) yield break;

        float start = fadeCanvas.alpha;
        float t = 0f;

        while (t < fadeTime)
        {
            t += Time.unscaledDeltaTime;
            fadeCanvas.alpha = Mathf.Lerp(start, target, t / fadeTime);
            yield return null;
        }

        fadeCanvas.alpha = target;
    }

    private void ApplyEndStatePause()
    {
        if (!pauseGameplayOnRunEnd || pausedByRunState)
            return;

        cachedTimeScale = Time.timeScale;
        cachedAudioPause = AudioListener.pause;
        cachedCursorLockMode = Cursor.lockState;
        cachedCursorVisible = Cursor.visible;

        Time.timeScale = 0f;
        AudioListener.pause = true;

        if (unlockCursorOnRunEnd)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        pausedByRunState = true;
    }

    private void RestoreEndStatePauseIfOwned()
    {
        if (!pausedByRunState)
            return;

        Time.timeScale = cachedTimeScale > 0f ? cachedTimeScale : 1f;
        AudioListener.pause = cachedAudioPause;

        if (unlockCursorOnRunEnd)
        {
            Cursor.lockState = cachedCursorLockMode;
            Cursor.visible = cachedCursorVisible;
        }

        pausedByRunState = false;
    }
}
