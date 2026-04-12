using Assets.Scripts.Data.Aircraft;
using Assets.Scripts.Types.Static;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// How the wing segments are put together.
/// </summary>
public enum InterpolationType
{
    Linear,
    Bezier,
    Spline
}

public class FuselageCreator : EditorWindow
{
    #region Initialization

    private string meshName = "NewFuselage";
    private FuselageGeometricData activeData;
    private InterpolationType interpolationType = InterpolationType.Linear;
    private int radialSegments = 24;
    private int segmentsPerRib = 1;

    private float bodyLiftSlope = 0.03f;
    private float parasiticDragCoefficient = 0.03f;
    private float sideslipDragCoefficient = 0.03f;
    private float criticalMachOffset;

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

        segmentsPerRib = Mathf.Max(EditorGUILayout.IntField("Segments Per Rib", segmentsPerRib), 1);
        interpolationType = (InterpolationType)EditorGUILayout.EnumPopup("Interpolation Type", interpolationType);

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
        Mesh generatedMesh = GenerateFuselage(activeData.ribs, radialSegments, segmentsPerRib, interpolationType);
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
            criticalMachOffset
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

    private Mesh GenerateFuselage(Rib[] ribArray, int radialSegments, int segmentsPerRib, InterpolationType interpolation)
    {
        // Sort ribs first
        Rib[] sortedRibs = SortRibArray(ribArray);
        int physicalRibCount = sortedRibs.Length;
        int totalSlices = ((physicalRibCount - 1) * segmentsPerRib) + 1; // Calculate total vertical slices

        Mesh mesh = new();
        Vector3[] vertices = new Vector3[totalSlices * radialSegments + 2];
        int[] triangles = new int[(totalSlices - 1) * radialSegments * 6 + (2 * radialSegments * 3)];

        int noseCenterIdx = vertices.Length - 2;
        int tailCenterIdx = vertices.Length - 1;

        vertices[noseCenterIdx] = new Vector3(sortedRibs[0].offset.x, sortedRibs[0].offset.y, sortedRibs[0].z);
        vertices[tailCenterIdx] = new Vector3(sortedRibs[physicalRibCount - 1].offset.x, sortedRibs[physicalRibCount - 1].offset.y, sortedRibs[physicalRibCount - 1].z);

        int triPtr = 0;

        for (int slice = 0; slice < totalSlices; slice++)
        {
            // Calculate which rib gap we are in and our progress (t) through it
            int ribIndex = Mathf.Clamp(slice / segmentsPerRib, 0, physicalRibCount - 2);
            float t = (float)(slice % segmentsPerRib) / segmentsPerRib;

            // At the absolute last slice, t should be 1 of the last gap
            if (slice == totalSlices - 1)
            {
                ribIndex = physicalRibCount - 2;
                t = 1.0f;
            }

            // Interpolate Rib Data
            Vector3 currentOffset = Vector3.zero;
            Vector2 currentScale = Vector3.zero;
            float currentZ = 0f;
            float currentShapeFactor = 0f;

            switch (interpolation)
            {
                case InterpolationType.Linear:
                    currentOffset = Vector3.Lerp(sortedRibs[ribIndex].offset, sortedRibs[ribIndex + 1].offset, t);
                    currentScale = Vector2.Lerp(sortedRibs[ribIndex].scale, sortedRibs[ribIndex + 1].scale, t);
                    currentZ = Mathf.Lerp(sortedRibs[ribIndex].z, sortedRibs[ribIndex + 1].z, t);
                    currentShapeFactor = Mathf.Lerp(sortedRibs[ribIndex].shapeFactor, sortedRibs[ribIndex + 1].shapeFactor, t);
                    break;

                case InterpolationType.Bezier:
                    Vector3 controlOffset = (sortedRibs[ribIndex].offset + sortedRibs[ribIndex + 1].offset) / 2f;
                    Vector2 controlScale = (sortedRibs[ribIndex].scale + sortedRibs[ribIndex + 1].scale) * 1.2f; // Slight bulge

                    currentOffset = Curves.CalculateBezier(sortedRibs[ribIndex].offset, controlOffset, sortedRibs[ribIndex + 1].offset, t);
                    currentScale = Curves.CalculateBezier(sortedRibs[ribIndex].scale, controlScale, sortedRibs[ribIndex + 1].scale, t);
                    currentZ = Mathf.Lerp(sortedRibs[ribIndex].z, sortedRibs[ribIndex + 1].z, t);
                    currentShapeFactor = Mathf.Lerp(sortedRibs[ribIndex].shapeFactor, sortedRibs[ribIndex + 1].shapeFactor, t);
                    break;

                case InterpolationType.Spline:
                    // Determine the 4 points needed for the spline
                    Rib p0 = sortedRibs[Mathf.Max(ribIndex - 1, 0)];
                    Rib p1 = sortedRibs[ribIndex];
                    Rib p2 = sortedRibs[ribIndex + 1];
                    Rib p3 = sortedRibs[Mathf.Min(ribIndex + 2, physicalRibCount - 1)];

                    currentOffset = Curves.GetCatmullRom(p0.offset, p1.offset, p2.offset, p3.offset, t);
                    currentScale = Curves.GetCatmullRom(p0.scale, p1.scale, p2.scale, p3.scale, t);
                    currentZ = Curves.GetCatmullRom(p0.z, p1.z, p2.z, p3.z, t);
                    currentShapeFactor = Curves.GetCatmullRom(p0.shapeFactor, p1.shapeFactor, p2.shapeFactor, p3.shapeFactor, t);
                    break;
            }

            // Generate Radial Vertices
            for (int s = 0; s < radialSegments; s++)
            {
                float angle = (s / (float)radialSegments) * Mathf.PI * 2;
                float cosAngle = Mathf.Cos(angle);
                float sinAngle = Mathf.Sin(angle);

                float x = Mathf.Sign(cosAngle) * Mathf.Pow(Mathf.Abs(cosAngle), 2f / currentShapeFactor) * currentScale.x;
                float y = Mathf.Sign(sinAngle) * Mathf.Pow(Mathf.Abs(sinAngle), 2f / currentShapeFactor) * currentScale.y;

                vertices[slice * radialSegments + s] = new Vector3(x + currentOffset.x, y + currentOffset.y, currentZ);

                // Connect triangles to the next slice
                if (slice < totalSlices - 1)
                {
                    int curr = slice * radialSegments + s;
                    int next = slice * radialSegments + (s + 1) % radialSegments;
                    int above = (slice + 1) * radialSegments + s;
                    int aboveNext = (slice + 1) * radialSegments + (s + 1) % radialSegments;

                    triangles[triPtr++] = curr;
                    triangles[triPtr++] = above;
                    triangles[triPtr++] = next;
                    triangles[triPtr++] = next;
                    triangles[triPtr++] = above;
                    triangles[triPtr++] = aboveNext;
                }
            }
        }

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
        mesh.RecalculateNormals(); // Fixes lighting problems
        mesh.RecalculateBounds(); // Makes sure bounding box is correct for physics & collisions and stuff
        return mesh;
    }

