using Assets.Scripts.Mathematics;
using UnityEngine;

namespace Assets.Scripts.Aircraft.Aerodynamics
{
    public class Aerofoil : MonoBehaviour, IAircraftComponent
    {
        /// <summary>
        /// Determines whether an airfoil is horizontal or vertical.
        /// </summary>
        public enum AerofoilOrientation
        {
            /// <summary>
            /// Horizontal aerofoil manages aircraft pitch and lift generation. They usually have a higher width and a lower height.
            /// </summary>
            Horizontal,

            /// <summary>
            /// Vertical aerofoil manages aircraft yaw. They don't produce much lift and are taller than they are wide.
            /// </summary>
            Vertical
        }

        private struct WingFlowState
        {
            public float wingSweepVelocity;
            public float airflowAngle;

            public WingFlowState(float wingSweepVelocity, float airflowAngle)
            {
                this.wingSweepVelocity = wingSweepVelocity;
                this.airflowAngle = airflowAngle;
            }
        }

        [Header("Physical Properties")]
        public float wingSpan;
        public float wingMAC;
        public float wingSweepAngle;
        public float thicknessRatio;
        public float criticalMachOffset;
        private Vector3 SurfaceNormal => orientation == AerofoilOrientation.Horizontal ? transform.up : transform.forward;
        private Vector3 SpanDirection => orientation == AerofoilOrientation.Horizontal ? transform.forward : transform.up;

        [Tooltip("Models lift coefficient over angle of attack (aoa)")]
        public AnimationCurve liftCurve;

        public float oswaldEfficiency = 0.9f;
        public float parasiticDragCoefficient = 0.02f;

        [Header("Control settings")]
        public AerofoilOrientation orientation;
        public float surfaceDeflection;
        public float surfaceEffectiveness;

        [Header("Debug settings")]
        public bool showDebugLogs = true;
        public bool drawDebugGizmos = true;
        public float gizmoScale = 0.01f;

        [Header("Flight stats")]
        private DebugData debugData;

        public AerodynamicForce GetForce(AircraftState aircraftState, AtmosphericState atmosphericState, float normalDynamicPressure)
        {
            AirfoilData airfoilData = GetAirfoilData();
            WingFlowState flowState = GetFlowState(aircraftState);

            // Calculate coefficients
            float sweptDynamicPressure = AeroMath.DynamicPressure(aircraftState.velocity.magnitude, atmosphericState.rho);
            float liftCoefficient = GetLiftCoefficient(flowState);
            float criticalMach = AeroMath.WingCriticalMach(thicknessRatio, liftCoefficient, wingSweepAngle, criticalMachOffset);
            float inducedDragCoefficient = AeroMath.InducedDragCoefficient(liftCoefficient, airfoilData.aspectRatio, oswaldEfficiency);
            float waveDragCoefficient = AeroMath.WaveDragCoefficient(atmosphericState.mach, criticalMach);

            // Calculate force magnitudes
            float parasiticDragMag = AeroMath.ParasiticDrag(normalDynamicPressure, airfoilData.planformArea, parasiticDragCoefficient);
            float inducedDragMag = AeroMath.InducedDrag(sweptDynamicPressure, airfoilData.planformArea, inducedDragCoefficient);
            float waveDragMag = AeroMath.WaveDrag(normalDynamicPressure, airfoilData.planformArea, waveDragCoefficient);

            float dragMag = parasiticDragMag + inducedDragMag + waveDragMag;
            float liftMag = AeroMath.Lift(sweptDynamicPressure, airfoilData.planformArea, liftCoefficient);

            Vector3 netForce = AeroMath.ResolveForceVectors(aircraftState.velocity, liftMag, dragMag, SurfaceNormal, SpanDirection);

            // Update debugging data
            debugData = new DebugData(
                flowState.airflowAngle,
                atmosphericState.mach,
                liftMag,
                parasiticDragMag,
                inducedDragMag,
                waveDragMag,
                flowState.wingSweepVelocity * aircraftState.velocity.normalized,
                netForce
            );
            
            if (showDebugLogs) Debug.Log(debugData);

            return new AerodynamicForce(netForce, transform.position);
        }

        #region Data Collection

        private AirfoilData GetAirfoilData()
        {
            float planformArea = AeroMath.Area(wingSpan, wingMAC);
            float aspectRatio = AeroMath.AspectRatio(wingSpan, planformArea);

            return new AirfoilData(planformArea, aspectRatio);
        }

        private WingFlowState GetFlowState(AircraftState currentAircraftState)
        {
            float wingSweepVelocity = AeroMath.WingsweepVelocity(currentAircraftState.velocity.magnitude, wingSweepAngle); // If its a vertical surface find sideslip angle instead
            float airflowAngle;

            if (orientation == AerofoilOrientation.Horizontal) airflowAngle = AeroMath.AngleOfAttack(currentAircraftState.velocity, transform);
            else airflowAngle = AeroMath.SideSlipAngle(currentAircraftState.velocity, transform);

            return new WingFlowState(wingSweepVelocity, airflowAngle);
        }

        private float GetLiftCoefficient(WingFlowState currentWingFlowState)
        {
            float liftCoefficientDelta = AeroMath.ControlSurfaceLiftDelta(surfaceDeflection, surfaceEffectiveness);
            float liftCoefficient = liftCurve.Evaluate(currentWingFlowState.airflowAngle) + liftCoefficientDelta;

            return liftCoefficient;
        }

        #endregion

        #region Force Application

        private Vector3 ResolveForces(Vector3 velocity, float liftMag, float dragMag)
        {
            Vector3 dragDir = -velocity.normalized;

            Vector3 crossDir = orientation == AerofoilOrientation.Horizontal ? transform.right : transform.up;
            Vector3 liftDir = Vector3.Cross(dragDir, crossDir).normalized;

            Vector3 referenceAxis = (orientation == AerofoilOrientation.Horizontal) ? transform.up : transform.right;

            if (Vector3.Dot(liftDir, referenceAxis) < 0)
                liftDir = -liftDir;

            Vector3 dragVector = dragDir * dragMag;
            Vector3 liftVector = liftDir * liftMag;

            Vector3 netForce = dragVector + liftVector;

            return netForce;
        }

        #endregion

        private void OnDrawGizmos()
        {
            // 1. Visualize the actual Net Force Vector (Lift + Drag combined)
            // This is the most accurate representation of what the physics engine sees.
            Gizmos.color = Color.green;
            Gizmos.DrawRay(transform.position, debugData.netForce * gizmoScale);

            // 2. Draw Velocity (Yellow) - always helpful for orientation
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(transform.position, debugData.velocity);

            // 3. Optional: If you want to see Drag specifically
            Gizmos.color = Color.red;
            Vector3 dragVector = -debugData.velocity.normalized * debugData.GetNetDrag();
            Gizmos.DrawRay(transform.position, dragVector * gizmoScale);
        }
    }
}