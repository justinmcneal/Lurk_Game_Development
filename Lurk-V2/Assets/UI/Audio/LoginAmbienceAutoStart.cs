using UnityEngine;

public class LoginAmbienceAutoStart : MonoBehaviour{
    [SerializeField] private LoginAudioController audioCtrl;

    private void Awake(){
        if (!audioCtrl) audioCtrl = GetComponent<LoginAudioController>();
    }

    private void Start(){
        audioCtrl?.StartAmbience();
    }
}