    private FuselageDimensions CalculateFuselageDimensions(Rib[] ribArray)
    {
        if (ribArray == null || ribArray.Length < 2) return default;

        // Sort ribs first
        var sortedRibs = SortRibArray(ribArray);

        float maxFrontal = 0f;
        float totalSide = 0f;

        for (int i = 0; i < sortedRibs.Length; i++)
        {
            // Finding frontal area by checking area of each rib to see which is largest

            float ribArea = Mathf.PI * sortedRibs[i].scale.x * sortedRibs[i].scale.y;

            float shapeCorrection = Mathf.Lerp(0.8f, 1.25f, (sortedRibs[i].shapeFactor - 1) / 4f);
            float correctedArea = ribArea * shapeCorrection;

            if (correctedArea > maxFrontal) maxFrontal = correctedArea;
            
            // Finding side area by summing area between each rib

            if (i < sortedRibs.Length - 1)
            {
                float avgHeight = (sortedRibs[i].scale.y + sortedRibs[i + 1].scale.y);
                float distance = Mathf.Abs(sortedRibs[i + 1].z - sortedRibs[i].z);
                totalSide += avgHeight * distance;
            }
        }


        float length = sortedRibs[^1].z - sortedRibs[0].z;
        float equivDiameter = 2f * Mathf.Sqrt(maxFrontal / Mathf.PI);

        return new FuselageDimensions
        {
            frontalArea = maxFrontal,
            sideArea = totalSide,
            length = length,
            equivDiameter = equivDiameter
        };
    }

    #endregion
}
