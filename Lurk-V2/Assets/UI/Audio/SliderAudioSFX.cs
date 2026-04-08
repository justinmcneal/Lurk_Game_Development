using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class SliderAudioSFX : MonoBehaviour, IPointerDownHandler, IPointerUpHandler{
    [Header("Refs")]
    [SerializeField] private Slider slider;
    [SerializeField] private AudioSource uiSource;

    [Header("Clips")]
    [SerializeField] private AudioClip hoverTickClip;   // optional, for drag ticks
    [SerializeField] private AudioClip clickClip;       // down/up sound

    [Header("Levels")]
    [Range(0f, 1f)][SerializeField] private float tickVol = 0.18f;
    [Range(0f, 1f)][SerializeField] private float clickVol = 0.5f;

    [Header("Tick Control")]
    [SerializeField] private float tickStep = 0.03f;    // play tick every 3% change
    [SerializeField] private float tickCooldown = 0.04f;

    private float lastValue;
    private float nextTickTime;

    private void Awake(){
        if (!slider) slider = GetComponent<Slider>();
        lastValue = slider.value;

        // Fires continuously while dragging / using keyboard
        slider.onValueChanged.AddListener(OnValueChanged);
    }

    private void OnDestroy(){
        slider.onValueChanged.RemoveListener(OnValueChanged);
    }

    public void OnPointerDown(PointerEventData eventData){
        PlayClick();
        lastValue = slider.value; // reset baseline when you start dragging
    }

    public void OnPointerUp(PointerEventData eventData){
        PlayClick();
    }

    private void OnValueChanged(float value){
        if (!uiSource || !hoverTickClip) { lastValue = value; return; }

        // Only tick when value changes enough AND cooldown passed
        if (Time.time >= nextTickTime && Mathf.Abs(value - lastValue) >= tickStep){
            uiSource.PlayOneShot(hoverTickClip, tickVol);
            nextTickTime = Time.time + tickCooldown;
            lastValue = value;
        }
    }

    private void PlayClick(){
        if (!uiSource || !clickClip) return;
        uiSource.PlayOneShot(clickClip, clickVol);
    }
}