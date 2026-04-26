using Assets.Scripts.Mathematics;
using Assets.Scripts.Types;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEditor.FilePathAttribute;

public class WingCreator : AeroObjectCreator<AirfoilBlueprints>
{
    #region Data Structures

    private struct LiftSetting
    {
        public InitializationSetting curveInitializationSetting;
        public float camberEffectivenessFactor;
    }

    private class WingSegmentDraft
    {
        public AirfoilGeometryData sourceData;

        public List<Vector3[]> rings = new();
        public List<Vector3[]> normals = new();

        public float startZ;
        public float endZ;

        public Vector3[] RootRing => rings[0];
        public Vector3[] TipRing => rings[^1];
    }

    #endregion

    #region Settings & State

    private int numPhysicsDivisions = 5;
    private int radialSegments = 24;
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

        numPhysicsDivisions = Mathf.Max(EditorGUILayout.IntField("Physics Node Count", numPhysicsDivisions), ActiveData.physicsData.Length);

        GUILayout.Space(5);

        if (GUILayout.Button("Create Segments"))
        {
            ActiveData.aeroDefinition = GenerateSubdivisionData(ActiveData, numPhysicsDivisions);
            liftSettings = new LiftSetting[ActiveData.aeroDefinition.Length];
            for (int i = 0; i < liftSettings.Length; i++) liftSettings[i] = new LiftSetting();
            segmentsCreated = true;
        }

