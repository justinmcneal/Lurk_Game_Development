using UnityEngine;

[DisallowMultipleComponent]
public class TutorialTriggerZone : MonoBehaviour
{
    [SerializeField] private string triggerId = "zone_1";
    [SerializeField] private bool triggerOnce = true;

    private bool hasTriggered;

    private void OnTriggerEnter(Collider other)
    {
        if (hasTriggered && triggerOnce)
            return;

        if (!other.CompareTag("Player"))
            return;

        TutorialProgressiveManager manager = FindFirstObjectByType<TutorialProgressiveManager>();
        if (manager == null)
            return;

        manager.NotifyTriggerReached(triggerId);
        hasTriggered = true;
    }
}
