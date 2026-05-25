using UnityEngine;

namespace Assets.Scripts.Data.Aircraft.Physics
{
    [CreateAssetMenu(fileName = "Airfoil Physics Data", menuName = "Aircraft/New Airfoil Physics Data")]
    public class AirfoilPhysicsData : ScriptableObject
    {
        public AirfoilPhysics physics;
    }
}
