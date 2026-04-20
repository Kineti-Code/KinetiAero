using Assets.Scripts.Mathematics;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Combines physics and geometry data into wing segments
/// </summary>
public class WingDataSegmenter : EditorWindow
{
    private AirfoilDefinition activeDefinition = null;
    private int[] sectionSubdivisions;

    [MenuItem("Tools/Aircraft Creator/Wing Segmenter")]
    private static void ShowWindow() => GetWindow<WingDataSegmenter>("Wing Segmenter");

    private void OnGUI()
    {
        GUILayout.Label("Wing Segmenter Tool", EditorStyles.boldLabel);

        activeDefinition = (AirfoilDefinition)EditorGUILayout.ObjectField("Wing Definition", activeDefinition, typeof(AirfoilDefinition), false);

        if (activeDefinition == null)
        {
            EditorGUILayout.HelpBox("Please select a wing definition to continue", MessageType.Info);
            return;
        }

        // GUI Drawing logic

        if (sectionSubdivisions == null || sectionSubdivisions.Length != activeDefinition.aeroBlueprints.Length)
        {
            sectionSubdivisions = new int[activeDefinition.aeroBlueprints.Length];
            for (int i = 0; i < sectionSubdivisions.Length; i++) sectionSubdivisions[i] = 1;
        }

        for (int i = 0; i < activeDefinition.aeroBlueprints.Length; i++)
        {
            EditorGUILayout.BeginHorizontal();
            sectionSubdivisions[i] = Mathf.Clamp(EditorGUILayout.IntField($"Segment {i}", sectionSubdivisions[i]), 1, 100);
            EditorGUILayout.LabelField($"{activeDefinition.aeroBlueprints[i].geometryData.span / sectionSubdivisions[i]:F2}m/subdivision");
            EditorGUILayout.EndHorizontal();
        }

        GUILayout.Space(5);

        if (GUILayout.Button("Generate Lift Curves"))
            

        if (GUILayout.Button("Generate Subdivision Data"))
            activeDefinition.aeroDefinition = GenerateSubdivisionData(activeDefinition, sectionSubdivisions);
    }

    #region Subdivision Generation

    private AeroDefinition[] GenerateSubdivisionData(AirfoilDefinition definition, int[] subdivisionCounts)
    {
        List<AeroDefinition> subdivisionData = new();

        // Tracking current offsets for position and twist

        float accumulatedX = 0f;
        float accumulatedY = 0f;
        float currentTwistOffset = 0f;

        float totalSpan = 0f;
        foreach (var g in definition.aeroBlueprints) totalSpan += g.geometryData.span;
        if (totalSpan <= 0) return null;

        for (int i = 0; i < definition.aeroBlueprints.Length; i++)
        {
            var station = definition.aeroBlueprints[i];
            int subs = subdivisionCounts[i];
            float subSpanWorld = station.geometryData.span / subs;

            for (int s = 0; s < subs; s++)
            {
                if (station.geometryData.airfoilProfile == null)
                {
                    Debug.LogError($"Station {i} is missing an Airfoil Profile! plez assign in inspector.");
                    continue;
                }

                float localTStart = (float)s / subs;
                float localTEnd = (float)(s + 1) / subs;

                bool isFirstSub = (i == 0 && s == 0);
                bool isLastSub = (i == definition.aeroBlueprints.Length - 1 && s == subs - 1);

                SegmentType segmentType = station.geometryData.segmentType switch
                {
                    SegmentType.Root => isFirstSub ? SegmentType.Root : SegmentType.Body,
                    SegmentType.Tip => isLastSub ? SegmentType.Tip : SegmentType.Body,
                    SegmentType.Body => SegmentType.Body,
                    _ => SegmentType.Simple
                };

                float subRootChord = Mathf.Lerp(station.geometryData.rootChord, station.geometryData.tipChord, localTStart);
                float subTipChord = Mathf.Lerp(station.geometryData.rootChord, station.geometryData.tipChord, localTEnd);
                float avgChord = (subRootChord + subTipChord) / 2f;

                float subRootTwist = Mathf.Lerp(0, station.geometryData.twist, localTStart);
                float subTipTwist = Mathf.Lerp(0, station.geometryData.twist, localTEnd);
                float avgLocalTwist = (subRootTwist + subTipTwist) / 2f;

                float totalIncidence = station.geometryData.incidence + currentTwistOffset + avgLocalTwist;
                AnimationCurve liftCurve = station.liftCurveGenerationSetting == InitializationSetting.Automatic ?
                    GenerateLiftCurve(
                        station.geometryData.airfoilProfile.MaxCamberRatio,
                        station.camberEffectivenessFactor,
                        station.geometryData.airfoilProfile.MaxThicknessRatio,
                        subSpanWorld,
                        avgChord,
                        station.physicsData.oswaldEfficiency
                    ) : station.liftCurve ?? new AnimationCurve();

                AeroDefinition segment = new(
                    station.geometryData.airfoilProfile,
                    segmentType,
                    station.geometryData.interpolation,
                    station.geometryData.bezierControlScale,
                    accumulatedX,
                    accumulatedY,
                    subSpanWorld,
                    totalIncidence,
                    station.geometryData.dihedral,
                    station.geometryData.sweep,
                    station.geometryData.closeEdges,
                    station.geometryData.steps,
                    subRootChord,
                    subTipChord,
                    avgLocalTwist,
                    station.physicsData.parasiticDragCoefficient,
                    station.physicsData.oswaldEfficiency,
                    liftCurve
                );

                subdivisionData.Add(segment);

                accumulatedX += Mathf.Tan(station.geometryData.sweep * Mathf.Deg2Rad) * subSpanWorld;
                accumulatedY += Mathf.Tan(station.geometryData.dihedral * Mathf.Deg2Rad) * subSpanWorld;
            }

            currentTwistOffset += station.geometryData.twist;
        }

        return subdivisionData.ToArray();
    }

