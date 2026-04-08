using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

[DisallowMultipleComponent]
public class AttackController : MonoBehaviour
{
    [Header("Fist / Default Weapon")]
    [SerializeField] private WeaponData fistData;

    [Header("References")]
    [SerializeField] private Transform attackOrigin;
    [SerializeField] private LayerMask hitMask = ~0;

    [Header("Settings Integration")]
    [SerializeField] private bool useKeybindManager = true;

    [Header("Audio")]
    [SerializeField] private AudioSource attackAudioSource;
    [SerializeField] private AudioMixerGroup sfxMixerGroup;
    [SerializeField] private AudioClip fistHitSfx;
    [SerializeField] [Range(0f, 1f)] private float fistHitVolume = 0.8f;

    private ThrowController throwCtrl;
    private BackpackController backpack;
    private Animator animator;
    private RuntimeAnimatorController cachedController;
    private readonly HashSet<int> triggerHashes = new HashSet<int>();
    private float nextAttackTime;

    public event System.Action OnAttackPerformed;
    public event System.Action OnFistAttackPerformed;

    private void Awake()
    {
        throwCtrl = GetComponent<ThrowController>();
        backpack = GetComponent<BackpackController>();

        if (fistData == null)
            Debug.LogWarning("[AttackController] No fist WeaponData assigned.");

        if (attackOrigin == null)
        {
            Camera cam = GetComponentInChildren<Camera>(true);
            if (cam != null)
                attackOrigin = cam.transform;
            else
                Debug.LogWarning("[AttackController] Attack origin is null and no child camera was found.");
        }

        ResolveAnimator();
        RebuildAnimatorCache();

        if (attackAudioSource == null)
        {
            attackAudioSource = gameObject.AddComponent<AudioSource>();
        }

        attackAudioSource.playOnAwake = false;
        attackAudioSource.loop = false;
        attackAudioSource.spatialBlend = 0f;
        attackAudioSource.dopplerLevel = 0f;

        if (sfxMixerGroup != null)
            attackAudioSource.outputAudioMixerGroup = sfxMixerGroup;
    }

    private void Update()
    {
        if (Time.timeScale == 0f)
            return;

        if (backpack != null && backpack.IsOpen)
            return;

        if (!TutorialRuntimeGate.IsAllowed(TutorialActionFlags.Attack))
            return;

        if (!GetAttackInput())
            return;

        if (Time.time < nextAttackTime)
            return;

        PerformAttack();
    }

    private bool GetAttackInput()
    {
        if (useKeybindManager && KeybindManager.Instance != null)
            return KeybindManager.Instance.WasPressedThisFrame(KeybindManager.ACTION_ATTACK);

        return UnityEngine.InputSystem.Mouse.current != null &&
               UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame;
    }

    private void PerformAttack()
    {
        bool didAttack = false;
        bool usedWeapon = false;

        if (throwCtrl != null && throwCtrl.IsHoldingItem && throwCtrl.HeldItemObject != null)
        {
            WeaponItem heldWeapon = throwCtrl.HeldItemObject.GetComponent<WeaponItem>();
            if (heldWeapon != null && heldWeapon.HasWeaponData)
            {
                heldWeapon.OnAttack(attackOrigin);
                SetCooldown(heldWeapon.AttackCooldown);
                TriggerAnimation(heldWeapon.AnimationTrigger);
                usedWeapon = true;
                didAttack = true;
            }
        }

        if (!usedWeapon)
        {
            FistAttack();
            didAttack = true;
        }

        if (didAttack)
            OnAttackPerformed?.Invoke();
    }

    private void FistAttack()
    {
        if (fistData == null)
            return;

        OnFistAttackPerformed?.Invoke();
        PlayFistHitSfx();

        if (attackOrigin != null)
        {
            Ray ray = new Ray(attackOrigin.position, attackOrigin.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, fistData.attackRange, hitMask))
            {
                IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                if (target != null)
                    target.TakeDamage(fistData.damage);
            }
        }

        NoiseBus.Emit(transform.position, fistData.noiseRadius, fistData.noiseIntensity, "FistAttack");
        SetCooldown(fistData.attackCooldown);
        TriggerAnimation(fistData.animationTrigger);
    }

    private void PlayFistHitSfx()
    {
        if (attackAudioSource == null || fistHitSfx == null)
            return;

        attackAudioSource.PlayOneShot(fistHitSfx, fistHitVolume);
    }

    private void SetCooldown(float cooldown)
    {
        nextAttackTime = Time.time + Mathf.Max(0f, cooldown);
    }

    private void TriggerAnimation(string triggerName)
    {
        if (string.IsNullOrWhiteSpace(triggerName))
            return;

        ResolveAnimator();
        RefreshAnimatorCacheIfControllerChanged();

        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        int triggerHash = Animator.StringToHash(triggerName);
        if (triggerHashes.Contains(triggerHash))
        {
            animator.SetTrigger(triggerHash);
            return;
        }

        if (animator.HasState(0, triggerHash))
        {
            animator.CrossFadeInFixedTime(triggerHash, 0.04f);
            return;
        }

        int defaultAttackHash = Animator.StringToHash("Attack");
        if (triggerHashes.Contains(defaultAttackHash))
            animator.SetTrigger(defaultAttackHash);
        else if (animator.HasState(0, defaultAttackHash))
            animator.CrossFadeInFixedTime(defaultAttackHash, 0.04f);
    }

    private void ResolveAnimator()
    {
        if (animator != null && animator.runtimeAnimatorController != null)
            return;

        Animator[] animators = GetComponentsInChildren<Animator>(true);
        Animator best = null;
        int bestScore = int.MinValue;

        for (int i = 0; i < animators.Length; i++)
        {
            Animator candidate = animators[i];
            if (candidate == null)
                continue;

            int score = 0;
            if (candidate.gameObject != gameObject)
                score += 4;
            if (candidate.runtimeAnimatorController != null)
                score += 5;
            if (candidate.avatar != null && candidate.avatar.isValid)
                score += 3;

            if (score <= bestScore)
                continue;

            bestScore = score;
            best = candidate;
        }

        animator = best;
    }

    private void RefreshAnimatorCacheIfControllerChanged()
    {
        RuntimeAnimatorController current = animator != null ? animator.runtimeAnimatorController : null;
        if (current == cachedController)
            return;

        RebuildAnimatorCache();
    }

    private void RebuildAnimatorCache()
    {
        triggerHashes.Clear();
        cachedController = animator != null ? animator.runtimeAnimatorController : null;

        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].type == AnimatorControllerParameterType.Trigger)
                triggerHashes.Add(parameters[i].nameHash);
        }
    }
}
