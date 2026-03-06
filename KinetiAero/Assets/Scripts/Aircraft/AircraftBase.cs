using Assets.Scripts.Aircraft.Data.AircraftProfiles;
using Assets.Scripts.Aircraft.Types.Dynamic;
using UnityEngine;
using UnityEngine.Rendering;

public abstract class AircraftBase : MonoBehaviour, IAeroDebug, IAircraftComponent
{
    [Header("Debugging")]
    [SerializeField] private bool showDebugLogs;
    [SerializeField] private bool showDebugGizmos;
    [SerializeField] private float gizmoScale = 0.01f;
    private DebugData debugData;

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

    public DebugData DebugData
    {
        get => debugData;
        set => debugData = value;
    }

    protected virtual void Update()
    {
        if (showDebugLogs) LogForces(DebugData);
    }

    private void OnDrawGizmos()
    {
        if (Application.isPlaying && ShowDebugGizmos) DrawGizmos(DebugData.aeroForce);
    }

    public abstract void Serialize(IAircraftData data);

    public void LogForces(DebugData debugData)
    {
        Debug.Log(debugData);
    }

    public virtual void DrawGizmos(AerodynamicForce aeroForce)
    {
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
