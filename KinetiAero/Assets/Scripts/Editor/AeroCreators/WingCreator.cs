using Assets.Scripts.Data.Aircraft.GeometricData;
using Assets.Scripts.Editor.AeroCreators;
using Assets.Scripts.Mathematics;
using Assets.Scripts.Types;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
//using karkrefrigerator;

namespace Assets.Scripts.Editor.AeroCreators {
    // TODO
    // Comment stuff
    // Find a better way to define physics and geometry data (rn if u want to sync them its not possible)
    // Calculate volume --> make fuel and mass stuff work
    // Let people save meshes - Should just define a folder that all meshes go into
    // Figure out how physics stuff should work
    /// <summary>
    /// Editor tool to create wings
    /// </summary>
    public class WingCreator : AeroObjectCreator<AirfoilBlueprints>
    {
        #region Data Structures

        /// <summary>
        /// Stores user provided data needed to create a lift curve
        /// </summary>
        private struct LiftSetting
        {
            public InitializationSetting curveInitializationSetting;
            public float camberEffectivenessFactor;
        }

        /// <summary>
        /// Defines the orientation and length of a ring for the wing
        /// </summary>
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
        private AeroDefinition[] currentDefinition;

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

        protected override float GetCurrentVolume() => 67.67f;

        protected override void DrawGeometrySettings()
        {
            GUILayout.Label("Subdivision Settings", EditorStyles.boldLabel);

            numPhysicsDivisions = Mathf.Max(EditorGUILayout.IntField("Physics Node Count", numPhysicsDivisions), ActiveData.physicsData.Length);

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
            vertsPerMeter = Mathf.Max(EditorGUILayout.IntField("Vertices Per Meter", vertsPerMeter), 1);
        }

