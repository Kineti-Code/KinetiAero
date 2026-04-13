using System;
using UnityEngine;

[CreateAssetMenu(fileName = "Airfoil Geometric Data Profile", menuName = "Aircraft/New Airfoil Geometric Data Profile")]
public class AirfoilGeometricData : ScriptableObject
{
    public AirfoilGeometryData[] geometricData;
}
