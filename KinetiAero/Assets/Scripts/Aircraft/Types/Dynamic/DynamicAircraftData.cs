using UnityEngine;

namespace Assets.Scripts.Aircraft.Types.Dynamic
{
    public struct AirfoilFlowData
    {
        public float planformArea;
        public float aspectRatio;

        public AirfoilFlowData(float planformArea, float aspectRatio)
        {
            this.planformArea = planformArea;
            this.aspectRatio = aspectRatio;
        }
    }

    public struct DebugData
    {
        public float aoa;
        public float mach;

        public Vector3 velocity;
        public AerodynamicForce aeroForce;

        public DebugData(float aoa, float mach, Vector3 velocity, AerodynamicForce aeroForce)
        {
            this.aoa = aoa;
            this.mach = mach;
            this.velocity = velocity;
            this.aeroForce = aeroForce;
        }

        public readonly override string ToString()
        {
            return $"<color=cyan>[AERO]</color> " +
                   $"AoA: {aoa:F1}° | Mach: {mach:F2} | " +
                   $"Velocity: {velocity:F2}m/s | " +
                   $"Aero Force: {aeroForce}";
        }
    }

    public struct AerodynamicForce
    {
        public Vector3 lift;

        public Vector3 parasiticDrag;
        public Vector3 inducedDrag;
        public Vector3 waveDrag;

        public Vector3 thrust;

        public Vector3 position;

        public AerodynamicForce(Vector3 velocity, Vector3 surfaceNormal, Vector3 spanDirection, float liftMag, float parasiticDragMag, float inducedDragMag, float waveDragMag, float thrustMag, Vector3 position)
        {
            if (velocity.sqrMagnitude < 0.001f)
            {
                lift = parasiticDrag = inducedDrag = waveDrag = thrust = Vector3.zero;
                this.position = position;
                return;
            }

            Vector3 dragDir = -velocity.normalized;
            Vector3 liftDir = Vector3.Cross(dragDir, spanDirection).normalized; // Perpendicular to drag in the upwards direction
            Vector3 thrustDir = velocity.normalized; // Opposite direction of drag

            if (Vector3.Dot(liftDir, surfaceNormal) < 0)
                liftDir *= -1;

            lift = liftDir * liftMag;
            parasiticDrag = dragDir * parasiticDragMag;
            inducedDrag = dragDir * inducedDragMag;
            waveDrag = dragDir * waveDragMag;
            thrust = thrustDir * thrustMag;
            this.position = position;
        }

        public AerodynamicForce(Vector3 lift, Vector3 parasiticDrag, Vector3 inducedDrag, Vector3 waveDrag, Vector3 thrust, Vector3 position)
        {
            this.lift = lift;
            this.parasiticDrag = parasiticDrag;
            this.inducedDrag = inducedDrag;
            this.waveDrag = waveDrag;
            this.thrust = thrust;
            this.position = position;
        }

        public readonly Vector3 DragSummation()
        {
            return parasiticDrag + inducedDrag + waveDrag;
        }

        public readonly Vector3 ForceSummation()
        {
            return lift + DragSummation() + thrust;
        }

        public static AerodynamicForce operator +(AerodynamicForce a, AerodynamicForce b)
        {
            float magA = a.ForceSummation().magnitude;
            float magB = b.ForceSummation().magnitude;
            float totalMag = magA + magB;

            Vector3 combinedPos = a.position;

            if (totalMag > 0.001f)
                combinedPos = (a.position * magA + b.position * magB) / totalMag; // Find the average of the two force positions

            return new AerodynamicForce(
                a.lift + b.lift,
                a.parasiticDrag + b.parasiticDrag,
                a.inducedDrag + b.inducedDrag,
                a.waveDrag + b.waveDrag,
                a.thrust + b.thrust,
                combinedPos
            );
        }

        public readonly override string ToString()
        {
            return $"Lift: {lift:F2} | " +
                   $"Parasitic Drag: {parasiticDrag:F2} | " +
                   $"Induced Drag: {inducedDrag:F2} | " +
                   $"Wave Drag: {waveDrag:F2} | " +
                   $"Thrust: {thrust:F2} | " +
                   $"Position: {position:F2}";
        }
    }
}
