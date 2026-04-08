using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class DropdownAudioSFX : MonoBehaviour{
    [Header("Refs")]
    [SerializeField] private TMP_Dropdown dropdown;
    [SerializeField] private AudioSource uiSource;

    [Header("Clips")]
    [SerializeField] private AudioClip hoverClip;
    [SerializeField] private AudioClip clickClip;

    [Range(0f, 1f)][SerializeField] private float hoverVol = 0.25f;
    [Range(0f, 1f)][SerializeField] private float clickVol = 0.5f;

    private GameObject dropdownList;

    private void Awake(){
        if (!dropdown)
            dropdown = GetComponent<TMP_Dropdown>();

        dropdown.onValueChanged.AddListener(OnValueChanged);
    }

    private void OnDestroy(){
        dropdown.onValueChanged.RemoveListener(OnValueChanged);
    }

    // Plays when an option is selected
    private void OnValueChanged(int index){
        PlayClick();
    }

    // Called via EventTrigger
    public void OnPointerClick(BaseEventData data){
        PlayClick();
        Invoke(nameof(HookDropdownItems), 0.05f);
    }

    private void HookDropdownItems(){
        dropdownList = GameObject.Find("Dropdown List");
        if (!dropdownList) return;

        foreach (Selectable item in dropdownList.GetComponentsInChildren<Selectable>()){
            EventTrigger trigger = item.gameObject.AddComponent<EventTrigger>();

            EventTrigger.Entry entry = new EventTrigger.Entry
            {
                eventID = EventTriggerType.PointerEnter
            };
            entry.callback.AddListener(_ => PlayHover());
            trigger.triggers.Add(entry);
        }
    }

    private void PlayHover(){
        if (!uiSource || !hoverClip) return;
        uiSource.PlayOneShot(hoverClip, hoverVol);
    }

    private void PlayClick(){
        if (!uiSource || !clickClip) return;
        uiSource.PlayOneShot(clickClip, clickVol);
    }
}