    #endregion

    #region Lift Curve Generation

    /// <summary>
    /// Generates approximated lift curve for a 3D wing segment.
    /// </summary>
    /// <param name="maxCamberRatio">Maximum camber to chord ratio.</param>
    /// <param name="camberEffectivenessFactor">Camber effectiveness factor (1-1.1).</param>
    /// <param name="maxThicknessRatio">Maximum thickness to chord ratio.</param>
    /// <param name="segmentSpan">Wing segment span (meters).</param>
    /// <param name="MAC">Mean aerodynamic chord (meters).</param>
    /// <param name="oswaldEfficiency">Oswald efficiency factor.</param>
    /// <returns>Lift curve for 3D wing segment.</returns>
    private AnimationCurve GenerateLiftCurve(float maxCamberRatio, float camberEffectivenessFactor, float maxThicknessRatio, float segmentSpan, float MAC, float oswaldEfficiency)
    {
        AnimationCurve curve = new();

        float aspectRatio = AeroMath.AspectRatio(segmentSpan, AeroMath.Area(segmentSpan, MAC));
        float curveSlope = LiftSlope(aspectRatio, oswaldEfficiency);
        float maxLiftCoefficient = MaxLiftCoefficient(maxCamberRatio, maxThicknessRatio);
        float zeroLiftAngle = ZeroLiftAngle(maxCamberRatio, camberEffectivenessFactor);
        float stallAngle = StallAngle(maxThicknessRatio, maxCamberRatio, maxLiftCoefficient, aspectRatio, oswaldEfficiency);

        // Safety check: Ensure stall is actually ahead of zero lift
        if (stallAngle <= zeroLiftAngle) stallAngle = zeroLiftAngle + 15f;

        float linearLimitAngle = stallAngle - 5f;
        float postStallAngle = stallAngle + 8f;
        float postStallLiftCoefficient = PostStallLiftCoefficient(maxLiftCoefficient, maxThicknessRatio);

        curve.AddKey(new Keyframe(zeroLiftAngle, 0));
        curve.AddKey(new Keyframe(linearLimitAngle, curveSlope * (linearLimitAngle - zeroLiftAngle)));

        Keyframe stallKey = new(stallAngle, maxLiftCoefficient, 0f, 0f)
        {
            weightedMode = WeightedMode.None
        };
        curve.AddKey(stallKey);

        curve.AddKey(new Keyframe(postStallAngle, postStallLiftCoefficient));

        if (curve.length >= 4)
        {
            Keyframe k1 = curve[1];
            Keyframe k2 = curve[2];

            k1.outTangent = curveSlope;
            k2.inTangent = 0f;
            k2.outTangent = 0f;

            curve.MoveKey(1, k1);
            curve.MoveKey(2, k2);

            AnimationUtility.SetKeyRightTangentMode(curve, 0, AnimationUtility.TangentMode.Linear);
            AnimationUtility.SetKeyLeftTangentMode(curve, 1, AnimationUtility.TangentMode.Linear);
            AnimationUtility.SetKeyRightTangentMode(curve, 1, AnimationUtility.TangentMode.Free);
            AnimationUtility.SetKeyLeftTangentMode(curve, 2, AnimationUtility.TangentMode.Free);
            AnimationUtility.SetKeyRightTangentMode(curve, 2, AnimationUtility.TangentMode.Free);
            AnimationUtility.SetKeyLeftTangentMode(curve, 3, AnimationUtility.TangentMode.Free);

            for (int k = 0; k < curve.length; k++)
                AnimationUtility.SetKeyBroken(curve, k, true);
        }

        return curve;
    }

