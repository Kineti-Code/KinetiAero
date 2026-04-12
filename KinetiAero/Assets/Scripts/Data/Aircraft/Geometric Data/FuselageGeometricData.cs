using System;
using UnityEngine;

namespace Assets.Scripts.Data.Aircraft
{
    [Serializable]
    public struct Rib
    {
        public float z;
        public Vector2 scale;
        public Vector2 offset;
        [Min(0.1f)] public float shapeFactor;
    }

    [CreateAssetMenu(fileName = "Ribs", menuName = "Aircraft/New Fuselage Cross Section")]
    public class FuselageGeometricData : ScriptableObject
    {
        public Rib[] ribs;
    }
}
