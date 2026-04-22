using Assets.Scripts.Types;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Base class for toolbar aeroobject creation (wings, fuselage, etc).
/// </summary>
/// <typeparam name="T">Type to hold this object's geometry data.</typeparam>
public abstract class AeroObjectCreator<T> : EditorWindow where T : ScriptableObject
{
    protected T activeData;
    protected MassFuelData massFuelData;
    protected string meshName = "NewAeroMesh";
    protected const string DEFAULT_MAT_PATH = "DefaultMaterial";

    protected abstract void DrawGeometrySettings();
    protected abstract float GetCurrentVolume();
    protected abstract Mesh GenerateMesh(T data);
    protected abstract string GetDefaultFileName();
    protected abstract void AddSpecificComponents(GameObject go, Mesh generatedMesh, T data);
    protected abstract T CreateInitialData();

    private void OnGUI()
    {
        // Data source header

        GUILayout.Label($"{typeof(T).Name} Source", EditorStyles.boldLabel);
        activeData = (T)EditorGUILayout.ObjectField("Data Asset", activeData, typeof(T), false);

        if (activeData == null)
        {
            EditorGUILayout.HelpBox($"Select a {typeof(T).Name} asset to begin.", MessageType.Info);
            if (GUILayout.Button("Create New Asset")) CreateNewAsset();
            return;
        }

        EditorGUILayout.Space(10);

        // 2. The "Gap" - unique settings for Wings vs. Fuselage
        DrawGeometrySettings();

        EditorGUILayout.Space(20);

        // 3. Centralized Mass & Fuel
        DrawMassFuelSection();

        EditorGUILayout.Space(30);

        // 4. The Big Green Button
        GUI.backgroundColor = Color.green;
        if (GUILayout.Button("Generate and Save Mesh", GUILayout.Height(40)))
        {
            GenerateAndSave();
        }
        GUI.backgroundColor = Color.white;
    }

    private void DrawMassFuelSection()
    {
        float volume = GetCurrentVolume();

        GUILayout.Label("Mass & Fuel", EditorStyles.boldLabel);
        massFuelData.zeroFuelMass = Mathf.Max(EditorGUILayout.FloatField("Zero Fuel Mass", massFuelData.zeroFuelMass), 0);

        EditorGUILayout.BeginHorizontal();
        massFuelData.fuelTankVolume = Mathf.Clamp(EditorGUILayout.FloatField("Fuel Tank Volume", massFuelData.fuelTankVolume), 0, volume);

        // Using the height-matching trick from earlier
        float percentage = (volume > 0) ? (massFuelData.fuelTankVolume / volume * 100) : 0;
        EditorGUILayout.HelpBox($"{percentage:F2}%", MessageType.Info);
        EditorGUILayout.EndHorizontal();
    }

    protected void CreateNewAsset()
    {
        activeData = CreateInitialData();
        string path = AssetDatabase.GenerateUniqueAssetPath($"Assets/{GetDefaultFileName()}Data.asset");
        AssetDatabase.CreateAsset(activeData, path);
        AssetDatabase.SaveAssets();
    }

    protected void GenerateAndSave()
    {
        if (activeData == null) return;

        Mesh generatedMesh = GenerateMesh(activeData);
        if (generatedMesh == null) return;

        string absPath = EditorUtility.SaveFilePanel("Save Aero Mesh", "Assets", meshName, "asset");
        if (string.IsNullOrEmpty(absPath)) return;

        string relPath = ConvertToRelativePath(absPath);
        if (relPath == null) return;

        AssetDatabase.CreateAsset(generatedMesh, relPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        GameObject go = new(Path.GetFileNameWithoutExtension(relPath));

        // Subclass handles adding Fuselage or Wing components
        AddSpecificComponents(go, generatedMesh, activeData);

        Selection.activeGameObject = go;
        Debug.Log($"{typeof(T).Name} saved successfully to: {relPath}");
    }

    private string ConvertToRelativePath(string absPath)
    {
        if (absPath.StartsWith(Application.dataPath))
            return "Assets" + absPath[Application.dataPath.Length..];

        EditorUtility.DisplayDialog("Invalid Path", "The mesh must be saved inside the Assets folder.", "OK");
        return null;
    }
}
