using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Randomly places interactable/pickable objects on map spawn points.
///
/// Setup:
/// 1) Add this to an empty GameObject in your scene (e.g. "InteractableRandomizer").
/// 2) Add your interactable objects (with PickableItem) to the Interactables list.
/// 3) Add map locations (empty Transforms) to the Spawn Points list.
/// </summary>
public class InteractableRandomizer : MonoBehaviour
{
    [Header("References")]
    [Tooltip("World objects to reposition. These should have PickableItem on them.")]
    [SerializeField] private List<PickableItem> interactables = new List<PickableItem>();

    [Tooltip("Possible map locations where interactables can spawn.")]
    [SerializeField] private List<Transform> spawnPoints = new List<Transform>();

    [Header("Behavior")]
    [Tooltip("If true, every interactable uses a unique point until points run out.")]
    [SerializeField] private bool uniqueSpawnPoints = true;

    [Tooltip("Adds a small vertical offset to avoid clipping into floors.")]
    [SerializeField] private float yOffset = 0.05f;

    [Tooltip("Randomize Y rotation of each object after placement.")]
    [SerializeField] private bool randomizeYaw = true;

    [SerializeField] private Vector2 yawRange = new Vector2(0f, 360f);

    [Header("When To Run")]
    [SerializeField] private bool randomizeOnAwake = true;

    [SerializeField] private bool randomizeOnStart = false;

    private void Awake()
    {
        if (ShouldSkipRandomization())
            return;

        if (randomizeOnAwake)
            RandomizePlacements();
    }

    private void Start()
    {
        if (ShouldSkipRandomization())
            return;

        if (randomizeOnStart)
            RandomizePlacements();
    }

    private static bool ShouldSkipRandomization()
    {
        return GameSaveState.ShouldRestoreForActiveScene() || GameSaveState.IsContinueLaunchForActiveScene();
    }

    [ContextMenu("Randomize Placements")]
    public void RandomizePlacements()
    {
        if (interactables == null || interactables.Count == 0)
        {
            Debug.LogWarning("[InteractableRandomizer] No interactables assigned.");
            return;
        }

        if (spawnPoints == null || spawnPoints.Count == 0)
        {
            Debug.LogWarning("[InteractableRandomizer] No spawn points assigned.");
            return;
        }

        var availableIndices = new List<int>(spawnPoints.Count);
        for (int i = 0; i < spawnPoints.Count; i++)
            availableIndices.Add(i);

        foreach (var item in interactables)
        {
            if (item == null)
                continue;

            int pointIndex = GetRandomSpawnIndex(availableIndices);
            if (pointIndex < 0)
            {
                Debug.LogWarning("[InteractableRandomizer] Ran out of unique spawn points. Reusing random points.");
                pointIndex = Random.Range(0, spawnPoints.Count);
            }

            Transform point = spawnPoints[pointIndex];
            if (point == null)
                continue;

            PlaceItem(item.transform, point);

            if (uniqueSpawnPoints && availableIndices.Count > 0)
                availableIndices.Remove(pointIndex);
        }
    }

    private int GetRandomSpawnIndex(List<int> availableIndices)
    {
        if (!uniqueSpawnPoints)
            return Random.Range(0, spawnPoints.Count);

        if (availableIndices.Count == 0)
            return -1;

        int randomListIndex = Random.Range(0, availableIndices.Count);
        return availableIndices[randomListIndex];
    }

    private void PlaceItem(Transform itemTransform, Transform spawnPoint)
    {
        Vector3 targetPosition = spawnPoint.position + Vector3.up * yOffset;
        itemTransform.position = targetPosition;

        Collider col = itemTransform.GetComponentInChildren<Collider>();
        if (col != null)
        {
            // Ensure the collider rests above the spawn surface instead of clipping into the floor.
            float desiredBottomY = spawnPoint.position.y + yOffset;
            float lift = desiredBottomY - col.bounds.min.y;
            if (lift > 0f)
                itemTransform.position += Vector3.up * lift;
        }

        Quaternion targetRotation = spawnPoint.rotation;
        if (randomizeYaw)
        {
            Vector3 euler = targetRotation.eulerAngles;
            euler.y = Random.Range(yawRange.x, yawRange.y);
            targetRotation = Quaternion.Euler(euler);
        }

        itemTransform.rotation = targetRotation;

        Rigidbody rb = itemTransform.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.WakeUp();
        }

        PickableItem pickable = itemTransform.GetComponent<PickableItem>();
        if (pickable != null)
            pickable.IsPickable = true;
    }
}
