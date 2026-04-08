using UnityEngine;

[DisallowMultipleComponent]
public class LarryAttackTrigger : MonoBehaviour
{
    [SerializeField] private LarryAnimatorDriver animatorDriver;

    private void Reset()
    {
        animatorDriver = GetComponentInParent<LarryAnimatorDriver>();
    }

    private void Awake()
    {
        if (animatorDriver == null)
            animatorDriver = GetComponentInParent<LarryAnimatorDriver>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerHealth>() == null)
            return;

        animatorDriver?.TriggerAttack();
    }
}