        protected override GameObject GenerateAeroObject(AirfoilBlueprints data)
        {
            GameObject wingRoot = new(meshName);
            AirfoilGeometryData[] allGeo = data.geometryData;

            WingRib[] masterRibs = GenerateWingRibs(allGeo, vertsPerMeter);
            var (targetUpper, targetLower) = GetMinimumResolution(allGeo);

            int numSegments = numPhysicsDivisions;
            int totalRibs = masterRibs.Length;
            Transform lastParent = wingRoot.transform;

            for (int s = 0; s < numSegments; s++)
            {
                float startRatio = (float)s / numSegments;
                float endRatio = (float)(s + 1) / numSegments;

                int startIdx = Mathf.RoundToInt(startRatio * (totalRibs - 1));
                int endIdx = Mathf.RoundToInt(endRatio * (totalRibs - 1));

                GameObject segmentGO = new($"{meshName}_Segment_{s}");
                segmentGO.transform.SetParent(lastParent, false);

                Vector3 worldStartPos = masterRibs[startIdx].pose.position;
                Quaternion worldStartRot = masterRibs[startIdx].pose.rotation;

                Vector3 localPos = (s == 0) ? worldStartPos : lastParent.InverseTransformPoint(worldStartPos);
                Quaternion localRot = (s == 0) ? worldStartRot : Quaternion.Inverse(lastParent.rotation) * worldStartRot;

                segmentGO.transform.SetLocalPositionAndRotation(localPos, localRot);

                List<Vector3[]> localRings = new();
                List<Vector3[]> localNormals = new();

                for (int i = startIdx; i <= endIdx; i++)
                {
                    var (ring, norms) = GenerateRingFromPose(
                        allGeo[masterRibs[i].geoIndex],
                        masterRibs[i].pose,
                        masterRibs[i].localT,
                        targetUpper,
                        targetLower
                    );

                    for (int p = 0; p < ring.Length; p++)
                    {
                        ring[p] = segmentGO.transform.InverseTransformPoint(ring[p]);
                        norms[p] = Quaternion.Inverse(segmentGO.transform.localRotation) * (Quaternion.Inverse(lastParent.rotation) * norms[p]);
                    }

                    localRings.Add(ring);
                    localNormals.Add(norms);
                }

                Mesh segmentMesh = BuildMeshFromRings(localRings, localNormals, allGeo, masterRibs, startIdx);
                segmentMesh.name = $"{meshName}_Mesh_{s}";

                segmentGO.AddAeroMesh(segmentMesh);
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

                // Geo data still needed to create lift curves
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

            Vector3[] joints = new Vector3[geoData.Length + 1];
            float[] cumulativeTwist = new float[geoData.Length + 1];
            float[] cumulativeDihedral = new float[geoData.Length + 1];

            Vector3 currentPos = Vector3.zero;
            joints[0] = currentPos;

            // Calculate joints (connections between segments + at beginning and end)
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

            for (int g = 0; g < geoData.Length; g++)
            {
                AirfoilGeometryData geo = geoData[g];
                int steps = Mathf.Max(1, Mathf.CeilToInt(geo.span * vertsPerMeter));

                Curves.GetSplinePoints(joints, g, out var p0, out var p1, out var p2, out var p3);
                Curves.GetSplinePoints(cumulativeTwist, g, out var r0, out var r1, out var r2, out var r3);
                Curves.GetSplinePoints(cumulativeDihedral, g, out var d0, out var d1, out var d2, out var d3);

                for (int i = 0; i < steps; i++)
                {
                    float t = i / (float)steps;
                    Vector3 ribPos;
                    float ribTwist, ribDihedral;

                    if (geo.interpolation == WingInterpolationType.Linear)
                    {
                        ribPos = Vector3.Lerp(p1, p2, t);
                        ribTwist = Mathf.Lerp(r1, r2, t);
                        ribDihedral = Mathf.Lerp(d1, d2, t);
                    }
                    else
                    {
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

            // Final rib
            ribs.Add(new WingRib
            {
                pose = new Pose(joints[^1], Quaternion.Euler(-cumulativeDihedral[^1], 0, -cumulativeTwist[^1])),
                localT = 1f,
                geoIndex = geoData.Length - 1
            });

            return ribs.ToArray();
        }

        private (Vector3[] ring, Vector3[] normals) GenerateRingFromPose(AirfoilGeometryData geo, Pose pose, float segmentT, int targetUpper, int targetLower)
        {
            Vector2[] upper = ResampleSurface(geo.airfoilProfile.upperSurface, targetUpper);
            Vector2[] lower = ResampleSurface(geo.airfoilProfile.lowerSurface, targetLower);

            int totalPoints = targetUpper + targetLower - 1; // Minus 1 since leading edge is shared by both arrays
            Vector3[] ring = new Vector3[totalPoints];
            Vector3[] ringNormals = new Vector3[totalPoints];

            Matrix4x4 m = Matrix4x4.TRS(pose.position, pose.rotation, Vector3.one);
            float chord = Mathf.Lerp(geo.rootChord, geo.tipChord, segmentT);
            int nextIndex = 0;

            ProcessSurface(upper, ring, ringNormals, ref nextIndex, m, chord, pose.rotation, false);
            ProcessSurface(lower, ring, ringNormals, ref nextIndex, m, chord, pose.rotation, true);

            return (ring, ringNormals);
        }

        private void ProcessSurface(Vector2[] surfaceCoords, Vector3[] ring, Vector3[] normals, ref int index, Matrix4x4 matrix, float chord, Quaternion rotation, bool skipFirst)
        {
            int loopStart = skipFirst ? 1 : 0;

            for (int i = loopStart; i < surfaceCoords.Length; i++)
            {
                Vector3 localPt = new((surfaceCoords[i].x - 1f) * chord, surfaceCoords[i].y * chord, 0f);
                ring[index] = matrix.MultiplyPoint3x4(localPt);
                normals[index] = GetNormalFromSurface(i, surfaceCoords, rotation);
                index++;
            }
        }

        /// <summary>
        /// Reduces size of airfoil coordinates to a specific amount.
        /// </summary>
        /// <param name="originalSurface">Original array of coordinates.</param>
        /// <param name="targetCount">Target amount of coordinates.</param>
        /// <returns>New coordinate array with target amount of coordinates.</returns>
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

            Mesh mesh = new();

            List<Vector3> verts = new();
            List<Vector3> norms = new();
            List<int> triangles = new();

            int pointsPerRing = rings[0].Length;

            for (int r = 0; r < rings.Count; r++)
            {
                int globalRibIdx = startIndex + r;
                int geoIdx = ribs[globalRibIdx].geoIndex;

                if (geoData[geoIdx].closeEdges)
                {
                    if (r == 0 && (globalRibIdx == 0 || ribs[globalRibIdx - 1].geoIndex != geoIdx))
                        AddCapWithNormals(verts, norms, triangles, rings[r], Vector3.left, true);

                    if (r == rings.Count - 1 && (globalRibIdx == ribs.Length - 1 || ribs[globalRibIdx + 1].geoIndex != geoIdx))
                        AddCapWithNormals(verts, norms, triangles, rings[r], Vector3.right, false);
                }
            }

            int skinStartOffset = verts.Count;

            for (int r = 0; r < rings.Count; r++)
            {
                verts.AddRange(rings[r]);
                norms.AddRange(normals[r]);
            }

            if (verts.Count > 65535) // Make sure people aren't making meshes too large (unsigned 16-bit int limit)
            {
                Debug.LogError("Mesh exceeds maximum vertex count (65535)! Reduce resolution or create more subdivisions.");
                return mesh;
            }

            for (int r = 0; r < rings.Count - 1; r++)
            {
                int currentRingOffset = skinStartOffset + (r * pointsPerRing);
                int nextRingOffset = skinStartOffset + ((r + 1) * pointsPerRing);
                StitchRings(triangles, currentRingOffset, nextRingOffset, pointsPerRing, StitchDirection.Clockwise);
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(triangles, 0);

            mesh.RecalculateBounds();

            return mesh;
        }

        #endregion
    }
}