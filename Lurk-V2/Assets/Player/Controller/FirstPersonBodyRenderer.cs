using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public class FirstPersonBodyRenderer : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SkinnedMeshRenderer sourceRenderer;

    [Header("Lower Body Filter")]
    [SerializeField] private string generatedObjectName = "FirstPersonLowerBody";
    [SerializeField] private string[] includedBoneNameFragments =
    {
        "Hips",
        "Spine",
        "Spine1",
        "LeftUpLeg",
        "LeftLeg",
        "LeftFoot",
        "LeftToe",
        "RightUpLeg",
        "RightLeg",
        "RightFoot",
        "RightToe"
    };
    [SerializeField] [Range(0.25f, 0.95f)] private float requiredIncludedWeight = 0.55f;

    [Header("Rendering")]
    [SerializeField] private int visibleLayer = 0;
    [SerializeField] private ShadowCastingMode shadowCastingMode = ShadowCastingMode.Off;
    [SerializeField] private bool receiveShadows = true;
    [SerializeField] private bool useFullBodyMeshForShadowOnly = true;

    private SkinnedMeshRenderer generatedRenderer;
    private Mesh generatedMesh;

    private void Reset()
    {
        if (sourceRenderer == null)
            sourceRenderer = GetComponentInChildren<SkinnedMeshRenderer>(true);
    }

    private void Awake()
    {
        EnsureLowerBodyRenderer();
    }

    private void OnDestroy()
    {
        if (generatedMesh != null && generatedMesh != sourceRenderer?.sharedMesh)
            Destroy(generatedMesh);
    }

    private void EnsureLowerBodyRenderer()
    {
        if (sourceRenderer == null)
            sourceRenderer = GetComponentInChildren<SkinnedMeshRenderer>(true);

        if (sourceRenderer == null || sourceRenderer.sharedMesh == null)
            return;

        Mesh targetMesh = BuildGeneratedMesh(sourceRenderer.sharedMesh, sourceRenderer.bones);
        if (targetMesh == null)
            return;

        generatedMesh = targetMesh;

        GameObject generatedObject = new GameObject(generatedObjectName);
        generatedObject.layer = visibleLayer;
        generatedObject.transform.SetParent(sourceRenderer.transform.parent, false);
        generatedObject.transform.localPosition = sourceRenderer.transform.localPosition;
        generatedObject.transform.localRotation = sourceRenderer.transform.localRotation;
        generatedObject.transform.localScale = sourceRenderer.transform.localScale;

        generatedRenderer = generatedObject.AddComponent<SkinnedMeshRenderer>();
        generatedRenderer.sharedMesh = generatedMesh;
        generatedRenderer.rootBone = sourceRenderer.rootBone;
        generatedRenderer.bones = sourceRenderer.bones;
        generatedRenderer.sharedMaterials = sourceRenderer.sharedMaterials;
        generatedRenderer.shadowCastingMode = shadowCastingMode;
        generatedRenderer.receiveShadows = receiveShadows;
        generatedRenderer.updateWhenOffscreen = sourceRenderer.updateWhenOffscreen;
        generatedRenderer.quality = sourceRenderer.quality;
        generatedRenderer.lightProbeUsage = sourceRenderer.lightProbeUsage;
        generatedRenderer.reflectionProbeUsage = sourceRenderer.reflectionProbeUsage;
        generatedRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        generatedRenderer.localBounds = sourceRenderer.localBounds;
    }

    private Mesh BuildGeneratedMesh(Mesh sourceMesh, Transform[] bones)
    {
        if (shadowCastingMode == ShadowCastingMode.ShadowsOnly && useFullBodyMeshForShadowOnly)
            return sourceMesh;

        return BuildLowerBodyMesh(sourceMesh, bones);
    }

    private Mesh BuildLowerBodyMesh(Mesh sourceMesh, Transform[] bones)
    {
        if (sourceMesh == null || bones == null || bones.Length == 0)
            return null;

        HashSet<int> includedBoneIndices = ResolveIncludedBoneIndices(bones);
        if (includedBoneIndices.Count == 0)
            return null;

        BoneWeight[] boneWeights = sourceMesh.boneWeights;
        if (boneWeights == null || boneWeights.Length == 0)
            return null;

        Mesh mesh = new Mesh
        {
            name = sourceMesh.name + "_FirstPersonLowerBody"
        };

        mesh.vertices = sourceMesh.vertices;
        mesh.normals = sourceMesh.normals;
        mesh.tangents = sourceMesh.tangents;
        mesh.uv = sourceMesh.uv;
        mesh.uv2 = sourceMesh.uv2;
        mesh.uv3 = sourceMesh.uv3;
        mesh.uv4 = sourceMesh.uv4;
        mesh.colors = sourceMesh.colors;
        mesh.bindposes = sourceMesh.bindposes;
        mesh.boneWeights = boneWeights;

        var filteredSubmeshTriangles = new List<int[]>();
        for (int submesh = 0; submesh < sourceMesh.subMeshCount; submesh++)
        {
            int[] sourceTriangles = sourceMesh.GetTriangles(submesh);
            List<int> keptTriangles = new List<int>(sourceTriangles.Length);

            for (int i = 0; i < sourceTriangles.Length; i += 3)
            {
                int a = sourceTriangles[i];
                int b = sourceTriangles[i + 1];
                int c = sourceTriangles[i + 2];

                if (!ShouldKeepTriangle(a, b, c, boneWeights, includedBoneIndices))
                    continue;

                keptTriangles.Add(a);
                keptTriangles.Add(b);
                keptTriangles.Add(c);
            }

            if (keptTriangles.Count > 0)
                filteredSubmeshTriangles.Add(keptTriangles.ToArray());
        }

        if (filteredSubmeshTriangles.Count == 0)
        {
            Destroy(mesh);
            return null;
        }

        mesh.subMeshCount = filteredSubmeshTriangles.Count;
        for (int i = 0; i < filteredSubmeshTriangles.Count; i++)
            mesh.SetTriangles(filteredSubmeshTriangles[i], i, true);

        mesh.bounds = sourceMesh.bounds;
        return mesh;
    }

    private HashSet<int> ResolveIncludedBoneIndices(Transform[] bones)
    {
        HashSet<int> indices = new HashSet<int>();
        if (includedBoneNameFragments == null)
            return indices;

        for (int boneIndex = 0; boneIndex < bones.Length; boneIndex++)
        {
            Transform bone = bones[boneIndex];
            if (bone == null)
                continue;

            string boneName = bone.name;
            for (int i = 0; i < includedBoneNameFragments.Length; i++)
            {
                string fragment = includedBoneNameFragments[i];
                if (string.IsNullOrWhiteSpace(fragment))
                    continue;

                if (!boneName.Contains(fragment))
                    continue;

                indices.Add(boneIndex);
                break;
            }
        }

        return indices;
    }

    private bool ShouldKeepTriangle(int a, int b, int c, BoneWeight[] boneWeights, HashSet<int> includedBoneIndices)
    {
        return VertexIncludedWeight(boneWeights[a], includedBoneIndices) >= requiredIncludedWeight &&
               VertexIncludedWeight(boneWeights[b], includedBoneIndices) >= requiredIncludedWeight &&
               VertexIncludedWeight(boneWeights[c], includedBoneIndices) >= requiredIncludedWeight;
    }

    private static float VertexIncludedWeight(BoneWeight boneWeight, HashSet<int> includedBoneIndices)
    {
        float totalWeight = 0f;

        if (includedBoneIndices.Contains(boneWeight.boneIndex0))
            totalWeight += boneWeight.weight0;
        if (includedBoneIndices.Contains(boneWeight.boneIndex1))
            totalWeight += boneWeight.weight1;
        if (includedBoneIndices.Contains(boneWeight.boneIndex2))
            totalWeight += boneWeight.weight2;
        if (includedBoneIndices.Contains(boneWeight.boneIndex3))
            totalWeight += boneWeight.weight3;

        return totalWeight;
    }
}