        if (segmentsCreated && liftSettings != null && ActiveData.aeroDefinition.Length > 0)
        {
            GUILayout.Space(5);
            GUILayout.Label("Lift Curve Settings", EditorStyles.boldLabel);

            liftSettingsScrollPos = EditorGUILayout.BeginScrollView(liftSettingsScrollPos);

            int count = Mathf.Min(liftSettings.Length, ActiveData.aeroDefinition.Length);

            for (int i = 0; i < count; i++)
            {
                GUILayout.Label($"Segment {i + 1}", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                liftSettings[i].curveInitializationSetting = (InitializationSetting)EditorGUILayout.EnumPopup("Initialization", liftSettings[i].curveInitializationSetting);
                EditorGUILayout.EndHorizontal();
                if (liftSettings[i].curveInitializationSetting == InitializationSetting.Automatic) liftSettings[i].camberEffectivenessFactor = EditorGUILayout.Slider("Camber Effectiveness", liftSettings[i].camberEffectivenessFactor, 1f, 1.1f);
                ActiveData.aeroDefinition[i].liftCurve = EditorGUILayout.CurveField("Lift Curve", ActiveData.aeroDefinition[i].liftCurve);
                GUILayout.Space(5);
            }

            EditorGUILayout.EndScrollView();

            if (GUILayout.Button("Generate Lift Curves"))
            {
                for (int i = 0; i < ActiveData.aeroDefinition.Length; i++)
                {
                    AeroDefinition node = ActiveData.aeroDefinition[i];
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
        GameObject wingRoot = new(meshName);

        foreach (AeroDefinition def in data.aeroDefinition)
            Debug.Log(def);

        // 1. Initialize the procedural 'cursor'
        float currentGlobalZ = 0f;
        Vector3 currentPivot = Vector3.zero; // The trailing edge starting point

        float lastSweep = 0f;
        float lastDihedral = 0f;
        bool isFirstPiece = true;

        List<WingSegmentDraft> segmentDrafts = new();

        foreach (AeroDefinition definition in data.aeroDefinition)
        {
            WingSegmentDraft combinedDraft = new() { startZ = currentGlobalZ };

            foreach (AirfoilGeometryData geo in definition.geometryData)
            {
                // Initialize smoothing values on the very first piece of the wing
                if (isFirstPiece)
                {
                    lastSweep = geo.sweep;
                    lastDihedral = geo.dihedral;
                    isFirstPiece = false;
                }

                // Pass the 'last' values into the generator
                WingSegmentDraft piece = CreateSegmentDraft(geo, currentGlobalZ, currentPivot, lastSweep, lastDihedral);

                combinedDraft.sourceData ??= piece.sourceData;

                if (combinedDraft.rings.Count > 0)
                {
                    // 1. Sync the Start Ring Position
                    Vector3[] prevEndRing = combinedDraft.rings[^1];
                    Vector3[] newStartRing = new Vector3[prevEndRing.Length];
                    for (int p = 0; p < prevEndRing.Length; p++)
                        newStartRing[p] = prevEndRing[p];
                    piece.rings[0] = newStartRing;

                    // 2. Sync the Start Ring Normals (Crucial for Shading)
                    Vector3[] prevEndNormal = combinedDraft.normals[^1];
                    Vector3[] newStartNormal = new Vector3[prevEndNormal.Length];
                    for (int p = 0; p < prevEndNormal.Length; p++)
                        newStartNormal[p] = prevEndNormal[p];
                    piece.normals[0] = newStartNormal;

                    // 3. Remove from BOTH lists to keep them in sync
                    piece.rings.RemoveAt(0);
                    piece.normals.RemoveAt(0);
                }

                combinedDraft.rings.AddRange(piece.rings);
                combinedDraft.normals.AddRange(piece.normals);

                // Update state for the NEXT piece
                currentPivot = piece.rings[^1][0];
                currentGlobalZ += geo.span;
                lastSweep = geo.sweep;
                lastDihedral = geo.dihedral;
            }

            combinedDraft.endZ = currentGlobalZ;
            segmentDrafts.Add(combinedDraft);
        }

        // 4. Smoothing
        for (int i = 0; i < segmentDrafts.Count - 1; i++)
        {
            var current = segmentDrafts[i];
            var next = segmentDrafts[i + 1];

            int pointsPerRing = current.rings[^1].Length;

            for (int p = 0; p < pointsPerRing; p++)
            {
                next.rings[0][p] = current.rings[^1][p];
                next.normals[0][p] = current.normals[^1][p];
            }

            SmoothJoint(current, next, 3);
        }

        for (int i = 0; i < segmentDrafts.Count; i++)
        {
            GameObject segmentObject = new($"Segment_{i + 1}");
            segmentObject.transform.SetParent(wingRoot.transform);

            Mesh segmentMesh = BuildMeshFromRings(segmentDrafts[i].rings, segmentDrafts[i].normals);
            segmentMesh.name = $"Mesh_Segment_{i + 1}";
            SaveMeshAsset(segmentMesh);
            segmentObject.AddAeroMesh(segmentMesh);
        }

        return wingRoot;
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
            float nodeMid = (nodeStart + nodeEnd) / 2f;

            float physicsT = (blueprints.physicsData.Length > 1)
                ? nodeMid / totalWingSpan * (blueprints.physicsData.Length - 1)
                : 0f;

            int indexA = Mathf.FloorToInt(physicsT);
            int indexB = Mathf.Min(indexA + 1, blueprints.physicsData.Length - 1);
            float lerpFactor = physicsT - indexA;

            AirfoilPhysicsData nodePhysics = AirfoilPhysicsData.Interpolate(
                blueprints.physicsData[indexA],
                blueprints.physicsData[indexB],
                lerpFactor
            );

            List<AirfoilGeometryData> overlappingGeometry = new(); // All geometry falling in the range of this physics node
            float searchSpan = 0f;

            for (int i = 0; i < blueprints.geometryData.Length; i++)
            {
                var geo = blueprints.geometryData[i];
                float geoStart = searchSpan;
                float geoEnd = searchSpan + geo.span;

                if (nodeEnd > geoStart && nodeStart < geoEnd)
                    overlappingGeometry.Add(ClipGeometryToNode(geo, nodeStart, nodeEnd, geoStart, geoEnd));

                searchSpan += geo.span;
            }

            results[n] = new AeroDefinition(overlappingGeometry.ToArray(), nodePhysics, new AnimationCurve()); // Empty animation curve since the geometry has changed
            currentSpanProgress = nodeEnd;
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
            span = clippedSpan,
            incidence = original.incidence,
            dihedral = original.dihedral,
            sweep = original.sweep,
            closeEdges = original.closeEdges,
            rootChord = Mathf.Lerp(original.rootChord, original.tipChord, tStart),
            tipChord = Mathf.Lerp(original.rootChord, original.tipChord, tEnd),
            twist = original.twist,
            vertsPerMeter = original.vertsPerMeter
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

    private WingSegmentDraft CreateSegmentDraft(AirfoilGeometryData geo, float globalStartZ, Vector3 pivot, float prevSweep, float prevDihedral)
    {
        List<Vector3[]> rings = new();
        List<Vector3[]> normals = new();

        int dynamicResolution = Mathf.Max(2, Mathf.CeilToInt(geo.span * geo.vertsPerMeter));
        float smoothingDistance = 0.2f * geo.span;

        for (int j = 0; j <= dynamicResolution; j++)
        {
            float t = (float)j / dynamicResolution;
            float currentZDist = t * geo.span;

            float smoothT = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / smoothingDistance));
            float currentSweep = Mathf.Lerp(prevSweep, geo.sweep, smoothT);
            float currentDihedral = Mathf.Lerp(prevDihedral, geo.dihedral, smoothT);

            float currentChord = Mathf.Lerp(geo.rootChord, geo.tipChord, t); // Added this
            float currentRotation = geo.incidence + (t * geo.twist);

            // Trig for the spine
            float xShift = Mathf.Tan(currentSweep * Mathf.Deg2Rad) * currentZDist;
            float yShift = Mathf.Tan(currentDihedral * Mathf.Deg2Rad) * currentZDist;

            var (ring, ringNormals) = GenerateRingData(
                geo, currentChord, currentZDist, pivot,
                currentRotation, xShift, yShift, currentDihedral
            );

            rings.Add(ring);
            normals.Add(ringNormals);
        }

        return new WingSegmentDraft()
        {
            sourceData = geo,
            rings = rings,
            normals = normals,
            startZ = globalStartZ,
            endZ = globalStartZ + geo.span,
        };
    }

    private (Vector3[] ring, Vector3[] normals) GenerateRingData(AirfoilGeometryData geo, float chord, float zInSegment, Vector3 pivot, float totalRotation, float xShift, float yShift, float currentDihedral)
    {
        int upperCount = geo.airfoilProfile.upperSurface.Length;
        int lowerCount = geo.airfoilProfile.lowerSurface.Length;
        int totalPoints = upperCount + lowerCount;

        Vector3[] ring = new Vector3[totalPoints];
        Vector3[] ringNormals = new Vector3[totalPoints];

        Quaternion ribRotation = Quaternion.Euler(-currentDihedral, 0, -totalRotation);
        Vector3 ribUp = ribRotation * Vector3.up;

        void ProcessSurface(Vector2[] surface, int offset, bool isUpper)
        {
            for (int i = 0; i < surface.Length; i++)
            {
                Vector2 coord = surface[i];
                float localX = (coord.x - 1f) * chord;
                float localY = coord.y * chord;

                Vector3 rotatedPt = ribRotation * new Vector3(localX, localY, 0f);
                ring[offset + i] = new Vector3(
                    pivot.x + xShift + rotatedPt.x,
                    pivot.y + yShift + rotatedPt.y,
                    pivot.z + zInSegment
                );

                Vector3 rawNormal = GetNormalFromSurface(i, surface, ribRotation);

                float dot = Vector3.Dot(rawNormal, ribUp);
                if ((isUpper && dot < 0) || (!isUpper && dot > 0)) rawNormal *= -1;

                ringNormals[offset + i] = rawNormal;
            }
        }

        ProcessSurface(geo.airfoilProfile.upperSurface, 0, true);
        ProcessSurface(geo.airfoilProfile.lowerSurface, upperCount, false);

        return (ring, ringNormals);
    }

    private Vector3 GetNormalFromSurface(int index, Vector2[] surface, Quaternion ribRotation)
    {
        int next = Mathf.Min(index + 1, surface.Length - 1);
        int prev = Mathf.Max(index - 1, 0);

        if (next == prev) return ribRotation * Vector3.back;

        Vector2 tangent2D = (surface[next] - surface[prev]).normalized;
        Vector2 tangent = ribRotation * new Vector2(tangent2D.x, tangent2D.y);
        Vector3 wingForward = ribRotation * Vector3.forward;

        return Vector3.Cross(wingForward, tangent).normalized;
    }

    private void SmoothJoint(WingSegmentDraft segmentA, WingSegmentDraft segmentB, int smoothRange)
    {
        int range = Mathf.Min(smoothRange, segmentA.rings.Count - 2, segmentB.rings.Count - 2);

        for (int i = 1; i <= range; i++)
        {
            float t = (float)i / (range + 1);

            for (int p = 0; p < segmentA.rings[0].Length; p++)
            {
                Vector3 pA2 = segmentA.rings[^3][p];
                Vector3 pA1 = segmentA.rings[^2][p];
                Vector3 pJoint = segmentA.rings[^1][p];
                Vector3 pB1 = segmentB.rings[1][p];
                Vector3 pB2 = segmentB.rings[2][p];

                switch (segmentA.sourceData.interpolation)
                {
                    case InterpolationType.CatmullRom:
                        segmentA.rings[segmentA.rings.Count - 1 - i][p] = Curves.CatmullRom(pA2, pA1, pJoint, pB1, 1f - t);
                        segmentB.rings[i][p] = Curves.CatmullRom(pA1, pJoint, pB1, pB2, t);
                        break;

                    case InterpolationType.Bezier:
                        segmentA.rings[segmentA.rings.Count - 1 - i][p] = Curves.CalculateBezier(pA1, pJoint, pB1, 1f - t);
                        segmentB.rings[i][p] = Curves.CalculateBezier(pA1, pJoint, pB1, t);
                        break;

                    case InterpolationType.Linear:
                        float weight = Mathf.Lerp(0.5f, 0f, (float)i / range);
                        segmentA.rings[segmentA.rings.Count - 1 - i][p] = Vector3.Lerp(segmentA.rings[segmentA.rings.Count - 1 - i][p], pJoint, weight);
                        segmentB.rings[i][p] = Vector3.Lerp(segmentB.rings[i][p], pJoint, weight);
                        break;
                }
            }
        }
    }

    private Mesh BuildMeshFromRings(List<Vector3[]> rings, List<Vector3[]> normals)
    {
        if (rings == null || normals == null || rings.Count < 2 || normals.Count < 2) return null;

        Mesh mesh = new();
        List<Vector3> verts = new();
        List<Vector3> norms = new();
        List<int> triangles = new();

        int pointsPerRing = rings[0].Length;

        for (int r = 0; r < rings.Count; r++)
        {
            verts.AddRange(rings[r]);
            norms.AddRange(normals[r]);
        }

        for (int r = 0; r < rings.Count - 1; r++)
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

                triangles.Add(v0);
                triangles.Add(v1);
                triangles.Add(v2);

                triangles.Add(v1);
                triangles.Add(v3);
                triangles.Add(v2);
            }
        }

        mesh.vertices = verts.ToArray();
        mesh.normals = norms.ToArray();
        mesh.triangles = triangles.ToArray();

        mesh.RecalculateBounds();

        return mesh;
    }

    private Vector3 GetCenter(Vector3[] ring)
    {
        Vector3 sum = Vector3.zero;
        foreach (Vector3 point in ring) sum += point;
        return sum / ring.Length;
    }

    #endregion
}