    /// <summary>
    /// Calculates slope of lift curve in linear region.
    /// </summary>
    /// <param name="aspectRatio">Aspect ratio of the surface.</param>
    /// <param name="oswaldEfficiency">Oswald efficiency factor.</param>
    /// <returns>Slope of lift curve in linear region.</returns>
    private float LiftSlope(float aspectRatio, float oswaldEfficiency)
    {
        float twoPiPerRad = 2 * Mathf.PI / 57.3f;
        float denominator = 1 + twoPiPerRad / (aspectRatio * oswaldEfficiency * Mathf.PI);
        return twoPiPerRad / denominator;
    }

    /// <summary>
    /// Calculates maximum lift coefficient.
    /// </summary>
    /// <remarks>
    /// Uses a semi-empirical formula based on a value of 1.6 for NACA 2412.
    /// </remarks>
    /// <param name="maxCamberRatio">Maximum camber to chord ratio.</param>
    /// <param name="maxThicknessRatio">Maximum thickness to chord ratio.</param>
    /// <returns>Maximum lift coefficient.</returns>
    private float MaxLiftCoefficient(float maxCamberRatio, float maxThicknessRatio)
    {
        return 1.6f + ((maxCamberRatio - 2) / 10) + ((maxThicknessRatio - 12) / 50);
    }

    /// <summary>
    /// Calculates zero lift angle (lift coefficient of zero).
    /// </summary>
    /// <param name="maxCamberRatio">Maximum camber to chord ratio.</param>
    /// <param name="camberEffectivenessFactor">Camber effectiveness factor. Often notated as k_1.</param>
    /// <returns>Zero lift angle in degrees.</returns>
    private float ZeroLiftAngle(float maxCamberRatio, float camberEffectivenessFactor)
    {
        return -Mathf.Clamp(camberEffectivenessFactor, 1f, 1.1f) * maxCamberRatio * 100f;
    }

    /// <summary>
    /// Calculates 3D stall angle of a wing/wing-segment.
    /// </summary>
    /// <param name="maxThicknessRatio">Maximum thickness to chord ratio.</param>
    /// <param name="maxCamberRatio">Maximum camber to chord ratio.</param>
    /// <param name="maxLiftCoefficient">Maximum lift coefficient.</param>
    /// <param name="segmentAspectRatio">Segment aspect ratio.</param>
    /// <param name="oswaldEfficiency">Oswald efficiency factor.</param>
    /// <returns>Stall angle in degrees.</returns>
    private float StallAngle(float maxThicknessRatio, float maxCamberRatio, float maxLiftCoefficient, float segmentAspectRatio, float oswaldEfficiency)
    {
        float t = maxThicknessRatio > 1.0f ? maxThicknessRatio : maxThicknessRatio * 100f;
        float c = maxCamberRatio > 1.0f ? maxCamberRatio : maxCamberRatio * 100f;

        float stallAngle2D = 15f + ((t - 12f) / 2f) - ((c - 2f) / 4f);

        // Clamp the AR so it isn't too large for small subdivisions
        float effectiveAR = Mathf.Max(segmentAspectRatio, 5.0f);
        float inducedAoA = maxLiftCoefficient / (effectiveAR * oswaldEfficiency * Mathf.PI) * Mathf.Rad2Deg;

        return stallAngle2D + inducedAoA;
    }

    /// <summary>
    /// Calculates lift coefficient ~8 degrees after stall angle.
    /// </summary>
    /// <param name="maxLiftCoeffient">Maximum lift coefficient.</param>
    /// <param name="maxThicknessRatio">Maximum thickness to chord ratio.</param>
    /// <returns>Lift coefficient after initial stall.</returns>
    private float PostStallLiftCoefficient(float maxLiftCoeffient, float maxThicknessRatio)
    {
        return maxLiftCoeffient * (0.5f + maxThicknessRatio);
    }

    #endregion
}
