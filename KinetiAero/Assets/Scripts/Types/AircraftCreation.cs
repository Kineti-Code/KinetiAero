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

[Serializable]
public class AirfoilPhysicsData
{
    [Range(0f, 1f)] public float parasiticDragCoefficient = 0.5f;
    [Range(0.7f, 1f)] public float oswaldEfficiency = 0.85f;
}

[Serializable]
public class AeroBlueprint
{
    public AirfoilGeometryData geometryData = new();
    public AirfoilPhysicsData physicsData = new();
    public InitializationSetting liftCurveGenerationSetting;
    [Range(1f, 1.1f)] public float camberEffectivenessFactor = 1.05f;
    public AnimationCurve liftCurve;

    public AeroBlueprint(
        AirfoilProfile airfoilProfile,
        SegmentType segmentType,
        InterpolationType interpolationType,
        float bezierControlScale,
        float xPosition,
        float verticalOffset,
        float span,
        float incidence,
        float dihedral,
        float sweep,
        bool closeEdges,
        int steps,
        float rootChord,
        float tipChord,
        float twist,
        float parasiticDragCoefficient,
        float oswaldEfficiency,
        InitializationSetting liftCurveGenerationSetting,
        float camberEffectivenessFactor,
        AnimationCurve liftCurve
    )
    {
        geometryData.airfoilProfile = airfoilProfile;
        geometryData.segmentType = segmentType;
        geometryData.interpolation = interpolationType;
        geometryData.bezierControlScale = bezierControlScale;
        geometryData.xPosition = xPosition;
        geometryData.verticalOffset = verticalOffset;
        geometryData.span = span;
        geometryData.incidence = incidence;
        geometryData.dihedral = dihedral;
        geometryData.sweep = sweep;
        geometryData.closeEdges = closeEdges;
        geometryData.steps = steps;
        geometryData.rootChord = rootChord;
        geometryData.tipChord = tipChord;
        geometryData.twist = twist;

        physicsData.parasiticDragCoefficient = Mathf.Clamp(parasiticDragCoefficient, 0f, 1f);
        physicsData.oswaldEfficiency = Mathf.Clamp(oswaldEfficiency, 0.7f, 1f);

        this.liftCurveGenerationSetting = liftCurveGenerationSetting;
        this.camberEffectivenessFactor = Mathf.Clamp(camberEffectivenessFactor, 1f, 1.1f);
        this.liftCurve = liftCurve;
    }
}

[Serializable]
public class AeroDefinition
{
    public AirfoilGeometryData geometryData = new();
    public AirfoilPhysicsData physicsData = new();
    public AnimationCurve liftCurve;

    public AeroDefinition(
        AirfoilProfile airfoilProfile,
        SegmentType segmentType,
        InterpolationType interpolationType,
        float bezierControlScale,
        float xPosition,
        float verticalOffset,
        float span,
        float incidence,
        float dihedral,
        float sweep,
        bool closeEdges,
        int steps,
        float rootChord,
        float tipChord,
        float twist,
        float parasiticDragCoefficient,
        float oswaldEfficiency,
        AnimationCurve liftCurve
    )
    {
        geometryData.airfoilProfile = airfoilProfile;
        geometryData.segmentType = segmentType;
        geometryData.interpolation = interpolationType;
        geometryData.bezierControlScale = bezierControlScale;
        geometryData.xPosition = xPosition;
        geometryData.verticalOffset = verticalOffset;
        geometryData.span = span;
        geometryData.incidence = incidence;
        geometryData.dihedral = dihedral;
        geometryData.sweep = sweep;
        geometryData.closeEdges = closeEdges;
        geometryData.steps = steps;
        geometryData.rootChord = rootChord;
        geometryData.tipChord = tipChord;
        geometryData.twist = twist;

        physicsData.parasiticDragCoefficient = Mathf.Clamp(parasiticDragCoefficient, 0f, 1f);
        physicsData.oswaldEfficiency = Mathf.Clamp(oswaldEfficiency, 0.7f, 1f);

        this.liftCurve = liftCurve;
    }
}
