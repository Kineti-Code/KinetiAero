using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;

public class AirfoilManager : EditorWindow
{
    private List<GameObject> targets = new();
    private bool globalDebugLogs = true;
    private bool globalDebugGizmos = true;
    private Vector2 scrollPos;

    [MenuItem("Tools/Airfoil Manager")]
    public static void ShowWindow()
    {
        GetWindow<AirfoilManager>("Airfoil Manager");
    }

    private void OnGUI()
    {
        // --- AUTO-SCAN SECTION ---
        GUILayout.Label("Scene Management", EditorStyles.boldLabel);
        if (GUILayout.Button("Find All Aircraft in Scene", GUILayout.Height(30)))
        {
            ScanScene();
        }

        EditorGUILayout.Space();

        // --- GLOBAL SETTINGS ---
        GUILayout.Label("Global Settings", EditorStyles.boldLabel);
        globalDebugLogs = EditorGUILayout.Toggle("Enable All Logs", globalDebugLogs);
        globalDebugGizmos = EditorGUILayout.Toggle("Enable All Gizmos", globalDebugGizmos);

        EditorGUILayout.Space();

        // --- TARGETS LIST ---
        GUILayout.Label($"Target Objects ({targets.Count})", EditorStyles.boldLabel);

        scrollPos = EditorGUILayout.BeginScrollView(scrollPos, GUILayout.Height(200));
        for (int i = 0; i < targets.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            targets[i] = (GameObject)EditorGUILayout.ObjectField(targets[i], typeof(GameObject), true);
            if (GUILayout.Button("X", GUILayout.Width(25)))
            {
                targets.RemoveAt(i);
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Slot")) targets.Add(null);
        if (GUILayout.Button("Clear List")) targets.Clear();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();

        // --- EXECUTION ---
        GUI.color = Color.green;
        if (GUILayout.Button("APPLY TO ALL COMPONENTS", GUILayout.Height(40)))
        {
            ApplySettings();
        }
        GUI.color = Color.white;
    }

    private void ScanScene()
    {
        // Find every instance of AircraftBase in the current scene
        AircraftBase[] allFound = FindObjectsByType<AircraftBase>(FindObjectsSortMode.None);

        // Get the unique GameObjects that own these components
        HashSet<GameObject> uniqueOwners = new();
        foreach (var comp in allFound)
        {
            // We usually want the root object or the immediate parent
            uniqueOwners.Add(comp.gameObject);
        }

        targets = uniqueOwners.ToList();
        Debug.Log($"AirfoilManager: Found {targets.Count} unique GameObjects with aircraft components.");
    }

    private void ApplySettings()
    {
        if (targets.Count == 0)
        {
            // Fallback: If list is empty, try to apply to EVERYTHING in the scene anyway
            if (EditorUtility.DisplayDialog("No Targets", "No targets selected. Apply to every AircraftBase component in the entire scene?", "Yes", "Cancel"))
            {
                ScanScene();
            }
            else return;
        }

        int modifiedCount = 0;
        foreach (GameObject obj in targets)
        {
            if (obj == null) continue;

            // This finds AircraftBase and anything that inherits from it
            AircraftBase[] components = obj.GetComponentsInChildren<AircraftBase>(true);

            foreach (AircraftBase comp in components)
            {
                Undo.RecordObject(comp, "Global Airfoil Debug Toggle");

                comp.ShowDebugLogs = globalDebugLogs;
                comp.ShowDebugGizmos = globalDebugGizmos;

                EditorUtility.SetDirty(comp);
                modifiedCount++;
            }
        }

        Debug.Log($"AirfoilManager: Successfully updated {modifiedCount} components.");
    }
}