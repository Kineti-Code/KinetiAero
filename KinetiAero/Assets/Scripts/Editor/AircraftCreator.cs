using UnityEngine;
using UnityEditor;
using Assets.Scripts.Aircraft.Data.AircraftProfiles;
using UnityEngine.InputSystem;

public class AircraftCreator : EditorWindow
{
    private AirplaneProfile profile;

    [MenuItem("Tools/Aircraft Generator")]
    public static void ShowWindow()
    {
        GetWindow<AircraftCreator>("Aircraft Generator");
    }

    private void OnGUI()
    {
        profile = (AirplaneProfile)EditorGUILayout.ObjectField("Airplane Profile", profile, typeof(AirplaneProfile), false);

        if (profile == null)
        {
            EditorGUILayout.HelpBox("Assign an Airplane Profile ScriptableObject to begin.", MessageType.Info);
            return;
        }

        if (GUILayout.Button("GENERATE AIRCRAFT", GUILayout.Height(40)))
        {
            Generate();
        }
    }

    private void Generate()
    {
        // 1. Root Setup
        GameObject root = new(profile.aircraftName);
        Undo.RegisterCreatedObjectUndo(root, "Generate Aircraft");

        // Create rigidbody
        Rigidbody rb = root.AddComponent<Rigidbody>();
        InitializeRigidBody(rb);

        // Create aircraft component
        root.AddComponent<Aircraft>();

        // Create player input component
        PlayerInput playerInput = root.AddComponent<PlayerInput>();
        playerInput.actions = null;
        playerInput.notificationBehavior = PlayerNotifications.InvokeUnityEvents;

        // Create aircraft controller
        AircraftController controller = root.AddComponent<AircraftController>();
        controller.Serialize(profile.aircraftControllerData);

        // Create fuselage
        GameObject fuselageObj = new("Fuselage");
        fuselageObj.transform.SetParent(root.transform);

        GameObject wingObj = new(profile.wingPositionData.Mirror ? "Wings" : "Wing");
        wingObj.transform.SetParent(root.transform);

        GameObject verticalStabObj = new("V_Stab");
        verticalStabObj.transform.SetParent(root.transform);

        GameObject horizontalStabObj = new("H_Stab");
        horizontalStabObj.transform.SetParent(root.transform);

        // Select the new plane object in the inspector
        Selection.activeGameObject = root;
    }

    #region Root Setup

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

    #endregion
}