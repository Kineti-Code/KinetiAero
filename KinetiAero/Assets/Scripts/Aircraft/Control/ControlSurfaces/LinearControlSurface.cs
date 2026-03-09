using Assets.Scripts.Aircraft.Types.Static;
using UnityEngine;

namespace Assets.Scripts.Aircraft.Control.ControlSurfaces
{
    public class LinearControlSurface : BaseControlSurface<LinearSurfaceData>
    {
        public override void ProcessInput(float input)
        {
            float modifiedInput = surfaceData.reverse ? (1f - input) : input;
            float targetAngle = Mathf.Lerp(surfaceData.linearProfile.bounds.x, surfaceData.linearProfile.bounds.y, modifiedInput);
            float finalDeflection = targetAngle * InversionSign;
            StartRotation(finalDeflection);
        }

        public override float GetNormalizedRotation(float rawAngle)
        {
            float logicalAngle = rawAngle * InversionSign;

            float min = surfaceData.linearProfile.bounds.x;
            float max = surfaceData.linearProfile.bounds.y;

            return InverseLerp(min, max, logicalAngle);
        }
    }
}
