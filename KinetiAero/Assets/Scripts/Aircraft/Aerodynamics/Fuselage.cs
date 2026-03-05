using Assets.Scripts.Mathematics;
using UnityEngine;

namespace Assets.Scripts.Aircraft.Aerodynamics
{
    public class Fuselage : MonoBehaviour, IAircraftComponent
    {
        [Header("Physical Properties")]
        public float frontalArea;
        public float sideArea;

        public float length;
        public float diameter;

        public float bodyLiftSlope;

        public float parasiticDragCoefficient;
        public float sideslipDragCoefficient;

        public float criticalMachOffset;

        private float finenessRatio;

        [Header("Debug settings")]
        public bool showDebugLogs = true;
        public bool drawDebugGizmos = true;
        public float gizmoScale = 0.01f;

        [Header("Flight stats")]
        private DebugData debugData;

        private void Start()
        {
            finenessRatio = AeroMath.FinenessRatio(length, diameter);
        }

        public AerodynamicForce GetForce(AircraftState aircraftState, AtmosphericState atmosphericState, float normalDynamicPressure)
        {
            float aoa = AeroMath.AngleOfAttack(aircraftState.velocity, transform);
            float sideSlipAngle = AeroMath.SideSlipAngle(aircraftState.velocity, transform);

            // Get coefficients
            float liftCoefficient = bodyLiftSlope * aoa * Mathf.Deg2Rad;
            float criticalMach = AeroMath.BodyCriticalMach(finenessRatio, aoa, criticalMachOffset);
            float waveDragCoefficient = AeroMath.WaveDragCoefficient(atmosphericState.mach, criticalMach);
            
            // Get Force magnitudes
            float liftMag = AeroMath.Lift(normalDynamicPressure, frontalArea, liftCoefficient);
            float frontParasiticDragMag = AeroMath.ParasiticDrag(normalDynamicPressure, frontalArea, parasiticDragCoefficient);
            float sideParasiticDragMag = AeroMath.LateralDrag(normalDynamicPressure, sideArea, sideSlipAngle, sideslipDragCoefficient);
            float waveDragMag = AeroMath.WaveDrag(normalDynamicPressure, frontalArea, waveDragCoefficient);

            AerodynamicForce appliedForce = new(
                aircraftState.velocity,
                transform.up,
                transform.right,
                liftMag,
                frontParasiticDragMag + sideParasiticDragMag,
                0f,
                waveDragMag,
                0f,
                transform.position
            );

            return appliedForce;
        }

        private void OnDrawGizmos()
        {
            if (!drawDebugGizmos) return;

            Gizmos.color = Color.green;
            Gizmos.DrawRay(debugData.aeroForce.position, debugData.aeroForce.lift * gizmoScale);

            // 3. Optional: If you want to see Drag specifically
            Gizmos.color = Color.red;
            Vector3 dragVector = debugData.aeroForce.DragSummation();
            Gizmos.DrawRay(debugData.aeroForce.position, dragVector * gizmoScale);
        }
    }
}
