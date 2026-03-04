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
        [SerializeField] private AirfoilProfile airfoilProfile;
        [SerializeField] private float wingSpan;
        [SerializeField] private float wingMAC;
        [SerializeField] private float oswaldEfficiency = 0.9f;
        [SerializeField] private float parasiticDragCoefficient = 0.02f;
        private Vector3 SurfaceNormal => airfoilProfile.orientation == AerofoilOrientation.Horizontal ? transform.up : -transform.right;
        private Vector3 SpanDirection => airfoilProfile.orientation == AerofoilOrientation.Horizontal ? transform.right : transform.up;

        [Header("Dynamic Modifiers")]
        private float aoaOffset = 0f;

        [Header("Debug settings")]
        public bool showDebugLogs = true;
        public bool drawDebugGizmos = true;
        public float gizmoScale = 0.01f;

        [Header("Flight stats")]
        private DebugData debugData;

        public AerodynamicForce GetForce(AircraftState aircraftState, AtmosphericState atmosphericState, float normalDynamicPressure)
        {
            AirfoilData airfoilData = GetAirfoilData();
            WingFlowState wingFlowState = GetFlowState(aircraftState);

            // Calculate coefficients
            float sweptDynamicPressure = AeroMath.DynamicPressure(aircraftState.velocity.magnitude, atmosphericState.rho);
            float liftCoefficient = airfoilProfile.liftCurve.Evaluate(wingFlowState.airflowAngle);
            float criticalMach = AeroMath.WingCriticalMach(airfoilProfile.thicknessRatio, liftCoefficient, airfoilProfile.wingSweepAngle, airfoilProfile.criticalMachOffset);
            float inducedDragCoefficient = AeroMath.InducedDragCoefficient(liftCoefficient, airfoilData.aspectRatio, oswaldEfficiency);
            float waveDragCoefficient = AeroMath.WaveDragCoefficient(atmosphericState.mach, criticalMach);

            // Calculate force magnitudes
            float parasiticDragMag = AeroMath.ParasiticDrag(normalDynamicPressure, airfoilData.planformArea, parasiticDragCoefficient);
            float inducedDragMag = AeroMath.InducedDrag(sweptDynamicPressure, airfoilData.planformArea, inducedDragCoefficient);
            float waveDragMag = AeroMath.WaveDrag(normalDynamicPressure, airfoilData.planformArea, waveDragCoefficient);

            float dragMag = parasiticDragMag + inducedDragMag + waveDragMag;
            float liftMag = AeroMath.Lift(sweptDynamicPressure, airfoilData.planformArea, liftCoefficient);

            Vector3 netForce = AeroMath.ResolveForceVectors(aircraftState.velocity, liftMag, dragMag, SurfaceNormal, SpanDirection);
            AerodynamicForce appliedForce = new(netForce, transform.position);

            // Update debugging data
            debugData = new DebugData(
                wingFlowState.airflowAngle,
                atmosphericState.mach,
                liftMag,
                parasiticDragMag,
                inducedDragMag,
                waveDragMag,
                wingFlowState.wingSweepVelocity * aircraftState.velocity.normalized,
                appliedForce
            );
            
            if (showDebugLogs) Debug.Log(debugData);

            return appliedForce;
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
            float wingSweepVelocity = AeroMath.WingsweepVelocity(currentAircraftState.velocity.magnitude, airfoilProfile.wingSweepAngle); // If its a vertical surface find sideslip angle instead
            float airflowAngle;

            if (airfoilProfile.orientation == AerofoilOrientation.Horizontal) airflowAngle = AeroMath.AngleOfAttack(currentAircraftState.velocity, transform);
            else airflowAngle = AeroMath.SideSlipAngle(currentAircraftState.velocity, transform);

            return new WingFlowState(wingSweepVelocity, airflowAngle - aoaOffset);
        }

        #endregion

        #region Force Application

        private Vector3 ResolveForces(Vector3 velocity, float liftMag, float dragMag)
        {
            Vector3 dragDir = -velocity.normalized;

            Vector3 crossDir = airfoilProfile.orientation == AerofoilOrientation.Horizontal ? transform.right : transform.up;
            Vector3 liftDir = Vector3.Cross(dragDir, crossDir).normalized;

            Vector3 referenceAxis = (airfoilProfile.orientation == AerofoilOrientation.Horizontal) ? transform.up : transform.right;

            if (Vector3.Dot(liftDir, referenceAxis) < 0)
                liftDir = -liftDir;

            Vector3 dragVector = dragDir * dragMag;
            Vector3 liftVector = liftDir * liftMag;

            Vector3 netForce = dragVector + liftVector;

            return netForce;
        }

        #endregion

        #region Modifiers

        public void ChangeAoAOffset(float newOffset)
        {
            aoaOffset = newOffset;
        }

        #endregion

        private void OnDrawGizmos()
        {
            if (!drawDebugGizmos) return;

            // Move this to 
            //// 2. Draw Velocity (Yellow) - always helpful for orientation
            //Gizmos.color = Color.yellow;
            //Gizmos.DrawRay(debugData.appliedForce.position, debugData.velocity);

            // 3. Optional: If you want to see Drag specifically
            Gizmos.color = Color.red;
            Vector3 dragVector = -debugData.velocity.normalized * debugData.GetNetDrag();
            Gizmos.DrawRay(debugData.appliedForce.position, dragVector * gizmoScale);

            // 1. Visualize the actual Net Force Vector (Lift + Drag combined)
            // This is the most accurate representation of what the physics engine sees.
            Gizmos.color = Color.green;
            Gizmos.DrawRay(debugData.appliedForce.position, (debugData.appliedForce.force - dragVector) * gizmoScale);
        }
    }
}