using Assets.Scripts.Mathematics;
using Assets.Scripts.Types;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public class WingCreator : AeroObjectCreator<AirfoilBlueprints>
{
    #region Data Structures

    private struct LiftSetting
    {
        public InitializationSetting curveInitializationSetting;
        public float camberEffectivenessFactor;
    }

    #endregion

    #region Settings & State

    private int numPhysicsDivisions = 5;
    private int radialSegments = 24;
    private AeroDefinition[] currentDefinition;
    private LiftSetting[] liftSettings;
    private bool segmentsCreated;
    private Vector2 liftSettingsScrollPos;

    [MenuItem("Tools/Aircraft Creator/Wing Creator")]
    private static void ShowWindow() => GetWindow<WingCreator>("Wing Creator");

    #endregion

    #region Base Class Overrides

    protected override string GetDefaultFileName() => "NewWing";

    public override void OnActiveDataChanged()
    {
        currentDefinition = null;
        segmentsCreated = false;
    }

    public override bool ReadyToGenerate()
    {
        return segmentsCreated;
    }

    protected override AirfoilBlueprints CreateInitialData()
    {
        AirfoilBlueprints asset = CreateInstance<AirfoilBlueprints>();
        massFuelData = new MassFuelData();
        return asset;
    }

    protected override float GetCurrentVolume() => 0;

    protected override void DrawGeometrySettings()
    {
        GUILayout.Label("Subdivision Settings", EditorStyles.boldLabel);

        numPhysicsDivisions = Mathf.Max(EditorGUILayout.IntField("Physics Node Count", numPhysicsDivisions), 1);

        GUILayout.Space(5);

        if (GUILayout.Button("Create Segments"))
        {
            currentDefinition = GenerateSubdivisionData(ActiveData, numPhysicsDivisions);
            liftSettings = new LiftSetting[currentDefinition.Length];
            for (int i = 0; i < liftSettings.Length; i++) liftSettings[i] = new LiftSetting();
            segmentsCreated = true;
        }

        if (segmentsCreated && liftSettings != null && currentDefinition.Length > 0)
        {
            GUILayout.Space(5);
            GUILayout.Label("Lift Curve Settings", EditorStyles.boldLabel);

            liftSettingsScrollPos = EditorGUILayout.BeginScrollView(liftSettingsScrollPos);

            int count = Mathf.Min(liftSettings.Length, currentDefinition.Length);

            for (int i = 0; i < count; i++)
            {
                GUILayout.Label($"Segment {i + 1}", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                liftSettings[i].curveInitializationSetting = (InitializationSetting)EditorGUILayout.EnumPopup("Initialization", liftSettings[i].curveInitializationSetting);
                EditorGUILayout.EndHorizontal();
                if (liftSettings[i].curveInitializationSetting == InitializationSetting.Automatic) liftSettings[i].camberEffectivenessFactor = EditorGUILayout.Slider("Camber Effectiveness", liftSettings[i].camberEffectivenessFactor, 1f, 1.1f);
                currentDefinition[i].liftCurve = EditorGUILayout.CurveField("Lift Curve", currentDefinition[i].liftCurve);
                GUILayout.Space(5);
            }

            EditorGUILayout.EndScrollView();

            if (GUILayout.Button("Generate Lift Curves"))
            {
                for (int i = 0; i < currentDefinition.Length; i++)
                {
                    AeroDefinition node = currentDefinition[i];
                    LiftSetting settings = liftSettings[i];
                    if (settings.curveInitializationSetting == InitializationSetting.Manual) continue;
                    node.liftCurve = GenerateSegmentedAverageLiftCurve(
                        node.geometryData,
                        settings.camberEffectivenessFactor,
                        node.physicsData.oswaldEfficiency
                    );
                }
            }
        }
    }

    public override void DrawGenerationSettings()
    {
        base.DrawGenerationSettings();
        radialSegments = Mathf.Max(EditorGUILayout.IntField("Radial Segments", radialSegments), 1);
    }

    protected override GameObject GenerateAeroObject(AirfoilBlueprints data)
    {
        Mesh testSeg = AssembleWingSegment(currentDefinition[^1]);
        SaveMeshAsset(testSeg);
        return new GameObject().AddAeroMesh(testSeg);
    }

    #endregion

    #region Subdivision Generation

    private AeroDefinition[] GenerateSubdivisionData(AirfoilBlueprints blueprints, int numPhysicsNodes)
    {
        if (numPhysicsNodes <= 0 || blueprints.geometryData.Length == 0) return null;

        AeroDefinition[] results = new AeroDefinition[numPhysicsNodes];

        float totalWingSpan = 0f;
        foreach (AirfoilGeometryData geo in blueprints.geometryData) totalWingSpan += geo.span;

        float physicsStepSpan = totalWingSpan / numPhysicsNodes;
        float currentSpanProgress = 0f;

        for (int n = 0; n < numPhysicsNodes; n++)
        {
            float nodeStart = currentSpanProgress;
            float nodeEnd = currentSpanProgress + physicsStepSpan;

            List<AirfoilGeometryData> overlappingGeometry = new(); // All geometry falling in the range of this physics node
            AirfoilPhysicsData nodePhysics = null;

            float searchSpan = 0f;
            for (int i = 0; i < blueprints.geometryData.Length; i++)
            {
                var geo = blueprints.geometryData[i];
                float geoStart = searchSpan;
                float geoEnd = searchSpan + geo.span;

                if (nodeEnd > geoStart && nodeStart < geoEnd)
                {
                    nodePhysics ??= blueprints.physicsData[i];
                    overlappingGeometry.Add(ClipGeometryToNode(geo, nodeStart, nodeEnd, geoStart, geoEnd));
                }
                searchSpan += geo.span;
            }

            results[n] = new AeroDefinition(overlappingGeometry.ToArray(), nodePhysics, new AnimationCurve()); // Empty animation curve since the geometry has changed
        }

        return results;
    }

    private AirfoilGeometryData ClipGeometryToNode(AirfoilGeometryData original, float nStart, float nEnd, float gStart, float gEnd)
    {
        float clipStart = Mathf.Max(nStart, gStart);
        float clipEnd = Mathf.Min(nEnd, gEnd);
        float clippedSpan = clipEnd - clipStart;

        float tStart = (clipStart - gStart) / original.span;
        float tEnd = (clipEnd - gStart) / original.span;

        return new AirfoilGeometryData
        {
            airfoilProfile = original.airfoilProfile,
            segmentType = original.segmentType,
            interpolation = original.interpolation,
            bezierControlScale = original.bezierControlScale,
            xPosition = original.xPosition,
            verticalOffset = original.verticalOffset,
            span = clippedSpan,
            incidence = original.incidence,
            dihedral = original.dihedral,
            sweep = original.sweep,
            closeEdges = original.closeEdges,
            rootChord = Mathf.Lerp(original.rootChord, original.tipChord, tStart),
            tipChord = Mathf.Lerp(original.rootChord, original.tipChord, tEnd),
            twist = original.twist,
            resolution = original.resolution
        };
    }

    #endregion

    #region Lift Curve Generation

    /// <summary>
    /// Generates average lift curve for multiple geometry segments of a wing.
    /// </summary>
    /// <param name="geometryData">Array of geometric data making up this physics segment.</param>
    /// <param name="camberEffectivenessFactor">Camber effectiveness factor of this segment (between 1 and 1.1).</param>
    /// <param name="oswaldEfficiency">Oswald efficiency of the segment.</param>
    /// <returns>Lift curve using weighted averages for each geometry section of the wing.</returns>
    private AnimationCurve GenerateSegmentedAverageLiftCurve(AirfoilGeometryData[] geometryData, float camberEffectivenessFactor, float oswaldEfficiency)
    {
        float totalNodeSpan = 0f;
        foreach (AirfoilGeometryData geo in geometryData) totalNodeSpan += geo.span;

        float weightedCamber = 0f;
        float weightedThickness = 0f;

        foreach (AirfoilGeometryData geo in geometryData)
        {
            float weight = geo.span / totalNodeSpan; // How much impact this segment has on aerodynamics
            weightedCamber += geo.airfoilProfile.MaxCamberRatio * weight;
            weightedThickness += geo.airfoilProfile.MaxThicknessRatio * weight;
        }

        return GenerateLiftCurve(
            weightedCamber,
            camberEffectivenessFactor,
            weightedThickness,
            totalNodeSpan,
            CalculateAverageChord(geometryData),
            oswaldEfficiency
        );
    }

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

    private float CalculateAverageChord(AirfoilGeometryData[] geoData)
    {
        float totalArea = 0f;
        float totalSpan = 0f;

        foreach (AirfoilGeometryData geo in geoData)
        {
            float avgChord = (geo.rootChord + geo.tipChord) / 2f;
            totalArea += AeroMath.Area(geo.span, avgChord);
            totalSpan += geo.span;
        }

        return totalArea / totalSpan;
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

    #region Mesh Generation

    private AeroDefinition[] SortDefinitions(AeroDefinition[] unsortedDefinitions)
    {
        foreach (AeroDefinition definition in unsortedDefinitions)
            definition.geometryData?.OrderBy(g => g.xPosition).ToArray();

        return unsortedDefinitions.OrderBy(s => s.geometryData.Length > 0 ? s.geometryData[0].xPosition : 0).ToArray();
    }

    private Mesh AssembleWingSegment(AeroDefinition segmentDefinition)
    {
        Debug.Log(segmentDefinition);
        List<Vector3> allVertices = new();
        List<int> allTriangles = new();
        List<Vector3[]> allRings = new();

        foreach (var geo in segmentDefinition.geometryData)
        {
            for (int j = 0; j <= geo.resolution; j++)
            {
                float t = (float)j / geo.resolution;
                float currentChord = Mathf.Lerp(geo.rootChord, geo.tipChord, t);
                float currentZ = Mathf.Lerp(0, geo.span, t);
                float currentRotation = geo.incidence + (t * geo.twist);

                allRings.Add(GenerateRingVertices(
                    geo,
                    currentChord,
                    currentZ,
                    geo.sweep,
                    geo.dihedral,
                    currentRotation
                ));
            }
        }

        if (allRings.Count < 2) return null;
        int pointsPerRing = allRings[0].Length;

        for (int r = 0; r < allRings.Count; r++)
            allVertices.AddRange(allRings[r]);

        int currentOffset = 0;
        foreach (AirfoilGeometryData geo in segmentDefinition.geometryData)
        {
            if (!geo.closeEdges)
            {
                currentOffset += (geo.resolution + 1) * pointsPerRing;
                continue;
            }

            Vector3 rootCenter = GetCenter(allRings[currentOffset / pointsPerRing]);
            int rootIndex = allVertices.Count;
            allVertices.Add(rootCenter);

            for (int p = 0; p < pointsPerRing; p++)
            {
                allTriangles.Add(rootIndex);
                allTriangles.Add(currentOffset + (p + 1) % pointsPerRing);
                allTriangles.Add(currentOffset + p);
            }

            int tipRingIndex = currentOffset + (geo.resolution * pointsPerRing);
            Vector3 tipCenter = GetCenter(allRings[tipRingIndex / pointsPerRing]);
            int tipIndex = allVertices.Count;
            allVertices.Add(tipCenter);

            for (int p = 0; p < pointsPerRing; p++)
            {
                allTriangles.Add(tipIndex);
                allTriangles.Add(tipRingIndex + p);
                allTriangles.Add(tipRingIndex + (p + 1) % pointsPerRing);
            }

            currentOffset += (geo.resolution + 1) * pointsPerRing;
        }

        for (int r = 0; r < allRings.Count - 1; r++)
        {
            int currentRingOffset = r * pointsPerRing;
            int nextRingOffset = (r + 1) * pointsPerRing;

            for (int p = 0; p < pointsPerRing; p++)
            {
                int pNext = (p + 1) % pointsPerRing;

                int v0 = currentRingOffset + p;
                int v1 = currentRingOffset + pNext;

                int v2 = nextRingOffset + p;
                int v3 = nextRingOffset + pNext;

                allTriangles.Add(v0);
                allTriangles.Add(v1);
                allTriangles.Add(v2);
                allTriangles.Add(v2);
                allTriangles.Add(v1);
                allTriangles.Add(v3);
            }
        }

        Mesh mesh = new()
        {
            name = "A350_Wing_Segment",
            vertices = allVertices.ToArray(),
            triangles = allTriangles.ToArray()
        };

        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private Vector3[] GenerateRingVertices(AirfoilGeometryData geoData, float chord, float zOffset, float sweep, float dihedral, float totalRotation)
    {
        int points = geoData.airfoilProfile.AirfoilCoords.Length;
        Vector3[] ring = new Vector3[points];
        Quaternion rotation = Quaternion.Euler(-dihedral, sweep, -totalRotation); // Dihedral is x-axis, sweep is y-axis, incidence/twist is z-axis

        float sweepRad = sweep * Mathf.Deg2Rad;
        float dihedralRad = dihedral * Mathf.Deg2Rad;

        float correctedHorizontalShift = Mathf.Sin(sweepRad) * zOffset;
        float correctedVerticalShift = Mathf.Sin(dihedralRad) * zOffset;

        float finalSpanZ = zOffset * Mathf.Cos(sweepRad) * Mathf.Cos(dihedralRad);

        for (int i = 0; i < points; i++)
        {
            Vector2 coord = geoData.airfoilProfile.AirfoilCoords[i];
            Vector3 localPt = rotation * new Vector3(coord.x * chord, coord.y * chord, 0f);

            ring[i] = new Vector3(
                localPt.x + geoData.xPosition + correctedHorizontalShift,
                localPt.y + geoData.verticalOffset + correctedVerticalShift,
                finalSpanZ
            );
        }

        return ring;
    }

    private Vector3 GetCenter(Vector3[] ring)
    {
        Vector3 sum = Vector3.zero;
        foreach (Vector3 point in ring) sum += point;
        return sum / ring.Length;
    }

    #endregion
}
