using Assets.Scripts.Data.Aircraft.Geometry;
using Assets.Scripts.Data.Aircraft.Physics;
using Assets.Scripts.Mathematics;
using System;
using UnityEditor.ShaderGraph.Internal;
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
public enum FuselageInterpolationType
{
    Linear,
    Bezier,
    CatmullRom
}

public enum WingInterpolationType
{
    Linear,
    CatmullRom
}

public enum StitchDirection
{
    Clockwise,
    CounterClockwise
}

/// <summary>
/// Defines the cross-section of a fuselage part.
/// </summary>
[Serializable]
public class Rib
{
    [Header("Interpolation")]

    [Tooltip("How this rib connects to the one after it (next highest z-index).")]
    public FuselageInterpolationType interpolation = FuselageInterpolationType.Linear;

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

[Serializable]
public class AirfoilGeometry
{
    [Header("Profile")]

    [Tooltip("Defines the basic cross-section of this wing segment.")]
    public AirfoilProfile airfoilProfile;

    [Tooltip("How continuously changing angles & lengths change over the segment span.")]
    public WingInterpolationType interpolation = WingInterpolationType.Linear;

    [Header("Positioning")]

    [Tooltip("Span (side-to-side length) of this wing segment.")]
    [Min(0.001f)] public float span;

    [Tooltip("Angle of attack for root of this wing segment. " +
        "Interpolated with the incidence of next wing segment.")]
    [Range(-90f, 90f)] public float incidence;

    [Tooltip("How much the wing segment tilts up from the root to the tip. " +
        "Interpolated from tip angle of previous segment.")]
    [Range(-90f, 90f)] public float dihedral;

    [Tooltip("Angle between the back of the root and tip of this segment. " +
        "Interpolated from tip of previous segment.")]
    [Range(-90f, 90f)] public float sweep;

    [Header("Shape")]

    [Tooltip("Whether to cap the edges of this wing segment. " +
        "Will only cap an edge if does not have a neighbor.")]
    public bool closeEdges = true;

    [Tooltip("Chord length at the root of this wing segment.")]
    [Min(0.001f)] public float rootChord;

    [Tooltip("Chord length at the tip of this wing segment.")]
    [Min(0.001f)] public float tipChord;

    [Tooltip("Change in angle of incidence from root to tip of this wing segment.")]
    [Range(-90f, 90f)] public float twist;

    public float PlanformArea
    {
        get { return AeroMath.PlanformArea(span, rootChord, tipChord); }
    }

    public AirfoilGeometry(AirfoilProfile airfoilProfile, WingInterpolationType interpolation, float span, float incidence, float dihedral, float sweep, bool closeEdges, float rootChord, float tipChord, float twist)
    {
        this.airfoilProfile = airfoilProfile;
        this.interpolation = interpolation;
        this.span = span;
        this.incidence = incidence;
        this.dihedral = dihedral;
        this.sweep = sweep;
        this.closeEdges = closeEdges;
        this.rootChord = rootChord;
        this.tipChord = tipChord;
        this.twist = twist;
    }

    public override string ToString()
    {
        return
            $"[Profile]\n" +
            $"AirfoilProfile: {airfoilProfile}\n" +
            $"Interpolation: {interpolation}\n" +

            $"[Positioning]\n" +
            $"Span: {span:F2}\n" +
            $"Incidence: {incidence:F2}\n" +
            $"Dihedral: {dihedral:F2}\n" +
            $"Sweep: {sweep:F2}\n\n" +

            $"[Shape]\n" +
            $"CloseEdges: {closeEdges}\n" +
            $"RootChord: {rootChord:F2}\n" +
            $"TipChord: {tipChord:F2}\n";
    }
}

[Serializable]
public class WingControlGeometryData
{
    public AileronGeometryData[] aileronData;

    public float RollMomentArm(float fuselageRadius, float wingSemiSpan, float wingChord)
    {
        float sum = 0;

        foreach (AileronGeometryData aileron in aileronData)
            sum += (aileron.GetCentroid(wingSemiSpan) + fuselageRadius) * aileron.GetPlanformArea(wingSemiSpan, wingChord);

        return sum / AileronPlanformArea(wingSemiSpan, wingChord);
    }

    public float AileronSpan(float wingSemiSpan)
    {
        float totalSpan = 0f;

        foreach (AileronGeometryData aileron in aileronData)
            totalSpan += aileron.GetSpan(wingSemiSpan);

        return 2f * totalSpan;
    }

