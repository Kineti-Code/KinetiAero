using Assets.Scripts.Types;
using UnityEngine;

public class AirfoilProfile : ScriptableObject
{
    public float MaxCamberRatio;
    public float MaxCamberLocation;
    public float MaxThicknessRatio;
    public Vector2[] upperSurface;
    public Vector2[] lowerSurface;

    public void Serialize(AirfoilDimensionData airfoilData)
    {
        MaxCamberRatio = airfoilData.maxCamberRatio;
        MaxCamberLocation = airfoilData.maxCamberLocation;
        MaxThicknessRatio = airfoilData.maxThicknessRatio;
        upperSurface = airfoilData.upperSurface;
        lowerSurface = airfoilData.lowerSurface;
    }
}
