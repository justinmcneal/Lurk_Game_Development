using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PickableItem))]
public class ShopConsumableItem : MonoBehaviour
{
    public enum ConsumableEffectType
    {
        Heal,
        RestoreOxygen,
        RestoreStamina,
        BoostSpeed
    }

    [Header("Effect")]
    [SerializeField] private ConsumableEffectType effectType = ConsumableEffectType.Heal;
    [SerializeField] private float amount = 25f;

    [Header("Input")]
    [SerializeField] private bool useKeybindManager = true;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioClip consumeClip;
    [SerializeField, Range(0f, 1f)] private float consumeVolume = 0.65f;

    private AudioSource audioSource;
    private ThrowController throwController;
    private PlayerHealth playerHealth;
    private OxygenManager oxygenManager;
    private StaminaManager staminaManager;
    private PlayerSpeedBoostController speedBoostController;

    public void Configure(ConsumableEffectType type, float value)
    {
        effectType = type;
        amount = value;
    }

    private void Awake()
    {
        throwController = FindFirstObjectByType<ThrowController>();
        playerHealth = FindFirstObjectByType<PlayerHealth>();
        oxygenManager = FindFirstObjectByType<OxygenManager>();
        staminaManager = FindFirstObjectByType<StaminaManager>();
        speedBoostController = FindFirstObjectByType<PlayerSpeedBoostController>();

        if (consumeClip != null)
        {
            audioSource = gameObject.GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;
        }
    }

    private void Update()
    {
        if (!IsHeld())
            return;

        if (!WasUsePressed())
            return;

        Consume();
    }

    private bool IsHeld()
    {
        return gameObject.activeInHierarchy && transform.parent != null;
    }

    private bool WasUsePressed()
    {
        if (useKeybindManager && KeybindManager.Instance != null)
            return KeybindManager.Instance.WasPressedThisFrame(KeybindManager.ACTION_SECONDARY);

        return Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
    }

    private void Consume()
    {
        bool applied = ApplyEffect();
        if (!applied)
            return;

        if (audioSource != null && consumeClip != null)
            audioSource.PlayOneShot(consumeClip, consumeVolume);

        if (throwController != null && throwController.HeldItemObject == gameObject)
            throwController.ReleaseHeldItem();

        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private bool ApplyEffect()
    {
        switch (effectType)
        {
            case ConsumableEffectType.Heal:
                if (playerHealth == null)
                    playerHealth = FindFirstObjectByType<PlayerHealth>();
                if (playerHealth == null)
                    return false;
                playerHealth.Heal(Mathf.Max(0f, amount));
                Debug.Log($"[ShopConsumableItem] Used {name}: healed {amount:0.##}");
                return true;

            case ConsumableEffectType.RestoreOxygen:
                if (oxygenManager == null)
                    oxygenManager = FindFirstObjectByType<OxygenManager>();
                if (oxygenManager == null)
                    return false;
                oxygenManager.AddOxygenSeconds(Mathf.Max(0f, amount));
                Debug.Log($"[ShopConsumableItem] Used {name}: restored oxygen {amount:0.##}s");
                return true;

            case ConsumableEffectType.RestoreStamina:
                if (staminaManager == null)
                    staminaManager = FindFirstObjectByType<StaminaManager>();
                if (staminaManager == null)
                    return false;
                staminaManager.SetStamina(staminaManager.CurrentStamina + Mathf.Max(0f, amount));
                Debug.Log($"[ShopConsumableItem] Used {name}: restored stamina {amount:0.##}");
                return true;

            case ConsumableEffectType.BoostSpeed:
                if (speedBoostController == null)
                    speedBoostController = FindFirstObjectByType<PlayerSpeedBoostController>();
                if (speedBoostController == null)
                {
                    PlayerMotor playerMotor = FindFirstObjectByType<PlayerMotor>();
                    if (playerMotor == null)
                        return false;

                    speedBoostController = playerMotor.gameObject.GetComponent<PlayerSpeedBoostController>();
                    if (speedBoostController == null)
                        speedBoostController = playerMotor.gameObject.AddComponent<PlayerSpeedBoostController>();
                }

                float duration = Mathf.Max(0.1f, amount);
                speedBoostController.ApplyBoost(1.35f, duration);
                Debug.Log($"[ShopConsumableItem] Used {name}: speed boosted for {duration:0.##}s");
                return true;
        }

        return false;
    }
}
