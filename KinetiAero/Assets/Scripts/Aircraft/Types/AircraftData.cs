using UnityEngine;

public struct AirfoilData
{
    public float planformArea;
    public float aspectRatio;

    public AirfoilData(float planformArea, float aspectRatio)
    {
        this.planformArea = planformArea;
        this.aspectRatio = aspectRatio;
    }
}

public struct DebugData
{
    public float aoa;
    public float mach;

    public float lift;
    public float parasiticDrag;
    public float inducedDrag;
    public float waveDrag;

    public Vector3 velocity;
    public AerodynamicForce appliedForce;

    public DebugData(float aoa, float mach, float lift, float parasiticDrag, float inducedDrag, float waveDrag, Vector3 velocity, AerodynamicForce appliedForce)
    {
        this.aoa = aoa;
        this.mach = mach;

        this.lift = lift;
        this.parasiticDrag = parasiticDrag;
        this.inducedDrag = inducedDrag;
        this.waveDrag = waveDrag;

        this.velocity = velocity;

        this.appliedForce = appliedForce;
    }

    public readonly float GetNetDrag()
    {
        return parasiticDrag + inducedDrag + waveDrag;
    }

    public readonly override string ToString()
    {
        float totalDrag = parasiticDrag + inducedDrag + waveDrag;

        return $"<color=cyan>[AERO]</color> " +
               $"AoA: {aoa:F1}° | Mach: {mach:F2} | " +
               $"Lift: {lift:F0}N | " +
               $"Total Drag: {totalDrag:F0}N " +
               $"(P: {parasiticDrag:F0}N, I: {inducedDrag:F0}N, W: {waveDrag:F0}N) | " +
               $"Velocity: {velocity:F2}m/s | " +
               $"Applied Force: {appliedForce}";
    }
}
