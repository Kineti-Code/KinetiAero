using Assets.Scripts.Mathematics;
using Assets.Scripts.Types;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
//using karkrefrigerator;

public class WingCreator : AeroObjectCreator<AirfoilBlueprints>
{
    #region Data Structures

    private struct LiftSetting
    {
        public InitializationSetting curveInitializationSetting;
        public float camberEffectivenessFactor;
    }

    private struct WingRib
    {
        public Pose pose;
        public float localT;
        public int geoIndex;
    }

    #endregion

    #region Settings & State

    private int numPhysicsDivisions = 5;
    private int radialSegments = 24;
    private int vertsPerMeter = 10;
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
        vertsPerMeter = Mathf.Max(EditorGUILayout.IntField("Vertices Per Meter", vertsPerMeter), 1);
    }

    protected override GameObject GenerateAeroObject(AirfoilBlueprints data)
    {
        GameObject wingRoot = new(meshName);
        AirfoilGeometryData[] allGeo = data.geometryData;

        // 1. Generate the master high-res path (The "Source of Truth")
        // vertsPerMeter is a global/field in your class
        WingRib[] masterRibs = GenerateWingRibs(allGeo, vertsPerMeter);
        var (targetUpper, targetLower) = GetMinimumResolution(allGeo);

        // 2. Setup the Segmentation Logic
        int numSegments = numPhysicsDivisions;
        int totalRibs = masterRibs.Length;
        Transform lastParent = wingRoot.transform;

        for (int s = 0; s < numSegments; s++)
        {
            // Calculate the "Bucket" indices for this specific segment
            // We use floating point ratios to ensure the segments perfectly touch
            float startRatio = (float)s / numSegments;
            float endRatio = (float)(s + 1) / numSegments;

            int startIdx = Mathf.RoundToInt(startRatio * (totalRibs - 1));
            int endIdx = Mathf.RoundToInt(endRatio * (totalRibs - 1));

            // Create the hierarchical GameObject
            GameObject segmentGO = new($"{meshName}_Segment_{s}");
            segmentGO.transform.SetParent(lastParent, false);

            // Define the Pivot Point (Localize the start rib pose to the parent)
            Vector3 worldStartPos = masterRibs[startIdx].pose.position;
            Quaternion worldStartRot = masterRibs[startIdx].pose.rotation;

            Vector3 localPos = (s == 0) ? worldStartPos : lastParent.InverseTransformPoint(worldStartPos);
            Quaternion localRot = (s == 0) ? worldStartRot : Quaternion.Inverse(lastParent.rotation) * worldStartRot;

            segmentGO.transform.SetLocalPositionAndRotation(localPos, localRot);

            // 3. Generate Localized Mesh Data
            List<Vector3[]> localRings = new();
            List<Vector3[]> localNormals = new();

            for (int i = startIdx; i <= endIdx; i++)
            {
                // Generate the global ring first
                var (ring, norms) = GenerateRingFromPose(
                    allGeo[masterRibs[i].geoIndex],
                    masterRibs[i].pose,
                    masterRibs[i].localT,
                    targetUpper,
                    targetLower
                );

                // Localize every point in the ring to the segment's pivot
                for (int p = 0; p < ring.Length; p++)
                {
                    ring[p] = segmentGO.transform.InverseTransformPoint(ring[p]);
                    norms[p] = Quaternion.Inverse(segmentGO.transform.localRotation) * (Quaternion.Inverse(lastParent.rotation) * norms[p]);
                }

                localRings.Add(ring);
                localNormals.Add(norms);
            }

            // 4. Construct and attach the Mesh
            // Pass startIdx so AddCap knows if it's a global boundary
            Mesh segmentMesh = BuildMeshFromRings(localRings, localNormals, allGeo, masterRibs, startIdx);
            segmentMesh.name = $"{meshName}_Mesh_{s}";

            // Using your helper to add renderer/filter
            segmentGO.AddAeroMesh(segmentMesh);

            // Update parent for the next iteration to create the chain
            lastParent = segmentGO.transform;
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

    private (int upper, int lower) GetMinimumResolution(AirfoilGeometryData[] geoData)
    {
        int minUpper = int.MaxValue;
        int minLower = int.MaxValue;

        foreach (AirfoilGeometryData geo in geoData)
        {
            if (geo.airfoilProfile == null || geo.airfoilProfile.upperSurface.Length == 0 || geo.airfoilProfile.lowerSurface.Length == 0) continue;

            minUpper = Mathf.Min(minUpper, geo.airfoilProfile.upperSurface.Length);
            minLower = Mathf.Min(minLower, geo.airfoilProfile.lowerSurface.Length);
        }

        return (minUpper, minLower);
    }

    private WingRib[] GenerateWingRibs(AirfoilGeometryData[] geoData, int vertsPerMeter)
    {
        List<WingRib> ribs = new();

        // 1. Calculate the 'Joints' (the connection points of each segment)
        Vector3[] joints = new Vector3[geoData.Length + 1];
        float[] cumulativeTwist = new float[geoData.Length + 1];
        float[] cumulativeDihedral = new float[geoData.Length + 1];

        Vector3 currentPos = Vector3.zero;
        joints[0] = currentPos;

        for (int i = 0; i < geoData.Length; i++)
        {
            float z = geoData[i].span;
            float x = Mathf.Tan(geoData[i].sweep * Mathf.Deg2Rad) * z;
            float y = Mathf.Tan(geoData[i].dihedral * Mathf.Deg2Rad) * z;

            currentPos += new Vector3(x, y, z);
            joints[i + 1] = currentPos;
            cumulativeTwist[i + 1] = cumulativeTwist[i] + geoData[i].twist;
            cumulativeDihedral[i + 1] = cumulativeDihedral[i] + geoData[i].dihedral;
        }

        AeroDebug.LogDesmosPoints(joints);

        // 2. Project GHOST POINTS (P0 for the root, P3 for the tip)
        // This gives the spline a 'starting direction' so it doesn't fold.
        Vector3 rootGhost = joints[0] - (joints[1] - joints[0]);
        Vector3 tipGhost = joints[^1] + (joints[^1] - joints[^2]);

        float twistGhostRoot = cumulativeTwist[0] - (cumulativeTwist[1] - cumulativeTwist[0]);
        float twistGhostTip = cumulativeTwist[^1] + (cumulativeTwist[^1] - cumulativeTwist[^2]);

        float dihGhostRoot = cumulativeDihedral[0] - (cumulativeDihedral[1] - cumulativeDihedral[0]);
        float dihGhostTip = cumulativeDihedral[^1] + (cumulativeDihedral[^1] - cumulativeDihedral[^2]);

        // 3. Main Generation Loop
        for (int g = 0; g < geoData.Length; g++)
        {
            AirfoilGeometryData geo = geoData[g];
            int steps = Mathf.Max(1, Mathf.CeilToInt(geo.span * vertsPerMeter));

            for (int i = 0; i < steps; i++)
            {
                float t = i / (float)steps;

                // --- Data Setup for Interpolation ---
                Vector3 p1 = joints[g];
                Vector3 p2 = joints[g + 1];

                float r1 = cumulativeTwist[g];
                float r2 = cumulativeTwist[g + 1];

                float d1 = cumulativeDihedral[g];
                float d2 = cumulativeDihedral[g + 1];

                Vector3 ribPos;
                float ribTwist;
                float ribDihedral;

                // --- Selective Interpolation Logic ---
                if (geo.interpolation == WingInterpolationType.Linear)
                {
                    // Simple Linear interpolation for straight-tapered sections
                    ribPos = Vector3.Lerp(p1, p2, t);
                    ribTwist = Mathf.Lerp(r1, r2, t);
                    ribDihedral = Mathf.Lerp(d1, d2, t);
                }
                else
                {
                    // Catmull-Rom for smooth, blended sections
                    Vector3 p0 = (g == 0) ? rootGhost : joints[g - 1];
                    Vector3 p3 = (g == geoData.Length - 1) ? tipGhost : joints[g + 2];

                    float r0 = (g == 0) ? twistGhostRoot : cumulativeTwist[g - 1];
                    float r3 = (g == geoData.Length - 1) ? twistGhostTip : cumulativeTwist[g + 2];

                    float d0 = (g == 0) ? dihGhostRoot : cumulativeDihedral[g - 1];
                    float d3 = (g == geoData.Length - 1) ? dihGhostTip : cumulativeDihedral[g + 2];

                    ribPos = Curves.CatmullRom(p0, p1, p2, p3, t);
                    ribTwist = Curves.CatmullRom(r0, r1, r2, r3, t);
                    ribDihedral = Curves.CatmullRom(d0, d1, d2, d3, t);
                }

                ribs.Add(new WingRib
                {
                    pose = new Pose(ribPos, Quaternion.Euler(-ribDihedral, 0, -ribTwist)),
                    localT = t,
                    geoIndex = g
                });
            }
        }

        // Final tip rib
        ribs.Add(new WingRib
        {
            pose = new Pose(joints[^1], Quaternion.Euler(-cumulativeDihedral[^1], 0, -cumulativeTwist[^1])),
            localT = 1f,
            geoIndex = geoData.Length - 1
        });

        Vector3[] ribPositions = ribs.Select(r => r.pose.position).ToArray();
        AeroDebug.LogDesmosPoints(ribPositions);

        return ribs.ToArray();
    }

    private (Vector3[] ring, Vector3[] normals) GenerateRingFromPose(AirfoilGeometryData geo, Pose pose, float segmentT, int targetUpper, int targetLower)
    {
        // 1. Resample surfaces
        Vector2[] upper = ResampleSurface(geo.airfoilProfile.upperSurface, targetUpper);
        Vector2[] lower = ResampleSurface(geo.airfoilProfile.lowerSurface, targetLower);

        // We subtract 1 because the Leading Edge point is shared by both arrays
        int totalPoints = targetUpper + targetLower - 1;
        Vector3[] ring = new Vector3[totalPoints];
        Vector3[] ringNormals = new Vector3[totalPoints];

        Matrix4x4 m = Matrix4x4.TRS(pose.position, pose.rotation, Vector3.one);
        float chord = Mathf.Lerp(geo.rootChord, geo.tipChord, segmentT);

        int currentIndex = 0;

        for (int i = 0; i < upper.Length; i++)
        {
            Vector3 localPt = new((upper[i].x - 1f) * chord, upper[i].y * chord, 0f);
            ring[currentIndex++] = m.MultiplyPoint3x4(localPt);
        }

        for (int i = 1; i < lower.Length; i++)
        {
            Vector3 localPt = new((lower[i].x - 1f) * chord, lower[i].y * chord, 0f);
            ring[currentIndex++] = m.MultiplyPoint3x4(localPt);
        }

        currentIndex = 0;

        for (int i = 0; i < upper.Length; i++)
        {
            ringNormals[currentIndex] = GetNormalFromSurface(
                i,
                upper,
                pose.rotation
            );
            currentIndex++;
        }

        for (int i = 1; i < lower.Length; i++)
        {
            ringNormals[currentIndex] = GetNormalFromSurface(
                i,
                lower,
                pose.rotation
            );
            currentIndex++;
        }

        return (ring, ringNormals);
    }

    private Vector2[] ResampleSurface(Vector2[] originalSurface, int targetCount)
    {
        Vector2[] resampled = new Vector2[targetCount];
        for (int i = 0; i < targetCount; i++)
        {
            float t = i / (float)(targetCount - 1);

            float floatIndex = t * (originalSurface.Length - 1);
            int lower = Mathf.FloorToInt(floatIndex);
            int upper = Mathf.CeilToInt(floatIndex);
            float lerpFactor = floatIndex - lower;

            resampled[i] = Vector2.Lerp(originalSurface[lower], originalSurface[upper], lerpFactor);
        }
        return resampled;
    }

    private Vector3 GetNormalFromSurface(int index, Vector2[] surface, Quaternion ribRotation)
    {
        int next = Mathf.Min(index + 1, surface.Length - 1);
        int prev = Mathf.Max(index - 1, 0);

        // Get the 2D tangent on the airfoil plane
        Vector2 tangent2D = (surface[next] - surface[prev]).normalized;
        Vector3 tangent3D = ribRotation * new Vector2(tangent2D.x, tangent2D.y);

        Vector3 normal = Vector3.Cross(tangent3D, ribRotation * Vector3.forward).normalized;

        return normal;
    }

    private Mesh BuildMeshFromRings(List<Vector3[]> rings, List<Vector3[]> normals, AirfoilGeometryData[] geoData, WingRib[] ribs, int startIndex)
    {
        if (rings == null || rings.Count < 2) return null;

        Mesh mesh = new() { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };

        List<Vector3> verts = new();
        List<Vector3> finalNorms = new(); // Must match verts count exactly
        List<int> triangles = new();

        int pointsPerRing = rings[0].Length;

        // 1. Handle Caps
        for (int r = 0; r < rings.Count; r++)
        {
            int globalRibIdx = startIndex + r;
            int geoIdx = ribs[globalRibIdx].geoIndex;

            if (geoData[geoIdx].closeEdges)
            {
                // Start Cap
                if (r == 0 && (globalRibIdx == 0 || ribs[globalRibIdx - 1].geoIndex != geoIdx))
                {
                    // Root cap faces "Left" (relative to the wing segment)
                    AddCapWithNormals(verts, finalNorms, triangles, rings[r], Vector3.left, true);
                }

                // End Cap
                if (r == rings.Count - 1 && (globalRibIdx == ribs.Length - 1 || ribs[globalRibIdx + 1].geoIndex != geoIdx))
                {
                    // Tip cap faces "Right"
                    AddCapWithNormals(verts, finalNorms, triangles, rings[r], Vector3.right, false);
                }
            }
        }

        // 2. Generate the "Skin"
        int skinStartOffset = verts.Count;

        for (int r = 0; r < rings.Count; r++)
        {
            verts.AddRange(rings[r]);
            finalNorms.AddRange(normals[r]); // Add your manual normals here!
        }

        for (int r = 0; r < rings.Count - 1; r++)
        {
            int currentRingOffset = skinStartOffset + (r * pointsPerRing);
            int nextRingOffset = skinStartOffset + ((r + 1) * pointsPerRing);

            for (int p = 0; p < pointsPerRing; p++)
            {
                int pNext = (p + 1) % pointsPerRing;

                int v0 = currentRingOffset + p;
                int v1 = currentRingOffset + pNext;
                int v2 = nextRingOffset + p;
                int v3 = nextRingOffset + pNext;

                // Clockwise winding for Unity
                triangles.Add(v0);
                triangles.Add(v2);
                triangles.Add(v1);

                triangles.Add(v1);
                triangles.Add(v2);
                triangles.Add(v3);
            }
        }

        mesh.vertices = verts.ToArray();
        mesh.normals = finalNorms.ToArray(); // Now they match 1:1
        mesh.triangles = triangles.ToArray();

        mesh.RecalculateBounds();
        // Do NOT call RecalculateNormals() here, it will overwrite your work.

        return mesh;
    }

    private void AddCapWithNormals(List<Vector3> vertices, List<Vector3> norms, List<int> triangles, Vector3[] ring, Vector3 facingDir, bool reverse)
    {
        int centerIndex = vertices.Count;
        vertices.Add(GetCenter(ring));
        norms.Add(facingDir); // The hub faces the same way as the rim

        int ringStartIndex = vertices.Count;
        foreach (Vector3 p in ring)
        {
            vertices.Add(p);
            norms.Add(facingDir); // Every vertex in the cap faces the same direction (Flat shading)
        }

        for (int i = 0; i < ring.Length; i++)
        {
            int current = ringStartIndex + i;
            int next = ringStartIndex + (i + 1) % ring.Length;

            if (reverse)
            {
                triangles.Add(centerIndex);
                triangles.Add(next);
                triangles.Add(current);
            }
            else
            {
                triangles.Add(centerIndex);
                triangles.Add(current);
                triangles.Add(next);
            }
        }
    }

    private Vector3 GetCenter(Vector3[] ring)
    {
        Vector3 sum = Vector3.zero;
        foreach (Vector3 point in ring) sum += point;
        return sum / ring.Length;
    }

    #endregion
}
