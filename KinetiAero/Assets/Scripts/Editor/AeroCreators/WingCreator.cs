using Assets.Scripts.Mathematics;
using Assets.Scripts.Types;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class WingCreator : AeroObjectCreator<AirfoilGeometricData>
{
    #region Settings & State

    [Header("Lift Curve")]
    private InitializationSetting liftCurveInitializationType;
    private AnimationCurve liftCurve;
    private float camberEffectivenessFactor = 1.05f;

    private float oswaldEfficiency;
    private float parasiticDragCoefficient;

    [MenuItem("Tools/Aircraft Creator/Wing Creator")]
    private static void ShowWindow() => GetWindow<WingCreator>("Wing Creator");

    #endregion

    #region Base Class Overrides

    protected override string GetDefaultFileName() => "NewWing";

    protected override AirfoilGeometricData CreateInitialData()
    {
        AirfoilGeometricData asset = CreateInstance<AirfoilGeometricData>();
        massFuelData = new MassFuelData();
        return asset;
    }

    protected override float GetCurrentVolume() => 0;

    protected override void DrawGeometrySettings()
    {
        GUILayout.Label("Lift Curve", EditorStyles.boldLabel);
        liftCurveInitializationType = (InitializationSetting)EditorGUILayout.EnumPopup("Initialization Setting", liftCurveInitializationType);
        if (liftCurveInitializationType == InitializationSetting.Automatic)
        {
            camberEffectivenessFactor = Mathf.Clamp(EditorGUILayout.FloatField("K1", camberEffectivenessFactor), 1f, 1.1f);
            if (GUILayout.Button("Generate Lift Curve"))
                Debug.Log("mm mmmmmm? Ummmmmmmmmm - Sreeja Ainapurapura. *spoon moving noises*. Uhhh? want it, need it, CHEESE IT."); // TODO: i wonder whats wrong here :|
        }

        liftCurve = EditorGUILayout.CurveField("Lift Curve", liftCurve);

        GUILayout.Label("Efficiency", EditorStyles.boldLabel);
        oswaldEfficiency = Mathf.Clamp(EditorGUILayout.FloatField("Oswald Efficiency", oswaldEfficiency), 0, 1);
        parasiticDragCoefficient = Mathf.Clamp(EditorGUILayout.FloatField("Parasitic Drag Coefficient", parasiticDragCoefficient), 0, 1);
    }

    protected override Mesh GenerateMesh(AirfoilGeometricData data)
    {
        return new Mesh();
    }

    protected override void AddSpecificComponents(GameObject go, Mesh generatedMesh, AirfoilGeometricData data)
    {
        
    }

    #endregion

    #region Mathematics

    /// <summary>
    /// Generates approximated lift curve for a 3D wing.
    /// </summary>
    /// <param name="maxCamberRatio">Maximum camber to chord ratio.</param>
    /// <param name="camberEffectivenessFactor">Camber effectiveness factor (1-1.1).</param>
    /// <param name="maxThicknessRatio">Maximum thickness to chord ratio.</param>
    /// <param name="segmentSpan">Wing segment span (meters).</param>
    /// <param name="MAC">Mean aerodynamic chord (meters).</param>
    /// <param name="oswaldEfficiency">Oswald efficiency factor.</param>
    /// <returns></returns>
    private AnimationCurve GenerateLiftCurve(float maxCamberRatio, float camberEffectivenessFactor, float maxThicknessRatio, float segmentSpan, float MAC, float oswaldEfficiency)
    {
        AnimationCurve curve = new();

        float aspectRatio = AeroMath.AspectRatio(segmentSpan, AeroMath.Area(segmentSpan, MAC));
        float curveSlope = LiftSlope(aspectRatio, oswaldEfficiency);
        
        float maxLiftCoefficient = MaxLiftCoefficient(maxCamberRatio, maxThicknessRatio);
        float zeroLiftAngle = ZeroLiftAngle(maxCamberRatio, camberEffectivenessFactor);
        float stallAngle = StallAngle(maxThicknessRatio, maxCamberRatio, maxLiftCoefficient, aspectRatio, oswaldEfficiency);
        float linearLimitAngle = stallAngle - 5f;
        float postStallAngle = stallAngle + 8f;
        float postStallLiftCoefficient = PostStallLiftCoefficient(maxLiftCoefficient, maxThicknessRatio);

        Keyframe zeroLiftKey = new(zeroLiftAngle, 0);
        Keyframe linearLimitAngleKey = new(linearLimitAngle, curveSlope * (linearLimitAngle - zeroLiftAngle));
        Keyframe stallAngleKey = new(stallAngle, maxLiftCoefficient, 0f, 0f);
        Keyframe postStallAngleKey = new(postStallAngle, postStallLiftCoefficient);

        linearLimitAngleKey.outTangent = curveSlope * 0.8f;
        stallAngleKey.weightedMode = WeightedMode.None;
        stallAngleKey.inTangent = 0f;
        stallAngleKey.outTangent = -0.05f;

        curve.AddKey(zeroLiftKey);
        curve.AddKey(linearLimitAngleKey);
        curve.AddKey(stallAngleKey);
        curve.AddKey(postStallAngleKey);

        AnimationUtility.SetKeyRightTangentMode(curve, 0, AnimationUtility.TangentMode.Linear);
        AnimationUtility.SetKeyLeftTangentMode(curve, 1, AnimationUtility.TangentMode.Linear);
        AnimationUtility.SetKeyRightTangentMode(curve, 1, AnimationUtility.TangentMode.Free);
        AnimationUtility.SetKeyLeftTangentMode(curve, 2, AnimationUtility.TangentMode.Free);
        AnimationUtility.SetKeyRightTangentMode(curve, 2, AnimationUtility.TangentMode.Free);
        AnimationUtility.SetKeyLeftTangentMode(curve, 3, AnimationUtility.TangentMode.Free);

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
        return 1.6f + (((maxCamberRatio * 100) - 2) / 10) + (((maxThicknessRatio * 100) - 12) / 50);
    }

    /// <summary>
    /// Calculates zero lift angle (lift coefficient of zero).
    /// </summary>
    /// <param name="maxCamberRatio">Maximum camber to chord ratio.</param>
    /// <param name="camberEffectivenessFactor">Camber effectiveness factor. Often notated as k_1.</param>
    /// <returns>Zero lift angle in degrees.</returns>
    private float ZeroLiftAngle(float maxCamberRatio, float camberEffectivenessFactor)
    {
        return -camberEffectivenessFactor * maxCamberRatio;
    }

    /// <summary>
    /// Calculates 3D stall angle of a wing/wing-segment.
    /// </summary>
    /// <param name="maxThicknessRatio">Maximum thickness to chord ratio.</param>
    /// <param name="maxCamberRatio">Maximum camber to chord ratio.</param>
    /// <param name="maxLiftCoefficient">Maximum lift coefficient.</param>
    /// <param name="aspectRatio">Segment aspect ratio.</param>
    /// <param name="oswaldEfficiency">Oswald efficiency factor.</param>
    /// <returns>Stall angle in degrees.</returns>
    private float StallAngle(float maxThicknessRatio, float maxCamberRatio, float maxLiftCoefficient, float aspectRatio, float oswaldEfficiency)
    {
        float stallAngle2D = 15 + (((maxThicknessRatio * 100) - 12) / 2) - (((maxCamberRatio * 100) - 2) / 4);
        float inducedAoA = maxLiftCoefficient / (aspectRatio * oswaldEfficiency * Mathf.PI) * Mathf.Rad2Deg;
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
