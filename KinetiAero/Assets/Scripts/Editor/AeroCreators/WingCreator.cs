using Assets.Scripts.Data.Aircraft.Geometry;
using Assets.Scripts.Data.Aircraft.Physics;
using Assets.Scripts.Editor.AeroCreators;
using Assets.Scripts.Mathematics;
using Assets.Scripts.Types;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
//using karkrefrigerator;

namespace Assets.Scripts.Editor.AeroCreators {
    /// <summary>
    /// Editor tool to create wings
    /// </summary>
    public class WingCreator : AeroObjectCreator<WingGeometryData>
    {
        #region Data Structures

        private struct SubdivisionSetting
        {
            public bool weldPhysicsToPrevious;
            public int numPhysicsSubdivisions;
        }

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
            /// <summary>
            /// Position and rotation of the rib (based on dihedral and twist)
            /// </summary>
            public Pose pose;

            /// <summary>
            /// What percentage of the local wing segment span this rib is located at (0 = root, 1 = tip)
            /// </summary>
            public float localSegmentPosition;

            /// <summary>
            /// Which rib this is in the array of wing ribs
            /// </summary>
            public int globalRibIndex;
        }

        #endregion

        #region Settings & State

        private AirfoilPhysicsData[] physicsData;
        private SubdivisionSetting[] subdivisionSettings;
        private LiftSetting[] liftSettings;
        private AeroDefinition[] currentDefinition;

        private float estimatedFuselageRadius = 4.5f;

        private int radialSegments = 24;
        private int vertsPerMeter = 10;

        private Vector2 liftSettingsScrollPos;
        private Vector2 infoScrollPos;

        private bool segmentsCreated;
        private bool subdivisionsInitialized;

        [MenuItem("Tools/Aircraft Creator/Wing Creator")]
        private static void ShowWindow() => GetWindow<WingCreator>("Wing Creator");

        #endregion

        #region Base Class Overrides

        protected override void DrawSettings()
        {
            DrawGeometrySettings();
            EditorGUILayout.Space(20);

            if (segmentsCreated && subdivisionSettings != null && subdivisionsInitialized)
            {
                DisplayInfo();
                EditorGUILayout.Space(20);

                DrawGenerationSettings();
                EditorGUILayout.Space(20);

                DrawMassFuelSection();
                EditorGUILayout.Space(30);
            }
        }

        protected override string GetDefaultFileName() => "NewWing";

        public override void OnActiveDataChanged()
        {
            subdivisionSettings = ActiveData != null ? new SubdivisionSetting[ActiveData.geometryData.Length] : new SubdivisionSetting[0];
            currentDefinition = null;
            segmentsCreated = false;
            subdivisionsInitialized = false;
        }

        public override bool ReadyToGenerate()
        {
            return segmentsCreated && subdivisionsInitialized && subdivisionSettings != null;
        }

        protected override WingGeometryData CreateInitialData()
        {
            WingGeometryData asset = CreateInstance<WingGeometryData>();
            massFuelData = new MassFuelData();
            return asset;
        }

        protected override float GetCurrentVolume() => 67.67f;

        protected override void DrawGeometrySettings()
        {
            if (subdivisionSettings == null) return;

            DrawSubdivisionSettings(out int totalSegmentCount, out List<int> currentWeldedChain);

            EditorGUILayout.Space(5);
            DrawPhysicsSettings(totalSegmentCount, currentWeldedChain);
            
            EditorGUILayout.Space(15);
            DrawSegmentCreation();
        }

        public override void DrawGenerationSettings()
        {
            base.DrawGenerationSettings();
            radialSegments = Mathf.Max(EditorGUILayout.IntField("Radial Segments", radialSegments), 1);
            vertsPerMeter = Mathf.Max(EditorGUILayout.IntField("Vertices Per Meter", vertsPerMeter), 1);
        }

