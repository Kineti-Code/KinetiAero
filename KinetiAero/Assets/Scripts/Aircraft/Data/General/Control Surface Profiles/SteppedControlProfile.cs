using UnityEngine;

namespace Assets.Scripts.Aircraft.Data.General.ControlSurfaceProfiles
{
    [CreateAssetMenu(fileName = "SteppedControlProfile", menuName = "Aircraft/Controls/New Stepped Control Profile")]
    public class SteppedControlProfile : ControlSurfaceProfile
    {
        public DetentProfile detentProfile;
    }
}
