using UnityEngine;

namespace Assets.Scripts.Data.Control.ControlSurfaceProfiles
{
    [CreateAssetMenu(fileName = "SteppedControlProfile", menuName = "Aircraft/Controls/New Stepped Control Profile")]
    public class SteppedControlProfile : ControlSurfaceProfile
    {
        public DetentProfile detentProfile;
    }
}
