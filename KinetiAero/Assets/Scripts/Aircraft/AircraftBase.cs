using UnityEngine;
using UnityEngine.Rendering;

public class AircraftBase : MonoBehaviour, IAeroDebug
{
    [Header("Debugging")]
    private bool showDebugLogs;
    private bool showDebugGizmos;
    private float gizmoScale;

    public bool ShowDebugLogs
    {
        get => showDebugLogs;
        set => showDebugLogs = value;
    }

    public bool ShowDebugGizmos
    {
        get => showDebugGizmos;
        set => showDebugGizmos = value;
    }

    public float GizmoScale
    {
        get => gizmoScale;
        set => gizmoScale = value;
    }

    public void LogForces(AerodynamicForce force)
    {
        if (showDebugLogs) Debug.Log(force);
    }

    public virtual void DrawGizmos(AerodynamicForce aeroForce)
    {
        if (!showDebugGizmos) return;

        // Draw drag
        Gizmos.color = Color.red;
        Gizmos.DrawRay(aeroForce.position, aeroForce.DragSummation() * gizmoScale);

        // Draw lift
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(aeroForce.position, aeroForce.lift * gizmoScale);

        // Draw thrust
        Gizmos.color = Color.black;
        Gizmos.DrawRay(aeroForce.position, aeroForce.thrust * gizmoScale);
    }
}
