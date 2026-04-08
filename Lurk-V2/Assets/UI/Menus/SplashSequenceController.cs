using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class SplashSequenceController : MonoBehaviour{
    [Header("Scene Flow")]
    [SerializeField] private string nextSceneName = "BootstrapScene";

    [Header("UI Refs")]
    [SerializeField] private CanvasGroup logoGroup;        // your LogoGroup CanvasGroup
    [SerializeField] private TextMeshProUGUI logoText;     // optional if you want
    [SerializeField] private TextMeshProUGUI subtext;      // terminal text
    [SerializeField] private GameObject skipButton;        // skip button UI element

    [Header("Effects")]
    [SerializeField] private GlitchSplash logoGlitch;      // existing glitch component (on LogoText object)
    [SerializeField] private CCTVGlitchEffect cctvGlitch; 
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Volume globalVolume;
    [SerializeField] private SplashAudioController splashAudio;

    [Header("Typing")]
    [TextArea]
    [SerializeField]
    private string[] lines ={
        "LURK SYSTEMS // BOOTSTRAP",
        "LINK: SAT-RELAY_03 ... OK",
        "SIGNAL ACQUIRED // SOURCE: UNKNOWN",
        "DO NOT ATTEMPT MANUAL OVERRIDE"
    };
    [SerializeField] private float charDelay = 0.03f;
    [SerializeField] private float linePause = 0.35f;

    [Header("Timing")]
    [SerializeField] private float fadeInTime = 1.0f;
    [SerializeField] private float holdAfterTyping = 0.8f;

    [Header("Extra Timing")]
    [SerializeField] private float minSplashDuration = 6.5f;  // total minimum time before loading next scene
    [SerializeField] private float minTimeBeforeSkip = 1.0f;  // minimum time before player can skip

    [Header("Loading Pulse (Logo)")]
    [SerializeField] private Image loadingLogo;       // astronaut patch Image
    [SerializeField] private float pulseMinAlpha = 0.25f;
    [SerializeField] private float pulseMaxAlpha = 0.95f;
    [SerializeField] private float pulsePeriodSeconds = 1.2f; // slower = more ominous

    [Header("Camera Glitch")]
    [SerializeField] private float positionJitter = 0.06f;
    [SerializeField] private float rotationJitter = 1.0f;
    [SerializeField] private float chromaSpike = 0.35f;

    private Vector3 camBasePos;
    private Quaternion camBaseRot;
    private ChromaticAberration chroma;
    private Coroutine pulseRoutine;
    private float nextTickTime = 0f;
    private bool skipped = false;
    private float startTime = 0f;
    private bool canSkip = false;
    private bool skipButtonShown = false;

    private void Awake(){
        if (!mainCamera) mainCamera = Camera.main;

        if (mainCamera)
        {
            camBasePos = mainCamera.transform.localPosition;
            camBaseRot = mainCamera.transform.localRotation;
        }

        if (globalVolume && globalVolume.profile)
            globalVolume.profile.TryGet(out chroma);
    }

    private void Start(){
        Debug.Log("SPLASH START");
        splashAudio?.PlayPowerOn();

        if (logoGroup) logoGroup.alpha = 0f;
        if (subtext) subtext.text = "";
        if (skipButton) skipButton.SetActive(false);

        startTime = Time.time;
        StartCoroutine(Run());
    }

    private void Update(){
        if (skipped) return;

        if (!canSkip && Time.time - startTime >= minTimeBeforeSkip)
            canSkip = true;

        if (canSkip && !skipButtonShown && CheckForInput()){
            ShowSkipButton();
        }
    }

    private bool CheckForInput(){
        try{
            return Input.anyKeyDown || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2);
        }
        catch (System.InvalidOperationException){
            // If using new Input System, check using UnityEngine.InputSystem
            #if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame ||
                   Mouse.current != null && (
                       Mouse.current.leftButton.wasPressedThisFrame ||
                       Mouse.current.rightButton.wasPressedThisFrame ||
                       Mouse.current.middleButton.wasPressedThisFrame
                   );
            #else
            return false;
            #endif
        }
    }

    private IEnumerator Run(){
        float sequenceStartTime = Time.time;

        if (cctvGlitch != null){
            StartCoroutine(cctvGlitch.FadeIn(fadeInTime));
        }

        yield return Fade(logoGroup, 0f, 1f, fadeInTime);

        if (loadingLogo)
            pulseRoutine = StartCoroutine(PulseLogo());

        for (int i = 0; i < lines.Length; i++){
            yield return TypeLine(lines[i]);
            yield return GlitchPunch();
            if (i != lines.Length - 1)
                yield return new WaitForSeconds(linePause);
        }

        yield return new WaitForSeconds(holdAfterTyping);

        float elapsed = Time.time - sequenceStartTime;
        if (elapsed < minSplashDuration)
            yield return new WaitForSeconds(minSplashDuration - elapsed);

        if (pulseRoutine != null) StopCoroutine(pulseRoutine);
        if (loadingLogo) SetImageAlpha(loadingLogo, 1f);

        splashAudio?.StopPowerOn();
        splashAudio?.PlayConfirm();
        yield return new WaitForSeconds(0.15f);
        SceneManager.LoadScene(nextSceneName);
    }

    private void ShowSkipButton(){
        if (!skipButton) return;
        skipButtonShown = true;
        skipButton.SetActive(true);
    }

    public void OnSkipButtonClicked(){
        skipped = true;
        
        if (skipButton) skipButton.SetActive(false);
        if (pulseRoutine != null) StopCoroutine(pulseRoutine);
        if (loadingLogo) SetImageAlpha(loadingLogo, 1f);
        
        StopAllCoroutines();
        
        splashAudio?.StopPowerOn();
        splashAudio?.PlayConfirm();
        Debug.Log($"Invoking LoadNextScene in 0.15s. Next scene: {nextSceneName}");
        Invoke(nameof(LoadNextScene), 0.15f);
    }

    private void LoadNextScene(){
        Debug.Log($"Loading scene: {nextSceneName}");
        SceneManager.LoadScene(nextSceneName);
    }

    private IEnumerator SkipToNextScene(){
        if (skipButton) skipButton.SetActive(false);
        if (pulseRoutine != null) StopCoroutine(pulseRoutine);
        if (loadingLogo) SetImageAlpha(loadingLogo, 1f);

        splashAudio?.StopPowerOn();
        splashAudio?.PlayConfirm();
        yield return new WaitForSeconds(0.15f);
        SceneManager.LoadScene(nextSceneName);
    }

    private IEnumerator TypeLine(string line){
        string prefix = subtext.text;
        if (!string.IsNullOrEmpty(prefix)) prefix += "\n";

        for (int i = 0; i < line.Length; i++){
            subtext.text = prefix + line.Substring(0, i + 1);
            if (Time.time >= nextTickTime){
                splashAudio?.PlayTypeTick();
                nextTickTime = Time.time + 0.04f;
            }

            yield return new WaitForSeconds(charDelay);
        }
    }

    private IEnumerator GlitchPunch(){
        splashAudio?.PlayGlitch();
        if (logoGlitch != null)
            yield return logoGlitch.PlayGlitchBurst();

        if (cctvGlitch != null)
            StartCoroutine(cctvGlitch.PlayGlitchBurst());

        yield return CameraJitter(0.10f);
    }

    private IEnumerator CameraJitter(float duration){
        float baseChroma = chroma != null ? chroma.intensity.value : 0f;
        if (chroma != null) chroma.intensity.value = Mathf.Clamp01(baseChroma + chromaSpike);

        float t = 0f;
        while (t < duration){
            t += Time.deltaTime;
            if (mainCamera){
                mainCamera.transform.localPosition = camBasePos + Random.insideUnitSphere * positionJitter;
                // Apply jitter relative to current rotation, not base rotation
                Quaternion currentRot = mainCamera.transform.localRotation;
                mainCamera.transform.localRotation = currentRot * Quaternion.Euler(
                    Random.Range(-rotationJitter, rotationJitter),
                    Random.Range(-rotationJitter, rotationJitter),
                    Random.Range(-rotationJitter, rotationJitter)
                );
            }
            yield return null;
        }

        if (mainCamera){
            mainCamera.transform.localPosition = camBasePos;
            // Don't reset rotation - let SplashCameraController handle it
        }

        if (chroma != null) chroma.intensity.value = baseChroma;
    }

    private IEnumerator Fade(CanvasGroup cg, float from, float to, float duration){
        if (!cg) yield break;
        float t = 0f;
        cg.alpha = from;
        while (t < duration){
            t += Time.deltaTime;
            cg.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        cg.alpha = to;
    }

    private IEnumerator PulseLogo(){
        if (!loadingLogo) yield break;
        SetImageAlpha(loadingLogo, pulseMinAlpha);
        float t = 0f;
        while (true){
            t += Time.deltaTime;
            float p = Mathf.PingPong(t / pulsePeriodSeconds, 1f);

            p = p * p * (3f - 2f * p);

            float a = Mathf.Lerp(pulseMinAlpha, pulseMaxAlpha, p);
            SetImageAlpha(loadingLogo, a);
            yield return null;
        }
    }

    private void SetImageAlpha(Image img, float a){
        if (!img) return;
        var c = img.color;
        c.a = a;
        img.color = c;
    }

}
