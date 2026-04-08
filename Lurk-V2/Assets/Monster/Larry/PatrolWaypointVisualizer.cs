using UnityEngine;

/// <summary>
/// Visualizes patrol waypoints in the Scene view with gizmos.
/// Shows waypoint positions as spheres and draws lines connecting them.
/// Attach this to the parent GameObject containing all patrol waypoints.
/// </summary>
public class PatrolWaypointVisualizer : MonoBehaviour
{
    [Header("Gizmo Settings")]
    [Tooltip("Color of the waypoint spheres and connection lines")]
    [SerializeField] private Color waypointColor = new Color(1f, 0.92f, 0.016f, 0.8f); // Vibrant yellow
    
    [Tooltip("Radius of the waypoint sphere gizmos")]
    [SerializeField] private float waypointRadius = 0.5f;
    
    [Tooltip("If true, draws lines connecting waypoints in sequence")]
    [SerializeField] private bool showConnections = true;
    
    [Tooltip("If true, draws a line from the last waypoint back to the first (showing loop)")]
    [SerializeField] private bool showLoopConnection = true;
    
    [Tooltip("If true, shows waypoint numbers in the Scene view")]
    [SerializeField] private bool showWaypointNumbers = true;
    
    [Tooltip("Color for waypoint number labels")]
    [SerializeField] private Color labelColor = Color.white;

    private void OnDrawGizmos()
    {
        DrawWaypoints(new Color(waypointColor.r, waypointColor.g, waypointColor.b, 0.3f));
    }

    private void OnDrawGizmosSelected()
    {
        // Draw brighter when selected
        DrawWaypoints(waypointColor);
    }

    private void DrawWaypoints(Color color)
    {
        // Get all child transforms (each child is a waypoint)
        Transform[] waypoints = GetComponentsInChildren<Transform>();
        
        if (waypoints.Length <= 1)
            return; // No waypoints or only parent

        Gizmos.color = color;
        
        int waypointIndex = 0;
        Transform previousWaypoint = null;

        for (int i = 0; i < waypoints.Length; i++)
        {
            // Skip the parent transform itself
            if (waypoints[i] == transform)
                continue;

            Transform currentWaypoint = waypoints[i];
            
            // Draw waypoint sphere
            Gizmos.DrawWireSphere(currentWaypoint.position, waypointRadius);
            Gizmos.DrawSphere(currentWaypoint.position, waypointRadius * 0.3f); // Small solid center

            // Draw waypoint number label
            if (showWaypointNumbers)
            {
#if UNITY_EDITOR
                UnityEditor.Handles.color = labelColor;
                UnityEditor.Handles.Label(
                    currentWaypoint.position + Vector3.up * (waypointRadius + 0.5f),
                    $"WP {waypointIndex}",
                    new GUIStyle()
                    {
                        fontSize = 12,
                        normal = new GUIStyleState() { textColor = labelColor },
                        alignment = TextAnchor.MiddleCenter
                    }
                );
#endif
            }

            // Draw connection line to previous waypoint
            if (showConnections && previousWaypoint != null)
            {
                Gizmos.DrawLine(previousWaypoint.position, currentWaypoint.position);
                
                // Draw arrow indicating direction
                DrawArrow(previousWaypoint.position, currentWaypoint.position, color);
            }

            previousWaypoint = currentWaypoint;
            waypointIndex++;
        }

        // Draw loop-back connection from last to first waypoint
        if (showLoopConnection && showConnections && waypointIndex >= 2)
        {
            Transform firstWaypoint = null;
            Transform lastWaypoint = previousWaypoint;

            // Find first waypoint (first child that's not parent)
            for (int i = 0; i < waypoints.Length; i++)
            {
                if (waypoints[i] != transform)
                {
                    firstWaypoint = waypoints[i];
                    break;
                }
            }

            if (firstWaypoint != null && lastWaypoint != null)
            {
                // Dashed line style for loop-back
                Gizmos.color = new Color(color.r, color.g, color.b, color.a * 0.5f);
                DrawDashedLine(lastWaypoint.position, firstWaypoint.position, 0.3f);
                
                // Draw arrow
                DrawArrow(lastWaypoint.position, firstWaypoint.position, Gizmos.color);
            }
        }
    }

    /// <summary>
    /// Draws a simple arrow from start to end position
    /// </summary>
    private void DrawArrow(Vector3 start, Vector3 end, Color color)
    {
        Vector3 direction = (end - start).normalized;
        float arrowLength = 0.4f;
        float arrowAngle = 25f;

        // Position arrow at midpoint
        Vector3 arrowBase = Vector3.Lerp(start, end, 0.5f);

        // Calculate arrow head points
        Vector3 right = Quaternion.LookRotation(direction) * Quaternion.Euler(0, 180 + arrowAngle, 0) * Vector3.forward;
        Vector3 left = Quaternion.LookRotation(direction) * Quaternion.Euler(0, 180 - arrowAngle, 0) * Vector3.forward;

        Gizmos.color = color;
        Gizmos.DrawRay(arrowBase, right * arrowLength);
        Gizmos.DrawRay(arrowBase, left * arrowLength);
    }

    /// <summary>
    /// Draws a dashed line between two points
    /// </summary>
    private void DrawDashedLine(Vector3 start, Vector3 end, float dashSize = 0.2f)
    {
        Vector3 direction = end - start;
        float distance = direction.magnitude;
        Vector3 normalizedDir = direction.normalized;

        float currentDistance = 0f;
        bool drawDash = true;

        while (currentDistance < distance)
        {
            Vector3 segmentStart = start + normalizedDir * currentDistance;
            float segmentLength = Mathf.Min(dashSize, distance - currentDistance);
            Vector3 segmentEnd = segmentStart + normalizedDir * segmentLength;

            if (drawDash)
            {
                Gizmos.DrawLine(segmentStart, segmentEnd);
            }

            currentDistance += segmentLength;
            drawDash = !drawDash;
        }
    }
}
