using Assets.Scripts.Aircraft.Control;
using Assets.Scripts.Aircraft.Types.Static;
using UnityEngine;

public class SteppedControlSurface : BaseControlSurface<SteppedSurfaceData>
{
    public override void ProcessInput(float normalizedInput)
    {
        int index = Mathf.RoundToInt(normalizedInput * (surfaceData.steppedProfile.detentProfile.detents.Length - 1));
        index = Mathf.Clamp(index, 0, surfaceData.steppedProfile.detentProfile.detents.Length - 1);
        float targetAngle = surfaceData.steppedProfile.detentProfile.detents[index];
        StartRotation(targetAngle);
    }

    public override float GetNormalizedRotation(float rawRotation)
    {
        float min = surfaceData.steppedProfile.detentProfile.detents[0];
        float max = surfaceData.steppedProfile.detentProfile.detents[^1];

        return InverseLerp(min, max, rawRotation);
    }
}