        protected override GameObject GenerateAeroObject(WingGeometryData data)
        {
            GameObject wingRoot = new(meshName);
            Transform lastParent = wingRoot.transform;

            if (currentDefinition == null || currentDefinition.Length == 0) return wingRoot;

            WingRib[] masterRibs = GenerateWingRibs(data.geometryData, vertsPerMeter);
            var (targetUpper, targetLower) = GetMinimumResolution(data.geometryData);

            // Last rib accessed in the for loop. Used to track starting position and rotation for next segment of ribs.
            int ribIndexPointer = 0;

            // Iterate through parts of wing definition
            for (int s = 0; s < currentDefinition.Length; s++)
            {
                AeroDefinition def = currentDefinition[s];

                // Find how many ribs are in this part of the definition
                int ribsInThisSubdivision = Mathf.Max(1, Mathf.CeilToInt(def.geometry.span * vertsPerMeter));
                int endRibIndex = Mathf.Min(ribIndexPointer + ribsInThisSubdivision, masterRibs.Length - 1);

                GameObject segmentGO = new($"{meshName}_Segment_{s}");
                segmentGO.transform.SetParent(lastParent, false);

                // Frame the segment local transform system relative to the previous node anchor
                Vector3 worldStartPos = masterRibs[ribIndexPointer].pose.position;
                Quaternion worldStartRot = masterRibs[ribIndexPointer].pose.rotation;

                Vector3 localPos = (s == 0) ? worldStartPos : lastParent.InverseTransformPoint(worldStartPos);
                Quaternion localRot = (s == 0) ? worldStartRot : Quaternion.Inverse(lastParent.rotation) * worldStartRot;
                segmentGO.transform.SetLocalPositionAndRotation(localPos, localRot); // Position this segment at the end position of the last segment

                List<Vector3[]> localRings = new();
                List<Vector3[]> localNormals = new();

                // Iterate through ribs in the current aerodefinition
                for (int i = ribIndexPointer; i <= endRibIndex; i++)
                {
                    int originalGeoIndex = masterRibs[i].globalRibIndex;
                    AirfoilGeometry originalMasterGeo = data.geometryData[originalGeoIndex];

                    var (ring, norms) = GenerateRingFromPose(
                        originalMasterGeo,
                        masterRibs[i].pose,
                        masterRibs[i].localSegmentPosition,
                        targetUpper,
                        targetLower
                    );

                    // Convert world position ring points to be local to wing segment game object
                    for (int p = 0; p < ring.Length; p++)
                    {
                        ring[p] = segmentGO.transform.InverseTransformPoint(ring[p]);
                        norms[p] = Quaternion.Inverse(segmentGO.transform.localRotation) * (Quaternion.Inverse(lastParent.rotation) * norms[p]);
                    }

                    localRings.Add(ring);
                    localNormals.Add(norms);
                }

                // Determine if wing segment needs a cap
                int masterGeoIdx = masterRibs[ribIndexPointer].globalRibIndex;
                bool capEdge = data.geometryData[masterGeoIdx].closeEdges;

                // Decide which side of wing segment needs cap
                bool shouldCloseStart = capEdge && (s == 0);
                bool shouldCloseEnd = capEdge && (s == currentDefinition.Length - 1);

                // Create full wing segment mesh (connecting all the ribs together yoiy)
                Mesh segmentMesh = BuildMeshFromRings(localRings, localNormals, shouldCloseStart, shouldCloseEnd);
                segmentMesh.name = $"{meshName}_Mesh_{s}";

                segmentGO.AddAeroMesh(segmentMesh);

                // TODO: add physics stuff later using def.physics

                lastParent = segmentGO.transform;
                ribIndexPointer = endRibIndex;
            }

            return wingRoot;
        }

        #endregion

        #region Subdivision GUI

        private void DrawSubdivisionSettings(out int totalSegmentCount, out List<int> currentWeldedChain)
        {
            GUILayout.Label("Subdivision Settings", EditorStyles.boldLabel);

            currentWeldedChain = new();
            totalSegmentCount = 0;

            // --- PHASE 1: SUBDIVISION DRAWING & SUMMATION ---
            for (int i = 0; i < subdivisionSettings.Length; i++)
            {
                currentWeldedChain.Add(i + 1);
                bool nextIsWelded = (i + 1 < subdivisionSettings.Length) && subdivisionSettings[i + 1].weldPhysicsToPrevious;

                EditorGUILayout.BeginVertical();

                GUILayout.Label($"Segment {i + 1}", EditorStyles.boldLabel);

                if (i == 0)
                    subdivisionSettings[i].weldPhysicsToPrevious = false;
                else
                    subdivisionSettings[i].weldPhysicsToPrevious = EditorGUILayout.Toggle("Weld Physics to Previous", subdivisionSettings[i].weldPhysicsToPrevious);

                if (!nextIsWelded)
                {
                    subdivisionSettings[i].numPhysicsSubdivisions = Mathf.Max(EditorGUILayout.IntField("Num Physics Subdivisions", subdivisionSettings[i].numPhysicsSubdivisions), 1);
                    EditorGUILayout.Space(10);
                    currentWeldedChain.Clear();
                }
                else
                    subdivisionSettings[i].numPhysicsSubdivisions = 0;

                EditorGUILayout.EndVertical();
            }

            // Accumulate total node slots accurately
            foreach (SubdivisionSetting setting in subdivisionSettings)
                totalSegmentCount += setting.numPhysicsSubdivisions;
        }

