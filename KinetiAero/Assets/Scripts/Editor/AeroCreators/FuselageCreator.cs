using Assets.Scripts.Data.Aircraft.GeometricData;
using Assets.Scripts.Editor.AeroCreators;
using Assets.Scripts.Mathematics;
using Assets.Scripts.Types;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Assets.Scripts.Editor.AeroCreators
{
    public class FuselageCreator : AeroObjectCreator<FuselageGeometricData>
    {
        #region Settings & State

        private int radialSegments = 24;
        private float bodyLiftSlope = 0.03f;
        private float parasiticDragCoefficient = 0.03f;
        private float sideslipDragCoefficient = 0.03f;
        private float criticalMachOffset;

        private FuselageDimensions currentDimensions;

        [MenuItem("Tools/Aircraft Creator/Fuselage Creator")]
        private static void ShowWindow() => GetWindow<FuselageCreator>("Fuselage Creator");

        #endregion

        #region Base Class Overrides

        protected override string GetDefaultFileName() => "NewFuselage";

        protected override FuselageGeometricData CreateInitialData()
        {
            FuselageGeometricData asset = CreateInstance<FuselageGeometricData>();
            massFuelData = new MassFuelData(); // Ensure this is initialized
            return asset;
        }

        protected override float GetCurrentVolume() => currentDimensions.volumeData.volume;

        protected override void DrawGeometrySettings()
        {
            // 1. Aerodynamic Parameters
            GUILayout.Label("Parameters", EditorStyles.boldLabel);
            bodyLiftSlope = EditorGUILayout.FloatField("Body Lift Slope", bodyLiftSlope);
            parasiticDragCoefficient = Mathf.Clamp(EditorGUILayout.FloatField("Parasitic Drag Coefficient", parasiticDragCoefficient), 0, 1);
            sideslipDragCoefficient = Mathf.Clamp(EditorGUILayout.FloatField("Sideslip Drag Coefficient", sideslipDragCoefficient), 0, 1);
            criticalMachOffset = EditorGUILayout.FloatField("Critical Mach Offset", criticalMachOffset);

            GUILayout.Space(10);

            // 2. Geometry Calculation & Debug
            currentDimensions = CalculateFuselageDimensions(ActiveData.ribs);
            EditorGUILayout.HelpBox(currentDimensions.ToString(), MessageType.Info);

            EditorGUILayout.HelpBox($"Active Asset: {ActiveData.name}\nRib Count: {ActiveData.ribs.Length}", MessageType.None);
        }

        public override void DrawGenerationSettings()
        {
            base.DrawGenerationSettings();
            radialSegments = EditorGUILayout.IntSlider("Radial Segments", radialSegments, 3, 64);
        }

        protected override GameObject GenerateAeroObject(FuselageGeometricData data)
        {
            Mesh fuselageMesh = GenerateFuselage(data.ribs, radialSegments);
            SaveMeshAsset(fuselageMesh);

            FuselageData fuselageData = new(
                currentDimensions,
                bodyLiftSlope,
                parasiticDragCoefficient,
                sideslipDragCoefficient,
                criticalMachOffset,
                massFuelData
            );

            GameObject fuselageObj = new();
            fuselageObj.AddAeroMesh(fuselageMesh);
            fuselageObj.AddFuselage(fuselageData);

            return fuselageObj;
        }

        #endregion

        #region Mesh Generation

        /// <summary>
        /// Sorts ribs from greatest to least z-coordinate.
        /// </summary>
        /// <param name="unsortedRibs">Unsorted array of ribs.</param>
        /// <returns>Sorted rib array from greatest z-coord to least.</returns>
        private Rib[] SortRibArray(Rib[] unsortedRibs)
        {
            return unsortedRibs.OrderBy(r => r.z).ToArray();
        }

        /// <summary>
        /// Creates fuselage mesh using array of ribs and resolution parameter
        /// </summary>
        /// <param name="ribArray">Array of user defined ribs</param>
        /// <param name="radialSegments">Number of points to generate per ring</param>
        /// <returns>Generated fuselage mesh</returns>
        private Mesh GenerateFuselage(Rib[] ribArray, int radialSegments)
        {
            Rib[] sortedRibs = SortRibArray(ribArray); // Ribs are attached to mesh in the order they are generated
            int physicalRibCount = sortedRibs.Length;

            int totalSlices = 0;
            for (int i = 0; i < physicalRibCount - 1; i++)
                totalSlices += sortedRibs[i].segmentsPerRib;
            totalSlices += 1; // Accounts for tail slice

            Mesh mesh = new();
            List<Vector3> vertices = new();
            List<Vector3> normals = new();
            List<int> triangles = new();

            Vector3[][] allRings = new Vector3[totalSlices][];
            int sliceCount = 0;

            for (int r = 0; r < physicalRibCount - 1; r++)
            {
                int segmentsInGap = sortedRibs[r].segmentsPerRib;

                for (int step = 0; step < segmentsInGap; step++)
                    allRings[sliceCount++] = GenerateSliceVertices(r, (float)step / segmentsInGap, sortedRibs, radialSegments);
            }
            allRings[totalSlices - 1] = GenerateSliceVertices(physicalRibCount - 2, 1.0f, sortedRibs, radialSegments);

            AddCapWithNormals(vertices, normals, triangles, allRings[0], Vector3.forward, true); // Add cap at the fuselage nose

            int skinStartOffset = vertices.Count;
            for (int i = 0; i < totalSlices; i++)
            {
                vertices.AddRange(allRings[i]);
                foreach (var p in allRings[i]) normals.Add(Vector3.zero); // Dummy data to keep length same as vertices
            }

            for (int i = 0; i < totalSlices - 1; i++)
            {
                int currentRingStart = skinStartOffset + (i * radialSegments);
                int nextRingStart = skinStartOffset + ((i + 1) * radialSegments);
                StitchRings(triangles, currentRingStart, nextRingStart, radialSegments, StitchDirection.CounterClockwise); 
            }

            AddCapWithNormals(vertices, normals, triangles, allRings[totalSlices - 1], Vector3.back, false); // Cap the tail of the fuselage

            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Generates and returns the vertices for a single fuselage ring.
        /// </summary>
        /// <param name="r">Current rib being worked with.</param>
        /// <param name="t">Current slice divided by total segments in the gap being filled (for interpolation).</param>
        /// <param name="sortedRibs">Array of ribs sorted from greatest to least z-value (back to front).</param>
        /// <param name="radialSegments">How many vertices each cross-section is made of.</param>
        private Vector3[] GenerateSliceVertices(int r, float t, Rib[] sortedRibs, int radialSegments)
        {
            Vector3[] ring = new Vector3[radialSegments];
            FuselageCrossSection crossSection = CalculateCrossSection(sortedRibs, r, t);

            // Vertex Generation
            for (int s = 0; s < radialSegments; s++)
            {
                float angle = (s / (float)radialSegments) * Mathf.PI * 2;
                float cosAngle = Mathf.Cos(angle);
                float sinAngle = Mathf.Sin(angle);

                float exponent = 2f / Mathf.Max(crossSection.currentShapeFactor, 0.1f);
                float x = Mathf.Sign(cosAngle) * Mathf.Pow(Mathf.Abs(cosAngle), exponent) * crossSection.currentRadius.x;
                float y = Mathf.Sign(sinAngle) * Mathf.Pow(Mathf.Abs(sinAngle), exponent) * crossSection.currentRadius.y;

                ring[s] = new Vector3(x + crossSection.currentOffset.x, y + crossSection.currentOffset.y, crossSection.currentZ);
            }

            return ring;
        }

        /// <summary>
        /// Determines the cross-section data of the fuselage at a point based on interpolation type of the last rib.
        /// </summary>
        /// <param name="sortedRibs">Array of sorted ribs from greatest to lowest z-value.</param>
        /// <param name="r">Interpolation variable representing current rib.</param>
        /// <param name="t">Interpolation variable representing where this cross-section is in the gap between two ribs.</param>
        /// <returns>Cross-sectional data at a point.</returns>
        private FuselageCrossSection CalculateCrossSection(Rib[] sortedRibs, int r, float t)
        {
            Vector3 currentOffset = Vector3.zero;
            Vector2 currentScale = Vector2.zero;
            float currentZ = 0;
            float currentShapeFactor = 0;

            switch (sortedRibs[r].interpolation)
            {
                case FuselageInterpolationType.Linear:
                    currentOffset = Vector3.Lerp(sortedRibs[r].offset, sortedRibs[r + 1].offset, t);
                    currentScale = Vector2.Lerp(sortedRibs[r].scale, sortedRibs[r + 1].scale, t);
                    currentZ = Mathf.Lerp(sortedRibs[r].z, sortedRibs[r + 1].z, t);
                    currentShapeFactor = Mathf.Lerp(sortedRibs[r].shapeFactor, sortedRibs[r + 1].shapeFactor, t);
                    break;

                case FuselageInterpolationType.Bezier:
                    Vector3 cOffset = (sortedRibs[r].offset + sortedRibs[r + 1].offset) / 2f;
                    Vector2 cScale = (sortedRibs[r].scale + sortedRibs[r + 1].scale) * sortedRibs[r].bezierControlScale;
                    currentOffset = Curves.Bezier(sortedRibs[r].offset, cOffset, sortedRibs[r + 1].offset, t);
                    currentScale = Curves.Bezier(sortedRibs[r].scale, cScale, sortedRibs[r + 1].scale, t);
                    currentZ = Mathf.Lerp(sortedRibs[r].z, sortedRibs[r + 1].z, t);
                    currentShapeFactor = Mathf.Lerp(sortedRibs[r].shapeFactor, sortedRibs[r + 1].shapeFactor, t);
                    break;

                case FuselageInterpolationType.CatmullRom:
                    Vector2[] allOffsets = sortedRibs.Select(r => r.offset).ToArray();
                    Vector2[] allScales = sortedRibs.Select(r => r.scale).ToArray();
                    float[] allZ = sortedRibs.Select(r => r.z).ToArray();
                    float[] allShapeFactors = sortedRibs.Select(r => r.shapeFactor).ToArray();

                    Curves.GetSplinePoints(allOffsets, r, out Vector2 o0, out Vector2 o1, out Vector2 o2, out Vector2 o3);
                    Curves.GetSplinePoints(allScales, r, out Vector2 s0, out Vector2 s1, out Vector2 s2, out Vector2 s3);
                    Curves.GetSplinePoints(allZ, r, out float z0, out float z1, out float z2, out float z3);
                    Curves.GetSplinePoints(allShapeFactors, r, out float sh0, out float sh1, out float sh2, out float sh3);

                    currentOffset = Curves.CatmullRom(o0, o1, o2, o3, t);
                    currentScale = Curves.CatmullRom(s0, s1, s2, s3, t);
                    currentZ = Curves.CatmullRom(z0, z1, z2, z3, t);
                    currentShapeFactor = Curves.CatmullRom(sh0, sh1, sh2, sh3, t);
                    break;
            }

            return new FuselageCrossSection
            {
                currentRadius = currentScale / 2,
                currentOffset = currentOffset,
                currentZ = currentZ,
                currentShapeFactor = currentShapeFactor
            };
        }

        /// <summary>
        /// Calculates fuselage dimensions using rib data.
        /// </summary>
        /// <param name="ribArray">Unsorted array of fuselage ribs (cross-sections).</param>
        /// <returns>Dimensions for the fuselage useful for flight simulation.</returns>
        private FuselageDimensions CalculateFuselageDimensions(Rib[] ribArray)
        {
            if (ribArray == null || ribArray.Length < 2) return default;

            Rib[] sortedRibs = SortRibArray(ribArray);
            int physicalRibCount = sortedRibs.Length;

            float maxFrontalArea = 0f;
            float totalSideArea = 0f;
            float totalVolume = 0f;

            FuselageCrossSection previousSection = CalculateCrossSection(sortedRibs, 0, 0f);

            float prevShapeCorr = Mathf.Lerp(0.8f, 1.25f, (previousSection.currentShapeFactor - 1) / 4f);
            float previousArea = Mathf.PI * previousSection.currentRadius.x * previousSection.currentRadius.y * prevShapeCorr;

            for (int r = 0; r < physicalRibCount - 1; r++)
            {
                int segments = sortedRibs[r].segmentsPerRib;

                for (int step = 1; step <= segments; step++)
                {
                    float t = (float)step / segments;
                    FuselageCrossSection currentSection = CalculateCrossSection(sortedRibs, r, t);

                    float shapeCorrection = Mathf.Lerp(0.8f, 1.25f, (currentSection.currentShapeFactor - 1) / 4f);
                    float currentArea = Mathf.PI * currentSection.currentRadius.x * currentSection.currentRadius.y * shapeCorrection;

                    if (currentArea > maxFrontalArea) maxFrontalArea = currentArea;

                    // Integrating length with respect to height (trapezoidal approximation)
                    float sliceDistance = Mathf.Abs(currentSection.currentZ - previousSection.currentZ);
                    float avgHeight = (currentSection.currentRadius.y + previousSection.currentRadius.y);

                    // Integrate area to get volume
                    float avgArea = (currentArea + previousArea) / 2f;
                    totalVolume += avgArea * sliceDistance;

                    totalSideArea += avgHeight * sliceDistance;

                    previousSection = currentSection;
                    previousArea = currentArea;
                }
            }

            float totalLength = Mathf.Abs(sortedRibs[physicalRibCount - 1].z - sortedRibs[0].z);

            float equivDiameter = 2f * Mathf.Sqrt(maxFrontalArea / Mathf.PI);

            return new FuselageDimensions
            {
                frontalArea = maxFrontalArea,
                sideArea = totalSideArea,
                length = totalLength,
                equivDiameter = equivDiameter,
                volumeData = new VolumeData(totalVolume)
            };
        }

        #endregion
    }
}
