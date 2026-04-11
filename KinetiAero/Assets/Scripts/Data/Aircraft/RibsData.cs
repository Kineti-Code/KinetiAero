using System;
using UnityEngine;

namespace Assets.Scripts.Aircraft.Aerodynamics.Fuselage
{
    [Serializable]
    public struct Rib
    {
        public float z;
        public Vector2 scale;
        public Vector2 offset;
        [Min(0)] public float shapeFactor;
    }

    [CreateAssetMenu(fileName = "Ribs", menuName = "Aircraft/New Fuselage Cross Section")]
    public class RibsData : ScriptableObject
    {
        public Rib[] ribs;
    }
}
