using Assets.Scripts.Aircraft.Aerodynamics.Fuselage;
using Assets.Scripts.Aircraft.Types.Static;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public class FuselageCreator : EditorWindow
{
    #region Initialization

    private string meshName = "NewFuselage";
    private RibsData activeData;
    private int radialSegments = 24;

    private float bodyLiftSlope = 0.03f;
    private float parasiticDragCoefficient = 0.77f;
    private float sideslipDragCoefficient = 0.77f;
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
        activeData = (RibsData)EditorGUILayout.ObjectField("Ribs Asset", activeData, typeof(RibsData), false);
        GUILayout.Space(30);

        GUILayout.Label("Parameters", EditorStyles.boldLabel);
        bodyLiftSlope = EditorGUILayout.FloatField("Body Lift Slope", bodyLiftSlope);
        parasiticDragCoefficient = Mathf.Clamp(EditorGUILayout.FloatField("Parasitic Drag Coefficient", parasiticDragCoefficient), 0, 1);
        sideslipDragCoefficient = Mathf.Clamp(EditorGUILayout.FloatField("Sideslip Drag Coefficient", sideslipDragCoefficient), 0, 1);
        criticalMachOffset = EditorGUILayout.FloatField("Critical Mach Offset", criticalMachOffset);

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
        RibsData asset = ScriptableObject.CreateInstance<RibsData>();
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

        string relPath = absPath;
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

    private Mesh GenerateFuselage(Rib[] ribArray, int radialSegments)
    {
        // Sort ribs first
        Rib[] sortedRibs = SortRibArray(ribArray);

        Mesh mesh = new();
        int numRibs = sortedRibs.Length;

        Vector3[] vertices = new Vector3[numRibs * radialSegments + 2];
        int[] triangles = new int[(numRibs - 1) * radialSegments * 6 + (2 * radialSegments * 3)]; // Multiply by 6 because each quad is made of 2 triangles, and each triangle has 3 vertices. Quads are needed to connect ribs together

        int noseCenterIdx = vertices.Length - 2;
        int tailCenterIdx = vertices.Length - 1;

        vertices[noseCenterIdx] = new Vector3(sortedRibs[0].offset.x, sortedRibs[0].offset.y, sortedRibs[0].z);
        vertices[tailCenterIdx] = new Vector3(sortedRibs[numRibs - 1].offset.x, sortedRibs[numRibs - 1].offset.y, sortedRibs[numRibs - 1].z);

        int triPtr = 0; // ???

        for (int r = 0; r < numRibs; r++)
        {
            for (int s = 0; s < radialSegments; s++)
            {
                float angle = (s / (float)radialSegments) * Mathf.PI * 2; // Gets an angle in a circle (0-2pi) based on the segment index and total amount of segments

                // Ellipse math
                float cosAngle = Mathf.Cos(angle);
                float sinAngle = Mathf.Sin(angle);

                float x = Mathf.Sign(cosAngle) * Mathf.Pow(Mathf.Abs(cosAngle), 2f / sortedRibs[r].shapeFactor) * sortedRibs[r].scale.x;
                float y = Mathf.Sign(sinAngle) * Mathf.Pow(Mathf.Abs(sinAngle), 2f / sortedRibs[r].shapeFactor) * sortedRibs[r].scale.y;

                vertices[r * radialSegments + s] = new Vector3(x + sortedRibs[r].offset.x, y + sortedRibs[r].offset.y, sortedRibs[r].z);

                // All triangles except for last rib
                if (r == numRibs - 1) continue;

                int curr = r * radialSegments + s;
                int next = r * radialSegments + (s + 1) % radialSegments;
                int above = (r + 1) * radialSegments + s;
                int aboveNext = (r + 1) * radialSegments + (s + 1) % radialSegments;

                triangles[triPtr++] = curr;
                triangles[triPtr++] = above;
                triangles[triPtr++] = next;
                triangles[triPtr++] = next;
                triangles[triPtr++] = above;
                triangles[triPtr++] = aboveNext;
            }
        }

        for (int s = 0; s < radialSegments; s++)
        {
            triangles[triPtr++] = noseCenterIdx;
            triangles[triPtr++] = (s + 1) % radialSegments;
            triangles[triPtr++] = s;
        }

        int lastRibStart = (numRibs - 1) * radialSegments;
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
