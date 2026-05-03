using UnityEngine;

namespace Assets.Scripts.Data.Aircraft.GeometricData
{
    /// <summary>
    /// Contains data to define a fuselage.
    /// </summary>
    [CreateAssetMenu(fileName = "Ribs", menuName = "Aircraft/New Fuselage Cross Section")]
    public class FuselageGeometricData : ScriptableObject
    {
        public Rib[] ribs;
    }
}
