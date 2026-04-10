using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Assets.Scripts.Aircraft.Aerodynamics.Fuselage;

public class FuselageCreator : EditorWindow
{
    private RibsData activeData;

    private int radialSegments = 24;
    private string meshName = "NewFuselage";
    private const string DEFAULT_MAT_PATH = "DefaultMaterial";

    [MenuItem("Tools/Aircraft Creator/Fuselage Creator")]
    public static void ShowWindow() => GetWindow<FuselageCreator>("Fuselage Creator");

    private void OnGUI()
    {
        GUILayout.Label("Fuselage Data Source", EditorStyles.boldLabel);
        activeData = (RibsData)EditorGUILayout.ObjectField("Ribs Asset", activeData, typeof(RibsData), false);

        if (activeData == null)
        {
            EditorGUILayout.HelpBox("Select a RibsData asset to generate a fuselage.", MessageType.Info);
            if (GUILayout.Button("Create New Ribs Asset")) CreateNewAsset();
            return;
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

    public Mesh GenerateFuselage(Rib[] ribArray, int radialSegments)
    {
        Mesh mesh = new();
        int numRibs = ribArray.Length;

        Vector3[] vertices = new Vector3[numRibs * radialSegments + 2];
        int[] triangles = new int[(numRibs - 1) * radialSegments * 6 + (2 * radialSegments * 3)]; // Multiply by 6 because each quad is made of 2 triangles, and each triangle has 3 vertices. Quads are needed to connect ribs together

        int noseCenterIdx = vertices.Length - 2;
        int tailCenterIdx = vertices.Length - 1;

        vertices[noseCenterIdx] = new Vector3(ribArray[0].offset.x, ribArray[0].offset.y, ribArray[0].z);
        vertices[tailCenterIdx] = new Vector3(ribArray[numRibs - 1].offset.x, ribArray[numRibs - 1].offset.y, ribArray[numRibs - 1].z);

        int triPtr = 0; // ???

        for (int r = 0; r < numRibs; r++)
        {
            for (int s = 0; s < radialSegments; s++)
            {
                float angle = (s / (float)radialSegments) * Mathf.PI * 2; // Gets an angle in a circle (0-2pi) based on the segment index and total amount of segments

                // Ellipse math
                float cosAngle = Mathf.Cos(angle);
                float sinAngle = Mathf.Sin(angle);

                float x = Mathf.Sign(cosAngle) * Mathf.Pow(Mathf.Abs(cosAngle), 2f / ribArray[r].shapeFactor) * ribArray[r].scale.x;
                float y = Mathf.Sign(sinAngle) * Mathf.Pow(Mathf.Abs(sinAngle), 2f / ribArray[r].shapeFactor) * ribArray[r].scale.y;

                vertices[r * radialSegments + s] = new Vector3(x + ribArray[r].offset.x, y + ribArray[r].offset.y, ribArray[r].z);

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

    // Creates the mesh and saves gameobject in the scene
    private void GenerateAndSave()
    {
        Mesh generatedMesh = GenerateFuselage(activeData.ribs, radialSegments);
        if (generatedMesh == null) return;

        // 1. Open the Save File Panel
        // Parameters: Title, Directory, Default Name, Extension
        string absPath = EditorUtility.SaveFilePanel(
            "Save Fuselage Mesh",
            "Assets",
            meshName,
            "asset"
        );

        // If the user cancels, absPath will be empty
        if (string.IsNullOrEmpty(absPath)) return;

        // 2. Convert Absolute Path to Unity Relative Path
        // AssetDatabase only understands paths starting with "Assets"
        string relPath = absPath;
        if (absPath.StartsWith(Application.dataPath))
            relPath = "Assets" + absPath[Application.dataPath.Length..];
        else
        {
            EditorUtility.DisplayDialog("Invalid Path", "The mesh must be saved inside the project's Assets folder.", "OK");
            return;
        }

        // 3. Save the Mesh Asset
        AssetDatabase.CreateAsset(generatedMesh, relPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 4. Instantiate in Scene
        GameObject go = new(System.IO.Path.GetFileNameWithoutExtension(relPath));
        go.AddComponent<MeshFilter>().mesh = generatedMesh;
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.material = Resources.Load<Material>(DEFAULT_MAT_PATH);

        Selection.activeGameObject = go;

        Debug.Log($"Fuselage mesh saved successfully to: {relPath}");
    }
}
