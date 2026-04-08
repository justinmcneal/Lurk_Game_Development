using TMPro;
using UnityEngine;

public class InputFieldTypingSFX : MonoBehaviour{
    [Header("Refs")]
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private AudioSource uiSource;

    [Header("Typing Sound")]
    [SerializeField] private AudioClip typingClip;
    [Range(0f, 1f)][SerializeField] private float typingVolume = 0.25f;

    private int lastLength = 0;

    private void Awake(){
        if (!inputField)
            inputField = GetComponent<TMP_InputField>();

        lastLength = inputField.text.Length;
        inputField.onValueChanged.AddListener(OnValueChanged);
    }

    private void OnDestroy(){
        inputField.onValueChanged.RemoveListener(OnValueChanged);
    }

    private void OnValueChanged(string value){
        if (value.Length > lastLength)
        {
            PlayTick();
        }

        lastLength = value.Length;
    }

    private void PlayTick(){
        if (!uiSource || !typingClip) return;

        uiSource.Stop(); // prevents overlap
        uiSource.PlayOneShot(typingClip, typingVolume);
    }
}