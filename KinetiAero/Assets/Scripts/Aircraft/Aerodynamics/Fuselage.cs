using Assets.Scripts.Aircraft.Data.AircraftProfiles;
using Assets.Scripts.Aircraft.Types.Dynamic;
using Assets.Scripts.Aircraft.Types.Static;
using Assets.Scripts.Mathematics;
using UnityEngine;

namespace Assets.Scripts.Aircraft.Aerodynamics
{
    public class Fuselage : AircraftBase, IFlightSurface
    {
        [SerializeField] private FuselageData fuselageData;
        private float finenessRatio;

        private void Start()
        {
            finenessRatio = AeroMath.FinenessRatio(fuselageData.length, fuselageData.diameter);
        }

        public void Serialize(FuselageData fuselageData)
        {
            this.fuselageData = fuselageData;
        }

        public AerodynamicForce GetForce(AircraftState aircraftState, AtmosphericState atmosphericState, float normalDynamicPressure)
        {
            float aoa = AeroMath.AngleOfAttack(aircraftState.velocity, transform);
            float sideSlipAngle = AeroMath.SideSlipAngle(aircraftState.velocity, transform);

            // Get coefficients
            float liftCoefficient = fuselageData.bodyLiftSlope * aoa * Mathf.Deg2Rad;
            float criticalMach = AeroMath.BodyCriticalMach(finenessRatio, aoa, fuselageData.criticalMachOffset);
            float waveDragCoefficient = AeroMath.WaveDragCoefficient(atmosphericState.mach, criticalMach);
            
            // Get Force magnitudes
            float liftMag = AeroMath.Lift(normalDynamicPressure, fuselageData.frontalArea, liftCoefficient);
            float frontParasiticDragMag = AeroMath.ParasiticDrag(normalDynamicPressure, fuselageData.frontalArea, fuselageData.parasiticDragCoefficient);
            float sideParasiticDragMag = AeroMath.LateralDrag(normalDynamicPressure, fuselageData.sideArea, sideSlipAngle, fuselageData.sideslipDragCoefficient);
            float waveDragMag = AeroMath.WaveDrag(normalDynamicPressure, fuselageData.frontalArea, waveDragCoefficient);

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

            DebugData = new DebugData(
                aoa,
                atmosphericState.mach,
                aircraftState.velocity,
                appliedForce
            );

            return appliedForce;
        }
    }
}
