using UnityEngine;

namespace Assets.Scripts.Data.Aircraft.Geometry
{
    /// <summary>
    /// Contains geometry and physics data to define aircraft wing
    /// </summary>
    [CreateAssetMenu(fileName = "Airfoil Geometry Data", menuName = "Aircraft/New Airfoil Geometry Data")]
    public class AirfoilGeometryData : ScriptableObject
    {
        public AirfoilGeometry[] geometryData;
    }
}
