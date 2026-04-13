using System;
using UnityEngine;

namespace Assets.Scripts.Data.Aircraft
{
    [CreateAssetMenu(fileName = "Ribs", menuName = "Aircraft/New Fuselage Cross Section")]
    public class FuselageGeometricData : ScriptableObject
    {
        public Rib[] ribs;
    }
}
