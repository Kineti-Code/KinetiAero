using Assets.Scripts.Types;
using UnityEngine;

namespace Assets.Scripts.Data.Aircraft.GeometricData
{
    /// <summary>
    /// Stores technical details of an airfoil needed for geometry generation.
    /// </summary>
    public class AirfoilProfile : ScriptableObject
    {
        /// <summary>
        /// Maximum camber relative to chord.
        /// </summary>
        public float MaxCamberRatio;
        /// <summary>
        /// Location of maximum camber as a percentage of chord.
        /// </summary>
        public float MaxCamberLocation;
        /// <summary>
        /// Maximum wing thickness relative to chord.
        /// </summary>
        public float MaxThicknessRatio;
        /// <summary>
        /// Coordinates for upper surface of airfoil.
        /// </summary>
        public Vector2[] upperSurface;
        /// <summary>
        /// Coordinates for lower surface of airfoil.
        /// </summary>
        public Vector2[] lowerSurface;

        /// <summary>
        /// Initializes an airfoil profile using dimensional data.
        /// </summary>
        /// <param name="airfoilData">Data for this airfoil.</param>
        public void Serialize(AirfoilDimensionData airfoilData)
        {
            MaxCamberRatio = airfoilData.maxCamberRatio;
            MaxCamberLocation = airfoilData.maxCamberLocation;
            MaxThicknessRatio = airfoilData.maxThicknessRatio;
            upperSurface = airfoilData.upperSurface;
            lowerSurface = airfoilData.lowerSurface;
        }
    }
}
