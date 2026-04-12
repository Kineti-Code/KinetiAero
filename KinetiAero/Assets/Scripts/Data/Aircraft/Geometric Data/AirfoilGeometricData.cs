using System;
using UnityEngine;

public enum SegmentType
{
    Root,
    Body,
    Tip,
    Simple
}

[Serializable]
public class AirfoilGeometryData
{
    [Header("Profile")]
    public AirfoilProfile airfoilProfile;
    public SegmentType segmentType = SegmentType.Body;

    [Header("Positioning")]
    public float xPosition;
    public float verticalOffset;
    public float span;
    public float incidence;
    public float dihedral;
    public float sweep;

    [Header("Shape")]
    public bool closeEdges = true;
    [Min(1)] public int steps = 24;
    public float rootChord;
    public float tipChord;
    public float twist;
}

[CreateAssetMenu(fileName = "Airfoil Geometric Data Profile", menuName = "Aircraft/New Airfoil Geometric Data Profile")]
public class AirfoilGeometricData : ScriptableObject
{
    public AirfoilGeometryData[] geometricData;
}
