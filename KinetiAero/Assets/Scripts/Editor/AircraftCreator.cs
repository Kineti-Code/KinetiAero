using UnityEngine;
using UnityEditor;
using Assets.Scripts.Aircraft.Data.AircraftProfiles;
using Assets.Scripts.Aircraft.Aerodynamics;
using UnityEngine.InputSystem;

public class AircraftCreator : EditorWindow
{
    private AirplaneProfile profile;
    private InputActionAsset inputActions;

    [MenuItem("Tools/Aircraft Generator")]
    public static void ShowWindow()
    {
        GetWindow<AircraftCreator>("Aircraft Generator");
    }

    private void OnGUI()
    {
        profile = (AirplaneProfile)EditorGUILayout.ObjectField("Airplane Profile", profile, typeof(AirplaneProfile), false);
        inputActions = (InputActionAsset)EditorGUILayout.ObjectField("Input Action Asset", inputActions, typeof(InputActionAsset), false);

        if (profile == null)
        {
            EditorGUILayout.HelpBox("Assign an Airplane Profile ScriptableObject to begin.", MessageType.Info);
            return;
        }

        if (inputActions == null)
        {
            EditorGUILayout.HelpBox("Assign an input action asset to begin.", MessageType.Info);
            return;
        }

        if (GUILayout.Button("GENERATE AIRCRAFT", GUILayout.Height(40)))
        {
            Generate();
        }
    }

    // TODO: Give every aircraft component a way to update itself in the inspector
    private void Generate()
    {
        // 1. Root Setup
        GameObject root = new(profile.aircraftName);
        Undo.RegisterCreatedObjectUndo(root, "Generate Aircraft");

        // Create rigidbody
        Rigidbody rb = root.AddComponent<Rigidbody>();
        InitializeRigidBody(rb);

        // Create aircraft component
        //Aircraft aircraft = root.AddComponent<Aircraft>();
        

        // Create aircraft controller

        // Create player input component

        Selection.activeGameObject = root;
    }

    private void InitializeRigidBody(Rigidbody rb)
    {
        rb.mass = profile.aircraftMass;
        rb.linearDamping = 0;
        rb.angularDamping = 0;
        rb.automaticCenterOfMass = false;
        rb.centerOfMass = profile.aircraftCM;
        rb.useGravity = false;
        rb.isKinematic = false;
    }
}