using UnityEngine;
using UnityEngine.SceneManagement;

public class OxygenManager : MonoBehaviour
{
    [SerializeField] private OxygenConfig config;

    public float CurrentOxygen { get; private set; }
    public float MaxOxygen { get; private set; }
    public float OxygenPercentRemaining => MaxOxygen <= 0f ? 0f : CurrentOxygen / MaxOxygen;

    public int TanksCollected { get; private set; }
    public int QuotaTanksRequired { get; private set; }
    public bool QuotaMet => QuotaTanksRequired > 0 && TanksCollected >= QuotaTanksRequired;

    private void Start()
    {
        if (config == null)
        {
            Debug.LogError("OxygenManager: No OxygenConfig assigned!");
            enabled = false;
            return;
        }

        ResolveSceneOverrides(SceneManager.GetActiveScene().name, out int quotaRequired, out float startOxygenSeconds);

        QuotaTanksRequired = quotaRequired;
        CurrentOxygen = startOxygenSeconds;
        MaxOxygen = startOxygenSeconds;
        TanksCollected = 0;

        if (GameSaveState.TryGetSavedOxygen(out float savedCurrent, out float savedMax, out int savedTanks))
        {
            MaxOxygen = Mathf.Max(1f, savedMax);
            CurrentOxygen = Mathf.Clamp(savedCurrent, 0f, MaxOxygen);
            TanksCollected = Mathf.Max(0, savedTanks);
            Debug.Log($"[OXYGEN] Restored save: {CurrentOxygen:0}s | Tanks: {TanksCollected}/{QuotaTanksRequired}");
        }

        Debug.Log($"[OXYGEN] Start: {CurrentOxygen:0}s | Quota: {QuotaTanksRequired} tanks");
    }

    private void Update()
    {
        CurrentOxygen -= config.drainPerSecond * Time.deltaTime;
        if (CurrentOxygen <= 0f)
        {
            CurrentOxygen = 0f;

            Debug.Log("[OXYGEN] Depleted -> DEAD");
            FindFirstObjectByType<RunStateManager>()?.OnPlayerDied();

            enabled = false; // stop draining
        }
    }

    public void AddTank()
    {
        TanksCollected++;
        CurrentOxygen = Mathf.Min(CurrentOxygen + config.tankAddSeconds, config.maxOxygenSeconds);

        Debug.Log($"[OXYGEN] Tank picked! Tanks: {TanksCollected}/{QuotaTanksRequired} | Oxygen: {CurrentOxygen:0}s");

        if (QuotaMet)
        {
            Debug.Log("[OXYGEN] Quota met! Go to Terminal to submit.");
        }
    }

    public void AddOxygenSeconds(float seconds)
    {
        if (config == null || seconds <= 0f)
            return;

        CurrentOxygen = Mathf.Min(CurrentOxygen + seconds, config.maxOxygenSeconds);
    }

    private void ResolveSceneOverrides(string sceneName, out int quotaRequired, out float startOxygenSeconds)
    {
        quotaRequired = Mathf.Max(1, config.quotaTanksRequired);
        startOxygenSeconds = Mathf.Max(1f, config.startOxygenSeconds);

        if (string.Equals(sceneName, config.map2SceneName, System.StringComparison.OrdinalIgnoreCase))
        {
            quotaRequired = Mathf.Max(1, config.map2QuotaTanksRequired);
            startOxygenSeconds += Mathf.Max(0f, config.map2StartOxygenBonusSeconds);
        }
        else if (string.Equals(sceneName, config.map3SceneName, System.StringComparison.OrdinalIgnoreCase))
        {
            quotaRequired = Mathf.Max(1, config.map3QuotaTanksRequired);
            startOxygenSeconds += Mathf.Max(0f, config.map3StartOxygenBonusSeconds);
        }

        startOxygenSeconds = Mathf.Min(startOxygenSeconds, config.maxOxygenSeconds);
    }
}
