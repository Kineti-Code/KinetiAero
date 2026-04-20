using Assets.Scripts.Types;
using UnityEngine;

public class AirfoilProfile : ScriptableObject
{
    public float MaxCamberRatio;
    public float MaxCamberLocation;
    public float MaxThicknessRatio;
    public Vector2[] AirfoilCoords;
    public int LeadingEdgeIndex;

    public void SerializeProfile(AirfoilDimensionData airfoilData)
    {
        MaxCamberRatio = airfoilData.maxCamberRatio;
        MaxCamberLocation = airfoilData.maxCamberLocation;
        MaxThicknessRatio = airfoilData.maxThicknessRatio;
        AirfoilCoords = airfoilData.airfoilCoords;
        LeadingEdgeIndex = airfoilData.leadingEdgeIndex;
    }
}
