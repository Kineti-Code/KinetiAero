using Assets.Scripts.Mathematics;
using UnityEngine;

namespace Assets.Scripts.Aircraft.Aerodynamics
{
    public class Fuselage : MonoBehaviour, IAircraftComponent
    {
        public AerodynamicForce GetForce(AircraftState aircraftState, AtmosphericState atmosphericState, float normalDynamicPressure)
        {
            // Get lift
            // Get parasitic drag
            // Get wave drag

            return new AerodynamicForce(Vector3.zero, Vector3.zero);
        }
    }
}
