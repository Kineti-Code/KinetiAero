using Assets.Scripts.Types;
using UnityEngine;

public class AirfoilProfile : ScriptableObject
{
    public float MaxCamberRatio { get; private set; }
    public float MaxCamberLocation { get; private set; }
    public float MaxThicknessRatio { get; private set; }
    public Vector2[] AirfoilCoords { get; private set; }
    public int LeadingEdgeIndex { get; private set; }
    public AnimationCurve LiftCurve { get; private set; }

    public void SerializeProfile(BaseAirfoilData airfoilData)
    {
        MaxCamberRatio = airfoilData.maxCamberRatio;
        MaxCamberLocation = airfoilData.maxCamberLocation;
        MaxThicknessRatio = airfoilData.maxThicknessRatio;
        AirfoilCoords = airfoilData.airfoilCoords;
        LeadingEdgeIndex = airfoilData.leadingEdgeIndex;
        LiftCurve = airfoilData.liftCurve;
    }
}
