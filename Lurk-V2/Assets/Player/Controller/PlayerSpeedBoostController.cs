using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class PlayerSpeedBoostController : MonoBehaviour
{
    [SerializeField] private PlayerMotor motor;
    [SerializeField] private float defaultMultiplier = 1.35f;
    [SerializeField] private float defaultDurationSeconds = 12f;

    private Coroutine activeBoostRoutine;

    private void Awake()
    {
        if (motor == null)
            motor = GetComponent<PlayerMotor>();
    }

    public void ApplyBoost(float multiplier, float durationSeconds)
    {
        if (motor == null)
            motor = GetComponent<PlayerMotor>();

        if (motor == null)
            return;

        float resolvedMultiplier = multiplier > 0f ? multiplier : defaultMultiplier;
        float resolvedDuration = durationSeconds > 0f ? durationSeconds : defaultDurationSeconds;

        if (activeBoostRoutine != null)
            StopCoroutine(activeBoostRoutine);

        motor.SetSpeedMultiplier(resolvedMultiplier);
        activeBoostRoutine = StartCoroutine(ClearBoostAfterDelay(resolvedDuration));
    }

    private IEnumerator ClearBoostAfterDelay(float durationSeconds)
    {
        yield return new WaitForSeconds(durationSeconds);
        if (motor != null)
            motor.ResetSpeedMultiplier();

        activeBoostRoutine = null;
    }

    private void OnDisable()
    {
        if (motor != null)
            motor.ResetSpeedMultiplier();
    }
}