        private void DrawPhysicsSettings(int totalSegmentCount, List<int> currentWeldedChain)
        {
            if (totalSegmentCount > 0)
            {
                GUILayout.Label("Physics Initialization", EditorStyles.boldLabel);

                // FIX #1 & #2: Safe Array Synchronization. 
                // We expand/shrink the array dynamically without losing existing references!
                if (physicsData == null)
                {
                    physicsData = new AirfoilPhysicsData[totalSegmentCount];
                }
                else if (physicsData.Length != totalSegmentCount)
                {
                    System.Array.Resize(ref physicsData, totalSegmentCount);
                }

                int currentSlotIndex = 0;
                currentWeldedChain.Clear();

                for (int i = 0; i < subdivisionSettings.Length; i++)
                {
                    currentWeldedChain.Add(i + 1);
                    bool nextIsWelded = (i + 1 < subdivisionSettings.Length) && subdivisionSettings[i + 1].weldPhysicsToPrevious;

                    if (!nextIsWelded)
                    {
                        string blockLabel = "Segment";
                        if (currentWeldedChain.Count == 1) blockLabel += $" {currentWeldedChain[0]}";
                        else blockLabel += "s " + string.Join(", ", currentWeldedChain.GetRange(0, currentWeldedChain.Count - 1)) + $" & {currentWeldedChain[^1]}";

                        for (int j = 0; j < subdivisionSettings[i].numPhysicsSubdivisions; j++)
                        {
                            if (currentSlotIndex >= physicsData.Length) break; // Direct boundary safety guardrail

                            string finalNodeName = (subdivisionSettings[i].numPhysicsSubdivisions > 1)
                                ? $"{blockLabel} (Node {j + 1})"
                                : blockLabel;

                            // Group layout for ultra-clean UI field alignment
                            EditorGUILayout.BeginHorizontal();
                            GUILayout.Label(finalNodeName, EditorStyles.miniLabel, GUILayout.Width(150));
                            physicsData[currentSlotIndex] = (AirfoilPhysicsData)EditorGUILayout.ObjectField(physicsData[currentSlotIndex], typeof(AirfoilPhysicsData), false);
                            EditorGUILayout.EndHorizontal();

                            currentSlotIndex++;
                        }
                        currentWeldedChain.Clear();
                    }
                }
            }
        }

