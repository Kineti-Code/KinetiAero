using UnityEngine;

namespace Assets.Scripts.Data.Aircraft.GeometricData
{
    /// <summary>
    /// Contains geometry and physics data to define aircraft wing.
    /// </summary>
    [CreateAssetMenu(fileName = "Airfoil Blueprints", menuName = "Aircraft/New Airfoil Blueprints")]
    public class AirfoilBlueprints : ScriptableObject
    {
        public AirfoilGeometryData[] geometryData;
        public AirfoilPhysicsData[] physicsData;
    }
}
