using System;
using UnityEngine;

/// <summary>
/// Defines how certain parameters are initialized.
/// </summary>
public enum InitializationSetting
{
    Automatic,
    Manual
}

/// <summary>
/// How the wing segments are put together.
/// </summary>
public enum InterpolationType
{
    Linear,
    Bezier,
    CatmullRom
}

/// <summary>
/// Defines the cross-section of a fuselage part.
/// </summary>
[Serializable]
public class Rib
{
    [Header("Interpolation")]

    [Tooltip("How this rib connects to the one after it (next highest z-index).")]
    public InterpolationType interpolation = InterpolationType.Linear;

    [Tooltip("How many interpolated segments to create between ribs (for non-linear interpolation).")]
    [Min(1)] public int segmentsPerRib = 15;

    [Tooltip("Controls how much bezier interpolation bulges.")]
    [Range(0.5f, 2f)] public float bezierControlScale = 1.1f; // TODO: Make this hidden based on interpolation.

    [Tooltip("Z-position of this rib.")]
    public float z;

    [Tooltip("Width and height of this rib.")]
    public Vector2 scale;

    [Tooltip("Offset of this rib from the center line.")]
    public Vector2 offset;

    [Tooltip("Shape this rib should make (2=circle, 4=square).")]
    [Min(0.1f)] public float shapeFactor = 2f;
}

public struct FuselageCrossSection
{
    public Vector3 currentOffset;
    public Vector2 currentRadius;
    public float currentZ;
    public float currentShapeFactor;
}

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
    public InterpolationType interpolation = InterpolationType.Linear;
    [Range(0.5f, 2f)] public float bezierControlScale = 1.1f;

    [Header("Positioning")]
    public float span;
    public float incidence;
    public float dihedral;
    public float sweep;

    [Header("Shape")]
    public bool closeEdges = true;
    public float rootChord;
    public float tipChord;
    public float twist;

    [Tooltip("How many rings this segment of the wing should be made out of.")]
    [Min(1)] public int vertsPerMeter = 10;

    public override string ToString()
    {
        return
            $"[Profile]\n" +
            $"AirfoilProfile: {airfoilProfile}\n" +
            $"SegmentType: {segmentType}\n" +
            $"Interpolation: {interpolation}\n" +
            $"BezierControlScale: {bezierControlScale:F2}\n\n" +

            $"[Positioning]\n" +
            $"Span: {span:F2}\n" +
            $"Incidence: {incidence:F2}\n" +
            $"Dihedral: {dihedral:F2}\n" +
            $"Sweep: {sweep:F2}\n\n" +

            $"[Shape]\n" +
            $"CloseEdges: {closeEdges}\n" +
            $"RootChord: {rootChord:F2}\n" +
            $"TipChord: {tipChord:F2}\n" +
            $"Twist: {twist:F2}\n" +
            $"Vertices Per Meter: {vertsPerMeter}";
    }
}

[Serializable]
public class AirfoilPhysicsData
{
    [Range(0f, 1f)] public float parasiticDragCoefficient = 0.5f;
    [Range(0.7f, 1f)] public float oswaldEfficiency = 0.85f;

    public static AirfoilPhysicsData Interpolate(AirfoilPhysicsData a, AirfoilPhysicsData b, float t)
    {
        return new AirfoilPhysicsData()
        {
            parasiticDragCoefficient = Mathf.Lerp(a.parasiticDragCoefficient, b.parasiticDragCoefficient, t),
            oswaldEfficiency = Mathf.Lerp(a.oswaldEfficiency, b.oswaldEfficiency, t)
        };
    }

    public override string ToString()
    {
        return
            $"Parasitic Drag Coefficient: {parasiticDragCoefficient} \n" +
            $"Oswald Efficiency: {oswaldEfficiency}";
    }
}

[Serializable]
public class AeroDefinition
{
    public AirfoilGeometryData[] geometryData;
    public AirfoilPhysicsData physicsData = new();
    public AnimationCurve liftCurve;

    public AeroDefinition(AirfoilGeometryData[] geometryData, AirfoilPhysicsData physicsData, AnimationCurve liftCurve)
    {
        this.geometryData = geometryData;
        this.physicsData = physicsData;
        this.liftCurve = liftCurve;
    }

    public override string ToString()
    {
        string geoDataStr = "";
        foreach (AirfoilGeometryData geoData in geometryData)
            geoDataStr += geoData.ToString() + "\n";

        return
            geoDataStr + "\n" + physicsData.ToString();
    }
}
