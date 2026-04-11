using Assets.Scripts.Physical.Aircraft;
using UnityEngine;

namespace Assets.Scripts.Data.Control.ControlSurfaceProfiles
{
    public abstract class ControlSurfaceProfile : ScriptableObject
    {
        public string channel;
        public Airfoil.AirfoilOrientation orientation;
        public float travelSpeed;
        public AnimationCurve sensitivityCurve = AnimationCurve.Linear(0, 0, 1, 1);
    }
}
