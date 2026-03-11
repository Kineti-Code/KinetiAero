using UnityEngine;

namespace Assets.Scripts.Aircraft.Data.General.ControlSurfaceProfiles
{
    [CreateAssetMenu(fileName = "BinaryControlProfile", menuName = "Aircraft/Controls/New Binary Control Profile")]
    public class BinaryControlProfile : ControlSurfaceProfile
    {
        public float closedAngle = 0f;
        public float openAngle = 60f;
    }
}
