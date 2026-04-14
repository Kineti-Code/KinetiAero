using Assets.Scripts.Data.Aircraft;
using Assets.Scripts.Types;
using System.Linq;
using UnityEditor;
using UnityEngine;

public class FuselageCreator : EditorWindow
{
    #region Initialization

    private string meshName = "NewFuselage";
    private FuselageGeometricData activeData;
    private int radialSegments = 24;

    private float bodyLiftSlope = 0.03f;
    private float parasiticDragCoefficient = 0.03f;
    private float sideslipDragCoefficient = 0.03f;
    private float criticalMachOffset;

    private MassFuelData massFuelData;

    private FuselageDimensions currentDimensions;

    private const string DEFAULT_MAT_PATH = "DefaultMaterial";

    [MenuItem("Tools/Aircraft Creator/Fuselage Creator")]
    private static void ShowWindow() => GetWindow<FuselageCreator>("Fuselage Creator");

    #endregion

    #region General

    private void OnGUI()
    {
        GUILayout.Label("Fuselage Data Source", EditorStyles.boldLabel);
        activeData = (FuselageGeometricData)EditorGUILayout.ObjectField("Ribs Asset", activeData, typeof(FuselageGeometricData), false);
        GUILayout.Space(30);

        GUILayout.Label("Parameters", EditorStyles.boldLabel);
        bodyLiftSlope = EditorGUILayout.FloatField("Body Lift Slope", bodyLiftSlope);
        parasiticDragCoefficient = Mathf.Clamp(EditorGUILayout.FloatField("Parasitic Drag Coefficient", parasiticDragCoefficient), 0, 1);
        sideslipDragCoefficient = Mathf.Clamp(EditorGUILayout.FloatField("Sideslip Drag Coefficient", sideslipDragCoefficient), 0, 1);
        criticalMachOffset = EditorGUILayout.FloatField("Critical Mach Offset", criticalMachOffset);

        GUILayout.Space(10);

        GUILayout.Label("Geometry", EditorStyles.boldLabel);

        if (activeData == null)
        {
            EditorGUILayout.HelpBox("Select a RibsData asset to generate a fuselage.", MessageType.Info);
            if (GUILayout.Button("Create New Ribs Asset")) CreateNewAsset();
            return;
        }

        else
        {
            currentDimensions = CalculateFuselageDimensions(activeData.ribs);
            EditorGUILayout.HelpBox(currentDimensions.ToString(), MessageType.Info);

            EditorGUILayout.Space();
            GUILayout.Label("Mass & Fuel", EditorStyles.boldLabel);
            massFuelData.zeroFuelMass = Mathf.Max(EditorGUILayout.FloatField("Zero Fuel Mass", massFuelData.zeroFuelMass), 0);
            EditorGUILayout.BeginHorizontal();
            massFuelData.fuelTankVolume = Mathf.Clamp(EditorGUILayout.FloatField("Fuel Tank Volume", massFuelData.fuelTankVolume), 0, currentDimensions.volumeData.volume);
            EditorGUILayout.HelpBox($"{massFuelData.fuelTankVolume / currentDimensions.volumeData.volume * 100:F2}%", MessageType.Info);
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.Space();
        GUILayout.Label("Generation Settings", EditorStyles.boldLabel);
        meshName = EditorGUILayout.TextField("Mesh Name", meshName);
        radialSegments = EditorGUILayout.IntSlider("Radial Segments", radialSegments, 3, 64);

        EditorGUILayout.HelpBox($"Active Asset: {activeData.name}\nRib Count: {activeData.ribs.Length}", MessageType.None);

        GUILayout.FlexibleSpace();

        GUI.backgroundColor = Color.green;
        if (GUILayout.Button("Generate and Save Mesh", GUILayout.Height(40)))
        {
            GenerateAndSave();
        }
        GUI.backgroundColor = Color.white;
    }

    private void CreateNewAsset()
    {
        FuselageGeometricData asset = ScriptableObject.CreateInstance<FuselageGeometricData>();
        asset.ribs = new Rib[] { new() { z = 0, scale = Vector2.one, shapeFactor = 2 } };

        string path = AssetDatabase.GenerateUniqueAssetPath("Assets/NewFuselageData.asset");
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        activeData = asset;
    }

    // Creates the mesh and saves gameobject in the scene
    private void GenerateAndSave()
    {
        Mesh generatedMesh = GenerateFuselage(activeData.ribs, radialSegments);
        if (generatedMesh == null) return;

        string absPath = EditorUtility.SaveFilePanel(
            "Save Fuselage Mesh",
            "Assets",
            meshName,
            "asset"
        );

        if (string.IsNullOrEmpty(absPath)) return;

        string relPath; ;
        if (absPath.StartsWith(Application.dataPath))
            relPath = "Assets" + absPath[Application.dataPath.Length..];
        else
        {
            EditorUtility.DisplayDialog("Invalid Path", "The mesh must be saved inside the project's Assets folder.", "OK");
            return;
        }

        AssetDatabase.CreateAsset(generatedMesh, relPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // Instantiate airfoil in Scene
        GameObject go = new(System.IO.Path.GetFileNameWithoutExtension(relPath));

        FuselageData fuselageData = new(
            currentDimensions,
            bodyLiftSlope,
            parasiticDragCoefficient,
            sideslipDragCoefficient,
            criticalMachOffset,
            massFuelData
        );

        go.AddFuselage(fuselageData);
        go.AddComponent<MeshFilter>().mesh = generatedMesh;
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.material = Resources.Load<Material>(DEFAULT_MAT_PATH);

        Selection.activeGameObject = go;

        Debug.Log($"Fuselage mesh saved successfully to: {relPath}");
    }

    #endregion

    #region Math

    /// <summary>
    /// Sorts ribs from greatest to least z-coordinate.
    /// </summary>
    /// <param name="unsortedRibs">Unsorted array of ribs.</param>
    /// <returns>Sorted rib array from greatest z-coord to least.</returns>
    private Rib[] SortRibArray(Rib[] unsortedRibs)
    {
        return unsortedRibs.OrderBy(r => r.z).ToArray();
    }

    private Mesh GenerateFuselage(Rib[] ribArray, int radialSegments)
    {
        Rib[] sortedRibs = SortRibArray(ribArray);
        int physicalRibCount = sortedRibs.Length;

        int totalSlices = 0;
        for (int i = 0; i < physicalRibCount - 1; i++)
            totalSlices += sortedRibs[i].segmentsPerRib;
        totalSlices += 1; // Accounts for tail slice

        Mesh mesh = new();
        Vector3[] vertices = new Vector3[totalSlices * radialSegments + 2];
        Vector2[] uvs = new Vector2[vertices.Length];
        int[] triangles = new int[(totalSlices - 1) * radialSegments * 6 + (2 * radialSegments * 3)];

        int noseCenterIdx = vertices.Length - 2;
        int tailCenterIdx = vertices.Length - 1;

        vertices[noseCenterIdx] = new Vector3(sortedRibs[0].offset.x, sortedRibs[0].offset.y, sortedRibs[0].z);
        vertices[tailCenterIdx] = new Vector3(sortedRibs[physicalRibCount - 1].offset.x, sortedRibs[physicalRibCount - 1].offset.y, sortedRibs[physicalRibCount - 1].z);
        uvs[noseCenterIdx] = new Vector2(0.5f, 1f);
        uvs[tailCenterIdx] = new Vector2(0.5f, 0f);

        int triPtr = 0;
        int sliceCount = 0;

        for (int r = 0; r < physicalRibCount - 1; r++)
        {
            int segmentsInGap = sortedRibs[r].segmentsPerRib;

            for (int step = 0; step < segmentsInGap; step++)
            {
                float t = (float)step / segmentsInGap;
                ProcessSlice(vertices, uvs, triangles, ref triPtr, sliceCount, totalSlices, r, t, sortedRibs, radialSegments);
                sliceCount++;
            }
        }

        ProcessSlice(vertices, uvs, triangles, ref triPtr, sliceCount, totalSlices, physicalRibCount - 2, 1.0f, sortedRibs, radialSegments);

        for (int s = 0; s < radialSegments; s++)
        {
            triangles[triPtr++] = noseCenterIdx;
            triangles[triPtr++] = (s + 1) % radialSegments;
            triangles[triPtr++] = s;
        }

        int lastRibStart = (totalSlices - 1) * radialSegments;
        for (int s = 0; s < radialSegments; s++)
        {
            triangles[triPtr++] = tailCenterIdx;
            triangles[triPtr++] = lastRibStart + s;
            triangles[triPtr++] = lastRibStart + (s + 1) % radialSegments;
        }

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.uv = uvs;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Generates the geometry for a single fuselage ring.
    /// </summary>
    /// <param name="vertices">Array storing all vertex positions.</param>
    /// <param name="uvs">Stores texture coordinates.</param>
    /// <param name="triangles">Stores the order of vertices to form the faces of each mesh.</param>
    /// <param name="triPtr">Reference to current index of triangles array to keep track of where this method stops writing.</param>
    /// <param name="sliceIdx">Index of current slice being processed.</param>
    /// <param name="totalSlices">Total number of slices in the mesh, mainly for UV mapping.</param>
    /// <param name="r">Current rib being worked with.</param>
    /// <param name="t">Current slice divided by total segments in the gap being filled (for interpolation).</param>
    /// <param name="sortedRibs">Array of ribs sorted from greatest to least z-value (back to front).</param>
    /// <param name="radialSegments">How many vertices each cross-section is made of.</param>
    private void ProcessSlice(Vector3[] vertices, Vector2[] uvs, int[] triangles, ref int triPtr, int sliceIdx, int totalSlices, int r, float t, Rib[] sortedRibs, int radialSegments)
    {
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

            int vIdx = sliceIdx * radialSegments + s;
            vertices[vIdx] = new Vector3(x + crossSection.currentOffset.x, y + crossSection.currentOffset.y, crossSection.currentZ);
            uvs[vIdx] = new Vector2(s / (float)radialSegments, sliceIdx / (float)(totalSlices - 1));

            if (sliceIdx < totalSlices - 1)
            {
                int curr = sliceIdx * radialSegments + s;
                int next = (sliceIdx + 1) * radialSegments + s;
                int above = sliceIdx * radialSegments + (s + 1) % radialSegments;
                int aboveNext = (sliceIdx + 1) * radialSegments + (s + 1) % radialSegments;

                triangles[triPtr++] = curr;
                triangles[triPtr++] = above;
                triangles[triPtr++] = next;
                triangles[triPtr++] = next;
                triangles[triPtr++] = above;
                triangles[triPtr++] = aboveNext;
            }
        }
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
            case InterpolationType.Linear:
                currentOffset = Vector3.Lerp(sortedRibs[r].offset, sortedRibs[r + 1].offset, t);
                currentScale = Vector2.Lerp(sortedRibs[r].scale, sortedRibs[r + 1].scale, t);
                currentZ = Mathf.Lerp(sortedRibs[r].z, sortedRibs[r + 1].z, t);
                currentShapeFactor = Mathf.Lerp(sortedRibs[r].shapeFactor, sortedRibs[r + 1].shapeFactor, t);
                break;

            case InterpolationType.Bezier:
                Vector3 cOffset = (sortedRibs[r].offset + sortedRibs[r + 1].offset) / 2f;
                Vector2 cScale = (sortedRibs[r].scale + sortedRibs[r + 1].scale) * sortedRibs[r].bezierControlScale;
                currentOffset = Curves.CalculateBezier(sortedRibs[r].offset, cOffset, sortedRibs[r + 1].offset, t);
                currentScale = Curves.CalculateBezier(sortedRibs[r].scale, cScale, sortedRibs[r + 1].scale, t);
                currentZ = Mathf.Lerp(sortedRibs[r].z, sortedRibs[r + 1].z, t);
                currentShapeFactor = Mathf.Lerp(sortedRibs[r].shapeFactor, sortedRibs[r + 1].shapeFactor, t);
                break;

            case InterpolationType.CatmullRom:
                Rib p0 = sortedRibs[Mathf.Max(r - 1, 0)];
                Rib p1 = sortedRibs[r];
                Rib p2 = sortedRibs[r + 1];
                Rib p3 = sortedRibs[Mathf.Min(r + 2, sortedRibs.Length - 1)];
                currentOffset = Curves.GetCatmullRom(p0.offset, p1.offset, p2.offset, p3.offset, t);
                currentScale = Curves.GetCatmullRom(p0.scale, p1.scale, p2.scale, p3.scale, t);
                currentZ = Curves.GetCatmullRom(p0.z, p1.z, p2.z, p3.z, t);
                currentShapeFactor = Curves.GetCatmullRom(p0.shapeFactor, p1.shapeFactor, p2.shapeFactor, p3.shapeFactor, t);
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