        private void DrawSegmentCreation()
        {
            if (GUILayout.Button("Create Segments") && physicsData != null && physicsData.Length > 0)
            {
                currentDefinition = GenerateSubdivisionData();

                if (currentDefinition != null && currentDefinition.Length > 0)
                {
                    liftSettings = new LiftSetting[currentDefinition.Length];
                    // Explicitly initialize each index struct inside the array to prevent NullReference exceptions later
                    for (int i = 0; i < liftSettings.Length; i++)
                        liftSettings[i] = new LiftSetting();

                    segmentsCreated = true;
                }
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
                            node.geometry,
                            settings.camberEffectivenessFactor,
                            node.physics.oswaldEfficiency
                        );
                    }
                }

                CheckSubdivisionInitialization();
            }
        }

        private void CheckSubdivisionInitialization()
        {
            foreach (AeroDefinition definition in currentDefinition)
            {
                if (definition.liftCurve.keys.Length == 0)
                {
                    subdivisionsInitialized = false;
                    return;
                }
            }

            subdivisionsInitialized = true;
        }

        #endregion

        #region Subdivision Generation

        private AeroDefinition[] GenerateSubdivisionData()
        {
            List<AeroDefinition> definitions = new();
            int physicsDataIndex = 0;

            int i = 0;
            while (i < ActiveData.geometryData.Length)
            {
                // 1. Gather all segments belonging to this welded cluster group
                List<int> clusterIndices = new() { i };
                float totalClusterSpan = ActiveData.geometryData[i].span;

                // Peak ahead and look for consecutive welded segments
                int nextIdx = i + 1;
                while (nextIdx < ActiveData.geometryData.Length && subdivisionSettings[nextIdx].weldPhysicsToPrevious)
                {
                    clusterIndices.Add(nextIdx);
                    totalClusterSpan += ActiveData.geometryData[nextIdx].span;
                    nextIdx++;
                }

                // The "Master" segment index of this cluster holds the user's subdivision counts
                int divisions = subdivisionSettings[i].numPhysicsSubdivisions;
                divisions = Mathf.Max(1, divisions); // Guard rail fallback

                // Calculate the physical span width of one subdivision across this entire combined cluster
                float subSpan = totalClusterSpan / divisions;

                // 2. Divide this cluster group into panels
                for (int d = 0; d < divisions; d++)
                {
                    // Find exactly where this physics panel starts and ends relative to the cluster's global span distance
                    float panelStartDistance = d * subSpan;
                    float panelEndDistance = (d + 1) * subSpan;

                    // Figure out which structural segment the start and end of this physics panel lands in
                    int startSegmentGeoIdx = GetSegmentIndexAtDistance(clusterIndices, panelStartDistance, out float localStartDist);
                    int endSegmentGeoIdx = GetSegmentIndexAtDistance(clusterIndices, panelEndDistance, out float localEndDist);

                    AirfoilGeometry startGeo = ActiveData.geometryData[startSegmentGeoIdx];
                    AirfoilGeometry endGeo = ActiveData.geometryData[endSegmentGeoIdx];

                    // Safely map standard structural linear progress variables (0 to 1) inside those hit targets
                    float tStart = localStartDist / startGeo.span;
                    float tEnd = localEndDist / endGeo.span;

                    // Sample chords precisely across the cluster boundaries
                    float subRootChord = Mathf.Lerp(startGeo.rootChord, startGeo.tipChord, tStart);
                    float subTipChord = Mathf.Lerp(endGeo.rootChord, endGeo.tipChord, tEnd);

                    // Inherit angles from the structural mid-point or master segment context
                    float subTwist = Mathf.Lerp(startGeo.twist, endGeo.twist, (tStart + tEnd) * 0.5f) / divisions;
                    float subSweep = Mathf.Lerp(startGeo.sweep, endGeo.sweep, (tStart + tEnd) * 0.5f);

                    bool closeEdges = ActiveData.geometryData[clusterIndices[0]].closeEdges && (d == 0);
                    bool closeEnd = ActiveData.geometryData[clusterIndices[^1]].closeEdges && (d == divisions - 1);

                    // Construct our beautifully isolated 1:1 data passport geometry piece
                    AirfoilGeometry panelGeo = new(
                        startGeo.airfoilProfile,
                        startGeo.interpolation,
                        subSpan,
                        startGeo.incidence,
                        startGeo.dihedral,
                        subSweep,
                        closeEdges || closeEnd,
                        subRootChord,
                        subTipChord,
                        subTwist
                    );

                    // Safely assign the pre-mapped drag-and-drop user asset configuration
                    AirfoilPhysics panelPhysics = (physicsDataIndex < physicsData.Length && physicsData[physicsDataIndex] != null)
                        ? physicsData[physicsDataIndex].physics
                        : null;

                    definitions.Add(new AeroDefinition(panelGeo, panelPhysics, new AnimationCurve()));
                    physicsDataIndex++;
                }

                // Advance our master loop index past the entire processed cluster block
                i = nextIdx;
            }

            return definitions.ToArray();
        }

        /// <summary>
        /// Helper method to find exactly where an absolute distance measurement falls inside a cluster chain
        /// </summary>
        /// <param name="clusterIndices"></param>
        /// <param name="distance"></param>
        /// <param name="localDistance"></param>
        /// <returns></returns>
        private int GetSegmentIndexAtDistance(List<int> clusterIndices, float distance, out float localDistance)
        {
            float accumulatedDistance = 0f;

            for (int c = 0; c < clusterIndices.Count; c++)
            {
                int geoIndex = clusterIndices[c];
                float segSpan = ActiveData.geometryData[geoIndex].span;

                if (distance <= accumulatedDistance + segSpan || c == clusterIndices.Count - 1)
                {
                    localDistance = Mathf.Clamp(distance - accumulatedDistance, 0f, segSpan);
                    return geoIndex;
                }

                accumulatedDistance += segSpan;
            }

            localDistance = 0f;
            return clusterIndices[0];
        }

        #endregion

        #region Wing Information

        public void DisplayInfo()
        {
            GUILayout.Label("Wing Information", EditorStyles.boldLabel);
            estimatedFuselageRadius = EditorGUILayout.FloatField("Estimated Fuselage Radius", estimatedFuselageRadius);
            infoScrollPos = EditorGUILayout.BeginScrollView(infoScrollPos);

            DisplayMainWingInfo();
            DisplayAileronInfo();

            EditorGUILayout.EndScrollView();
        }

        private void DisplayMainWingInfo()
        {
            GUILayout.Label("Main Wing", EditorStyles.boldLabel);

            DisplayCombinedWingInfo();

            // TODO: do ts later
            //GUILayout.Space(10);

            //DisplayWingPanelInfo();
        }

        private void DisplayCombinedWingInfo()
        {
            GUILayout.Label("Combined Geometry");

            EditorGUILayout.HelpBox($"Wing Span: {ActiveData.WingSpan:F2} m\n" +
                $"Wing Planform Area: {ActiveData.PlanformArea:F2} m²\n" +
                $"Mean Geometric Chord: {ActiveData.MeanGeometricChord:F2} m\n" +
                $"Mean Aerodynamic Chord: {ActiveData.MeanAerodynamicChord:F2} m\n" +
                $"Aspect Ratio: {ActiveData.AspectRatio:F2}\n" +
                $"Taper Ratio: {ActiveData.TaperRatio:F2}\n" +
                $"Average Sweep: {ActiveData.AverageSweep:F2}°", MessageType.Info);

            GUILayout.Label("Combined Physics");

            float averageOswaldEfficiency = GetAverageOswaldEfficiency();
            float averageParasiticDrag = GetAverageParasiticDrag();

            EditorGUILayout.HelpBox($"Average Oswald Efficiency: {averageOswaldEfficiency:F2}\n" +
                $"Average Parasitic Drag: {averageParasiticDrag:F2}", MessageType.Info);
            
        }

        private void DisplayWingPanelInfo()
        {
            GUILayout.Label("Wing Panel Info");

            // planform area
            // 

            EditorGUILayout.HelpBox($"", MessageType.Info);
        }

        private void DisplayAileronInfo()
        {
            GUILayout.Label("Ailerons", EditorStyles.boldLabel);

            DisplayCombinedAileronInfo();

            GUILayout.Space(10);

            for (int i = 0; i < ActiveData.controlGeometryData.aileronData.Length; i++)
                DisplayIndividualAileronInfo(i);
        }

        private void DisplayCombinedAileronInfo()
        {
            GUILayout.Label("Combined Geometry");

            float totalSpan = ActiveData.AileronsSpan;
            float totalPlanformArea = ActiveData.AileronsPlanformArea;

            EditorGUILayout.HelpBox($"Span: {totalSpan:F2} m\n" +
                $"Planform Area: {totalPlanformArea:F2} m²\n", MessageType.Info);

            GUILayout.Label("Combined Wing Relations");

            float totalSpanPercentage = ActiveData.WingSpan > 0 ? totalSpan / ActiveData.WingSpan * 100f : 0f;
            float totalAreaPercentage = ActiveData.PlanformArea > 0 ? totalPlanformArea / ActiveData.PlanformArea * 100f : 0f;
            float totalRollMomentArm = ActiveData.RollMomentArm(estimatedFuselageRadius);

            float weightedChordRatioSum = 0f;
            float singleSideAileronArea = totalPlanformArea * 0.5f;

            if (singleSideAileronArea > 0f && ActiveData.controlGeometryData.aileronData != null)
            {
                foreach (AileronGeometryData aileron in ActiveData.controlGeometryData.aileronData)
                {
                    float localWingChord = ActiveData.WingChordAtAileron(aileron);

                    if (localWingChord > 0f)
                    {
                        float localChordRatio = ActiveData.AileronChord(aileron) / localWingChord;
                        weightedChordRatioSum += localChordRatio * ActiveData.AileronPlanformArea(aileron);
                    }
                }
            }

            float averageChordRatioFraction = singleSideAileronArea > 0f ? (weightedChordRatioSum / singleSideAileronArea) : 0f;
            float averageChordRatioPercentage = averageChordRatioFraction * 100f;

            EditorGUILayout.HelpBox($"Span Coverage: {totalSpanPercentage:F2}%\n" +
                $"Area Coverage: {totalAreaPercentage:F2}%\n" +
                $"Roll Moment Arm: {totalRollMomentArm:F2} m\n" +
                $"Average Chord Ratio: {averageChordRatioPercentage:F2}%\n" +
                $"Aileron Control Effectiveness Derivative: {ActiveData.AileronControlEffectivenessDerivative:F2}", MessageType.Info);
        }

        private void DisplayIndividualAileronInfo(int index)
        {
            AileronGeometryData aileron = ActiveData.controlGeometryData.aileronData[index];

            GUILayout.Label($"Aileron {index} Geometry");

            float planformArea = ActiveData.AileronPlanformArea(aileron);
            float aspectRatio = AeroMath.AspectRatio(ActiveData.AileronSpan(aileron), planformArea);
            float rollArm = estimatedFuselageRadius + ActiveData.AileronCentroid(aileron);

            EditorGUILayout.HelpBox($"Planform Area: {planformArea:F2} m²\n" +
                $"Aspect Ratio: {aspectRatio:F2}\n" +
                $"Roll Arm: {rollArm:F2} m", MessageType.Info);

            GUILayout.Label($"Aileron {index} Wing Relations");

            float aileronStartPos = ActiveData.AileronStartPos(aileron);
            float aileronSpan = ActiveData.AileronSpan(aileron);
            float aileronChord = ActiveData.AileronChord(aileron);

            float areaPercentage = planformArea / ActiveData.PlanformArea * 100f;
            float spanPercentage = aileronSpan / ActiveData.WingSpan * 100f;
            float localStartChordPercentage = aileronChord / (ActiveData.GetChordAtSpanPosition(aileronStartPos) + aileronChord) * 100f;
            float localEndChordPercentage = aileronChord / (ActiveData.GetChordAtSpanPosition(aileronStartPos + aileronSpan) + aileronChord) * 100f;
            float startPercentage = aileronStartPos / ActiveData.WingSpan * 100f;
            float endPercentage = (aileronStartPos + aileronSpan) / ActiveData.WingSpan * 100f;

            EditorGUILayout.HelpBox($"Aileron/Wing Area: {areaPercentage:F2}%\n" +
                $"Aileron/Wing Span: {spanPercentage:F2}%\n" +
                $"Aileron Span Range: {startPercentage:F2}% - {endPercentage:F2}%\n" +
                $"Local Start Chord Ratio: {localStartChordPercentage:F2}%\n" +
                $"Local End Chord Ratio: {localEndChordPercentage:F2}%\n", MessageType.Info);

            if (index < ActiveData.controlGeometryData.aileronData.Length - 1)
                GUILayout.Space(10);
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
        private AnimationCurve GenerateSegmentedAverageLiftCurve(AirfoilGeometry geometryData, float camberEffectivenessFactor, float oswaldEfficiency)
        {
            float mac = AeroMath.PlanformArea(geometryData.span, (geometryData.rootChord + geometryData.tipChord) / 2) / geometryData.span;

            return GenerateLiftCurve(
                geometryData.airfoilProfile.MaxCamberRatio,
                camberEffectivenessFactor,
                geometryData.airfoilProfile.MaxThicknessRatio,
                geometryData.span,
                mac,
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
            int maxCamberRatioWhole = (int)Units.ConvertNumber(maxCamberRatio, NumberType.Whole);
            int maxThicknessRatioWhole = (int)Units.ConvertNumber(maxThicknessRatio, NumberType.Whole);

            AnimationCurve curve = new();

            float curveSlope = AeroMath.LiftSlope(ActiveData.AspectRatio, AngleUnit.Degrees);
            float maxLiftCoefficient = AeroMath.MaxLiftCoefficient(maxCamberRatioWhole, maxThicknessRatioWhole);
            float zeroLiftAngle = AeroMath.ZeroLiftAngle(maxCamberRatio, camberEffectivenessFactor);
            float stallAngle = AeroMath.StallAngle(maxThicknessRatioWhole, maxCamberRatioWhole, maxLiftCoefficient, ActiveData.AspectRatio, oswaldEfficiency);

            // Ensure stall is actually ahead of zero lift
            if (stallAngle <= zeroLiftAngle) stallAngle = zeroLiftAngle + 15f;

            float linearLimitAngle = stallAngle - 5f;
            float postStallAngle = stallAngle + 8f;
            float postStallLiftCoefficient = AeroMath.PostStallLiftCoefficient(maxLiftCoefficient, maxThicknessRatio);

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

            Debug.Log($"Aspect Ratio: {ActiveData.AspectRatio}\n" +
                $"Curve Slope: {curveSlope}\n" +
                $"Max lift coefficient: {maxLiftCoefficient}\n" +
                $"Zero lift angle: {zeroLiftAngle}\n" +
                $"Stall Angle: {stallAngle}\n" +
                $"Post stall coefficient: {postStallLiftCoefficient}");

            return curve;
        }

        #endregion

        #region Mesh Generation

        private (int upper, int lower) GetMinimumResolution(AirfoilGeometry[] geoData)
        {
            int minUpper = int.MaxValue;
            int minLower = int.MaxValue;

            foreach (AirfoilGeometry geo in geoData)
            {
                if (geo.airfoilProfile == null || geo.airfoilProfile.upperSurface.Length == 0 || geo.airfoilProfile.lowerSurface.Length == 0) continue;

                minUpper = Mathf.Min(minUpper, geo.airfoilProfile.upperSurface.Length);
                minLower = Mathf.Min(minLower, geo.airfoilProfile.lowerSurface.Length);
            }

            return (minUpper, minLower);
        }

        /// <summary>
        /// Creates wing ribs along wing span based on geometry segments and vertices per meter. Ribs contain position, rotation, and index information.
        /// </summary>
        /// <param name="geoData">Geometry data for the whole wing</param>
        /// <param name="vertsPerMeter">Vertices to include per meter (determines how many ribs are generated)</param>
        /// <returns>Array of ribs to construct wing.</returns>
        private WingRib[] GenerateWingRibs(AirfoilGeometry[] geoData, int vertsPerMeter)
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
                AirfoilGeometry geo = geoData[g];
                int steps = Mathf.Max(1, Mathf.CeilToInt(geo.span * vertsPerMeter));

                Curves.GetSplinePoints(joints, g, out var p0, out var p1, out var p2, out var p3);
                Curves.GetSplinePoints(cumulativeTwist, g, out var r0, out var r1, out var r2, out var r3);
                Curves.GetSplinePoints(cumulativeDihedral, g, out var d0, out var d1, out var d2, out var d3);

                for (int i = 0; i < steps; i++)
                {
                    float t = i / (float)steps; // TODO: Evaluate effects of using non-linear spacing on fidelity of final 3D model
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
                        localSegmentPosition = t,
                        globalRibIndex = g
                    });
                }
            }

            // Final rib
            ribs.Add(new WingRib
            {
                pose = new Pose(joints[^1], Quaternion.Euler(-cumulativeDihedral[^1], 0, -cumulativeTwist[^1])),
                localSegmentPosition = 1f,
                globalRibIndex = geoData.Length - 1
            });

            return ribs.ToArray();
        }

        /// <summary>
        /// Generates a ring of vertices and normals for a given airfoil geometry with specific orientation.
        /// </summary>
        /// <param name="geo">Aircraft geometry data</param>
        /// <param name="pose">Ring pose (position & rotation)</param>
        /// <param name="segmentT">Ring position along wing segment</param>
        /// <param name="targetUpper">Target number of points for the upper surface</param>
        /// <param name="targetLower">Target number of points for the lower surface</param>
        /// <returns>Array of rings and normals (vector3).</returns>
        private (Vector3[] ring, Vector3[] normals) GenerateRingFromPose(AirfoilGeometry geo, Pose pose, float segmentT, int targetUpper, int targetLower)
        {
            Vector2[] upper = ResampleSurface(geo.airfoilProfile.upperSurface, targetUpper);
            Vector2[] lower = ResampleSurface(geo.airfoilProfile.lowerSurface, targetLower);

            int totalPoints = targetUpper + targetLower - 1; // Minus 1 since leading edge is shared by both arrays
            Vector3[] ring = new Vector3[totalPoints];
            Vector3[] ringNormals = new Vector3[totalPoints];

            // Easy way to make 2d airfoil points account for 3d transformation effects of dihedral and twist
            Matrix4x4 transformationMatrix = Matrix4x4.TRS(pose.position, pose.rotation, Vector3.one);
            float chord = Mathf.Lerp(geo.rootChord, geo.tipChord, segmentT);
            int nextIndex = 0;

            // Airfoil point * chord * transformationMatrix -> ring point
            ProcessSurface(upper, ring, ringNormals, ref nextIndex, transformationMatrix, chord, pose.rotation, false);
            ProcessSurface(lower, ring, ringNormals, ref nextIndex, transformationMatrix, chord, pose.rotation, true);

            return (ring, ringNormals);
        }

        /// <summary>
        /// Adjusts each point in ring array using wing chord and rib transformation matrix.
        /// </summary>
        /// <param name="surfaceCoords">Coordinates from airfoil profile.</param>
        /// <param name="ring">Ring (position) array to be populated.</param>
        /// <param name="normals">Normals array for the ring to be populated.</param>
        /// <param name="index">Tracks current progress along complete wing cross-section.</param>
        /// <param name="matrix">Transformation matrix created using the wing rib.</param>
        /// <param name="chord">Chord of the wing at current span.</param>
        /// <param name="rotation">Rib rotation (already in matrix but needed again to find normals).</param>
        /// <param name="skipFirst">Skips the first point in surface coords if true (to prevent repeating leading edge point).</param>
        private void ProcessSurface(Vector2[] surfaceCoords, Vector3[] ring, Vector3[] normals, ref int index, Matrix4x4 matrix, float chord, Quaternion rotation, bool skipFirst)
        {
            int loopStart = skipFirst ? 1 : 0;

            for (int i = loopStart; i < surfaceCoords.Length; i++)
            {
                // Scale up airfoil point by wing chord
                // -1f for only x to make sure x=0 is the leading edge of wing
                Vector3 localPt = new((surfaceCoords[i].x - 1f) * chord, surfaceCoords[i].y * chord, 0f);
                ring[index] = matrix.MultiplyPoint3x4(localPt); // Make each point account for wing twist and dihedral
                normals[index] = GetNormalFromSurface(i, surfaceCoords, rotation); // Calculate normals for each point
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

            // Get the slope between previous and next point as a vector
            Vector2 tangent2D = (surface[next] - surface[prev]).normalized;
            Vector3 tangent3D = ribRotation * new Vector2(tangent2D.x, tangent2D.y); // Multiply by rib rotation to account for dihedral and twist

            // Line perpendicular to 3D slope line pointing towards the current point (between prev and next) AKA normal
            Vector3 normal = Vector3.Cross(tangent3D, ribRotation * Vector3.forward).normalized;

            return normal;
        }

        private Mesh BuildMeshFromRings(List<Vector3[]> rings, List<Vector3[]> normals, bool closeStart, bool closeEnd)
        {
            if (rings == null || rings.Count < 2) return null;

            Mesh mesh = new();

            List<Vector3> verts = new();
            List<Vector3> norms = new();
            List<int> triangles = new();

            int pointsPerRing = rings[0].Length;

            // Add root and tip caps if requested

            if (closeStart)
                AddCapWithNormals(verts, norms, triangles, rings[0], Vector3.left, true);

            if (closeEnd)
                AddCapWithNormals(verts, norms, triangles, rings[^1], Vector3.right, false);

            // Prevents skin generation from overriding the caps later
            int skinStartOffset = verts.Count;

            for (int r = 0; r < rings.Count; r++)
            {
                verts.AddRange(rings[r]);
                norms.AddRange(normals[r]);
            }

            if (verts.Count > int.MaxValue)
            {
                Debug.LogError("Attempting to generate a mesh with too many vertices! Reduce resolution or add more subdivisions (how did we get here?).");
                return mesh;
            }

            else if (verts.Count > ushort.MaxValue)
            {
                Debug.LogWarning("Switched to 32 bit vertex index format! Consider reducing resolution or adding more subdivisions for better performance & stability.");
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }

            // Create triangles connecting rings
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

        #region Math

        // TODO: Docment ts
        private float GetAverageOswaldEfficiency()
        {
            float weightedOswaldEfficiency = 0f;

            foreach (AeroDefinition definition in currentDefinition)
                weightedOswaldEfficiency += definition.physics.oswaldEfficiency * definition.geometry.PlanformArea;

            weightedOswaldEfficiency /= (ActiveData.PlanformArea * 0.5f);
            return weightedOswaldEfficiency;
        }

        private float GetAverageParasiticDrag()
        {
            float weightedParasiticDrag = 0f;

            foreach (AeroDefinition definition in currentDefinition)
                weightedParasiticDrag += definition.physics.parasiticDragCoefficient * definition.geometry.PlanformArea;
            
            weightedParasiticDrag /= (ActiveData.PlanformArea * 0.5f);
            return weightedParasiticDrag;
        }

        #endregion
    }
}