    public float AileronPlanformArea(float wingSemiSpan, float wingChord)
    {
        float totalArea = 0f;

        foreach (AileronGeometryData aileron in aileronData)
            totalArea += aileron.GetPlanformArea(wingSemiSpan, wingChord);

        return 2f * totalArea;
    }
}

[Serializable]
public class AileronGeometryData
{
    private enum PositionType
    {
        Relative,
        Absolute
    }

    [Header("Settings")]
    [SerializeField] private PositionType positioningType;

    [Header("Relative Positioning")]
    [SerializeField, Range(0f, 1f)] private float inboardPercentage;
    [SerializeField, Range(0f, 1f)] private float outboardPercentage;
    [SerializeField, Range(0f, 1f)] private float chordPercentage;

    [Header("Absolute Positioning")]
    [SerializeField, Min(0f)] private float startPos;
    [SerializeField, Min(0f)] private float span;
    [SerializeField, Min(0f)] private float chord;

    /// <summary>
    /// Calculates spanwise position of the start of this control surface relative to the span.
    /// </summary>
    /// <param name="wingSemiSpan">Span of a single wing (meters).</param>
    /// <returns>Spanwise position of inboard position of this surface (meters) from the wing root.</returns>
    public float GetStartPos(float wingSemiSpan)
    {
        return positioningType == PositionType.Relative
            ? inboardPercentage * wingSemiSpan 
            : startPos;
    }

    /// <summary>
    /// Calculates span of this control surface.
    /// </summary>
    /// <param name="wingSemiSpan">Span of a single wing (meters).</param>
    /// <returns>Span of this control surface (meters).</returns>
    public float GetSpan(float wingSemiSpan)
    {
        return positioningType == PositionType.Relative
            ? outboardPercentage - inboardPercentage * wingSemiSpan 
            : span;
    }

    /// <summary>
    /// Calculates chord length of this control surface.
    /// </summary>
    /// <param name="wingChord">Average chord length of the wing at the position of this control surface (meters).</param>
    /// <returns>Chord length of the control surface (meters).</returns>
    public float GetChord(float wingChord)
    {
        return positioningType == PositionType.Relative 
            ? chordPercentage * wingChord
            : chord;
    }

    /// <summary>
    /// Calculates planform area of this control surface.
    /// </summary>
    /// <param name="wingSemiSpan">Span of a single wing (meters).</param>
    /// <param name="wingChord">Average wing chord at this control surface (meters).</param>
    /// <returns>Planform area of the control surface (meters^2).</returns>
    public float GetPlanformArea(float wingSemiSpan, float wingChord)
    {
        return positioningType == PositionType.Relative
            ? AeroMath.PlanformArea(GetSpan(wingSemiSpan), GetChord(wingChord))
            : AeroMath.PlanformArea(span, chord);
    }

    /// <summary>
    /// Finds center of this control surface in relation to wing span.
    /// </summary>
    /// <param name="wingSemiSpan">Span of a single wing (meters).</param>
    /// <returns>Span position of the center of this control surface (meters).</returns>
    public float GetCentroid(float wingSemiSpan)
    {
        float startPos = GetStartPos(wingSemiSpan);
        float span = GetSpan(wingSemiSpan);

        return startPos + (span * 0.5f);
    }
}

[Serializable]
public class AirfoilPhysics
{
    [Range(0f, 1f)] public float parasiticDragCoefficient = 0.5f;
    [Range(0.7f, 1f)] public float oswaldEfficiency = 0.85f;
    
    public override string ToString()
    {
        return
            $"Parasitic Drag Coefficient: {parasiticDragCoefficient} \n" +
            $"Oswald Efficiency: {oswaldEfficiency}";
    }
}

// TODO: Log liftCurve by looping through keyframes
[Serializable]
public class AeroDefinition
{
    public AirfoilGeometry geometry;
    public AirfoilPhysics physics = new();
    public AnimationCurve liftCurve;

    public AeroDefinition(AirfoilGeometry geometry, AirfoilPhysics physics, AnimationCurve liftCurve)
    {
        this.geometry = geometry;
        this.physics = physics;
        this.liftCurve = liftCurve;
    }

    public override string ToString()
    {
        return geometry.ToString() + "\n" + physics.ToString();
    }
}
