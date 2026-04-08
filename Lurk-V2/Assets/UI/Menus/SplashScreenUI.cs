using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Glitch effect ONLY (no scene loading, no splash timing).
/// Another controller (SplashSequenceController) should trigger this when needed.
/// </summary>
public class GlitchSplash : MonoBehaviour{
    [Header("UI")]
    [SerializeField] private TextMeshProUGUI titleText;

    [Header("Glitch")]
    [Tooltip("Keep very short")]
    [SerializeField] private float glitchDuration = 0.18f;

    [Tooltip("Horizontal glitch strength (pixels)")]
    [SerializeField] private float glitchStrength = 10f;

    [Tooltip("How often glitch updates")]
    [SerializeField] private float glitchInterval = 0.03f;

    [Header("Flash (1 frame)")]
    [SerializeField] private Color flashColor = new Color(1f, 0.45f, 0.45f);

    private Vector3[][] originalVertices;
    private TMP_TextInfo textInfo;
    private bool initialized;

    private void Awake(){
        InitializeIfNeeded();
    }

    private void OnEnable(){
        InitializeIfNeeded();
    }

    private void InitializeIfNeeded(){
        if (initialized) return;

        if (!titleText){
            // Try to get from this GameObject or children
            titleText = GetComponent<TextMeshProUGUI>();
            if (!titleText)
                titleText = GetComponentInChildren<TextMeshProUGUI>();
        }

        if (!titleText){
            Debug.LogError("GlitchSplash: Assign TitleText or attach to a GameObject with TextMeshProUGUI");
            return;
        }

        titleText.ForceMeshUpdate();
        textInfo = titleText.textInfo;

        originalVertices = new Vector3[textInfo.meshInfo.Length][];
        for (int i = 0; i < textInfo.meshInfo.Length; i++){
            originalVertices[i] = new Vector3[textInfo.meshInfo[i].vertices.Length];
            textInfo.meshInfo[i].vertices.CopyTo(originalVertices[i], 0);
        }

        initialized = true;
    }

    /// <summary>
    /// Public entry point for other scripts to trigger a glitch burst.
    /// </summary>
    public IEnumerator PlayGlitchBurst(){
        InitializeIfNeeded();
        if (!initialized) yield break;

        yield return Glitch();
        ResetVertices();
        yield return Flash();
    }

    private IEnumerator Glitch(){
        float elapsed = 0f;

        while (elapsed < glitchDuration){
            elapsed += glitchInterval;
            ApplyHorizontalGlitch();
            yield return new WaitForSecondsRealtime(glitchInterval);
        }
    }

    private void ApplyHorizontalGlitch(){
        titleText.ForceMeshUpdate();
        textInfo = titleText.textInfo;

        float sliceHeight = Random.Range(6f, 14f);
        float glitchChance = 0.35f;

        for (int m = 0; m < textInfo.meshInfo.Length; m++){
            Vector3[] verts = textInfo.meshInfo[m].vertices;

            for (int i = 0; i < verts.Length; i += 4){
                float y = verts[i].y;

                // This was unused, but harmless:
                // int sliceIndex = Mathf.FloorToInt(y / sliceHeight);

                if (Random.value > glitchChance)
                    continue;

                float offsetX = Random.Range(-glitchStrength, glitchStrength);

                verts[i + 0].x += offsetX;
                verts[i + 1].x += offsetX;
                verts[i + 2].x += offsetX;
                verts[i + 3].x += offsetX;

                if (Random.value < 0.08f){
                    verts[i + 0].y += 9999f;
                    verts[i + 1].y += 9999f;
                    verts[i + 2].y += 9999f;
                    verts[i + 3].y += 9999f;
                }
            }

            textInfo.meshInfo[m].mesh.vertices = verts;
            titleText.UpdateGeometry(textInfo.meshInfo[m].mesh, m);
        }
    }

    private void ResetVertices(){
        titleText.ForceMeshUpdate();
        textInfo = titleText.textInfo;

        for (int i = 0; i < textInfo.meshInfo.Length; i++){
            var verts = textInfo.meshInfo[i].vertices;
            for (int v = 0; v < verts.Length; v++)
                verts[v] = originalVertices[i][v];

            textInfo.meshInfo[i].mesh.vertices = verts;
            titleText.UpdateGeometry(textInfo.meshInfo[i].mesh, i);
        }
    }

    private IEnumerator Flash(){
        Color original = titleText.color;
        titleText.color = flashColor;
        yield return null;
        titleText.color = original;
    }
}