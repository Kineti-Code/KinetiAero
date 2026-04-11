using UnityEngine;

namespace Assets.Scripts.Data.Control.ControlSurfaceProfiles
{
    [CreateAssetMenu(fileName = "LinearControlProfile", menuName = "Aircraft/Controls/New Linear Control Profile")]
    public class LinearControlProfile : ControlSurfaceProfile
    {
        public Vector2 bounds = new(-25, 25);
    }
}
