using Assets.Scripts.Aircraft.Aerodynamics.Airfoil;
using UnityEngine;

namespace Assets.Scripts.Aircraft.Data.General
{
    public abstract class ControlSurfaceProfile : ScriptableObject
    {
        public string channel;
        public Airfoil.AirfoilOrientation orientation;
        public float travelSpeed;
        public AnimationCurve sensitivityCurve = AnimationCurve.Linear(0, 0, 1, 1);
    }
}
