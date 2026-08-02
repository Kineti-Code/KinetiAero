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
    public AirfoilProfile airfoilProfile;
    public WingInterpolationType interpolation = WingInterpolationType.Linear;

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
            $"TipChord: {tipChord:F2}\n" +
            $"Twist: {twist:F2}";
    }
}

[Serializable]
public class WingControlGeometryData
{
    public AileronGeometryData[] aileronData;

    public float GetRollMomentArm(float fuselageRadius)
    {
        float sum = 0;

        foreach (AileronGeometryData aileron in aileronData)
            sum += (aileron.Centroid + fuselageRadius) * aileron.PlanformArea;

        return sum / AileronPlanformArea;
    }

    public float AileronSpan
    {
        get
        {
            float totalSpan = 0f;

            foreach (AileronGeometryData aileron in aileronData)
                totalSpan += aileron.span;

            return 2f * totalSpan;
        }
    }

    public float AileronPlanformArea
    {
        get
        {
            float totalArea = 0f;

            foreach (AileronGeometryData aileron in aileronData)
                totalArea += aileron.PlanformArea;

            return 2f * totalArea;
        }
    }
}

[Serializable]
public class AileronGeometryData
{
    public float startPos;
    public float span;
    public float chord;

    public float PlanformArea
    {
        get { return AeroMath.PlanformArea(span, chord); }
    }

    public float Centroid
    {
        get
        {
            return startPos + (span * 0.5f);
        }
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
