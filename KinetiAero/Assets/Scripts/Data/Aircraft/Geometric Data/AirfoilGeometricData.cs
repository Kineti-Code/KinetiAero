using System;
using UnityEngine;

public enum SegmentType
{
    Body,
    Root,
    Tip
}

[Serializable]
public struct AirfoilGeometryData
{
    [Header("Profile")]
    public AirfoilProfile airfoilProfile;
    public SegmentType segmentType;

    [Header("Positioning")]
    public float xPosition;
    public float verticalOffset;
    public float span;
    public float incidence;
    public float dihedral;
    public float sweep;

    [Header("Shape")]
    public float rootChord;
    public float tipChord;
    public float twist;
}

[CreateAssetMenu(fileName = "Airfoil Geometric Data Profile", menuName = "Aircraft/New Airfoil Geometric Data Profile")]
public class AirfoilGeometricData : ScriptableObject
{
    public AirfoilGeometryData[] geometricData;
}
