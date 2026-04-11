using Assets.Scripts.Aircraft.Data.AircraftProfiles;
using Assets.Scripts.Aircraft.Types.Dynamic;
using Assets.Scripts.Aircraft.Types.Static;
using Assets.Scripts.Mathematics;
using UnityEngine;

namespace Assets.Scripts.Aircraft.Aerodynamics.Airfoil
{
    public class Airfoil : AircraftBase, IFlightSurface
    {
        #region Datatypes

        /// <summary>
        /// Determines whether an airfoil is horizontal or vertical.
        /// </summary>
        public enum AirfoilOrientation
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

        #endregion

        [SerializeField] private AirfoilData airfoilData;
        private Vector3 SurfaceNormal => airfoilData.airfoilOrientation == AirfoilOrientation.Horizontal ? transform.up : -transform.right;
        private Vector3 SpanDirection => airfoilData.airfoilOrientation == AirfoilOrientation.Horizontal ? transform.right : transform.up;

        [Header("Dynamic Modifiers")]
        private float aoaOffset = 0f;

        public void Serialize(AirfoilData airfoilData)
        {
            this.airfoilData = airfoilData;
        }

        public AerodynamicForce GetForce(AircraftState aircraftState, AtmosphericState atmosphericState, float normalDynamicPressure)
        {
            AirfoilFlowData flowData = GetAirfoilData();
            WingFlowState wingFlowState = GetFlowState(aircraftState);

            // Calculate coefficients
            float sweptDynamicPressure = AeroMath.DynamicPressure(aircraftState.velocity.magnitude, atmosphericState.rho);
            float liftCoefficient = airfoilData.liftCurve.Evaluate(wingFlowState.airflowAngle); // Lift coefficient is based on angle of attack
            float criticalMach = AeroMath.WingCriticalMach(airfoilData.dimensions.thicknessRatio, liftCoefficient, airfoilData.dimensions.wingSweepAngle, airfoilData.kornFactor);
            float inducedDragCoefficient = AeroMath.InducedDragCoefficient(liftCoefficient, flowData.aspectRatio, airfoilData.oswaldEfficiency);
            float waveDragCoefficient = AeroMath.WaveDragCoefficient(atmosphericState.mach, criticalMach);

            // Calculate force magnitudes
            float parasiticDragMag = AeroMath.ParasiticDrag(normalDynamicPressure, flowData.planformArea, airfoilData.parasiticDragCoefficient);
            float inducedDragMag = AeroMath.InducedDrag(sweptDynamicPressure, flowData.planformArea, inducedDragCoefficient);
            float waveDragMag = AeroMath.WaveDrag(normalDynamicPressure, flowData.planformArea, waveDragCoefficient);
            float liftMag = AeroMath.Lift(sweptDynamicPressure, flowData.planformArea, liftCoefficient);

            AerodynamicForce appliedForce = new
            (
                aircraftState.velocity,
                SurfaceNormal,
                SpanDirection,
                liftMag,
                parasiticDragMag,
                inducedDragMag,
                waveDragMag,
                0f,
                transform.position
            );

            DebugData = new DebugData(
                wingFlowState.airflowAngle,
                atmosphericState.mach,
                aircraftState.velocity,
                appliedForce
            );

            return appliedForce;
        }

        #region Data Collection

        private AirfoilFlowData GetAirfoilData()
        {
            float planformArea = AeroMath.Area(airfoilData.dimensions.span, airfoilData.dimensions.mac);
            float aspectRatio = AeroMath.AspectRatio(airfoilData.dimensions.span, planformArea);

            return new AirfoilFlowData(planformArea, aspectRatio);
        }

        private WingFlowState GetFlowState(AircraftState currentAircraftState)
        {
            float wingSweepVelocity = AeroMath.WingsweepVelocity(currentAircraftState.velocity.magnitude, airfoilData.dimensions.wingSweepAngle); // If its a vertical surface find sideslip angle instead
            float airflowAngle;

            if (airfoilData.airfoilOrientation == AirfoilOrientation.Horizontal) airflowAngle = AeroMath.AngleOfAttack(currentAircraftState.velocity, transform);
            else airflowAngle = AeroMath.SideSlipAngle(currentAircraftState.velocity, transform);

            return new WingFlowState(wingSweepVelocity, airflowAngle - aoaOffset);
        }

        #endregion

        #region Modifiers

        public void ChangeAoAOffset(float newOffset)
        {
            aoaOffset = newOffset;
        }

        #endregion
    }
}