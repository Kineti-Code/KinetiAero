using UnityEngine;
using UnityEditor;
using Assets.Scripts.Aircraft.Data.AircraftProfiles;
using UnityEngine.InputSystem;
using Assets.Scripts.Aircraft.Aerodynamics;

public class AircraftCreator : EditorWindow
{
    private AirplaneProfile profile;
    private Vector3 spawnPosition;

    [MenuItem("Tools/Aircraft Generator")]
    public static void ShowWindow()
    {
        GetWindow<AircraftCreator>("Aircraft Generator");
    }

    private void OnGUI()
    {
        profile = (AirplaneProfile)EditorGUILayout.ObjectField("Airplane Profile", profile, typeof(AirplaneProfile), false);
        spawnPosition = EditorGUILayout.Vector3Field("Spawn Position", spawnPosition);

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
        GameObject root = InstantiateRoot();

        // Create fuselage
        InstantiateFuselage(root);

        // Create wing
        InstantiateWing(root);

        // Create vertical stab
        GameObject verticalStabObj = new("V_Stab");
        verticalStabObj.transform.SetParent(root.transform);

        // Create horizontal stab
        GameObject horizontalStabObj = new("H_Stab");
        horizontalStabObj.transform.SetParent(root.transform);

        // Select the new plane object in the inspector
        Selection.activeGameObject = root;
        Undo.RegisterCreatedObjectUndo(root, "Generate Aircraft"); // Let users undo the creation
    }

    #region Helpers

    private static void SetParent(GameObject child, GameObject parent)
    {
        SetParent(child, parent, false);
    }

    private static void SetParent(GameObject child, GameObject parent, bool worldPositionStays)
    {
        child.transform.SetParent(parent.transform, worldPositionStays);
    }

    #endregion

    #region Root Setup

    private GameObject InstantiateRoot()
    {
        GameObject root = new(profile.aircraftName);
        root.transform.position = spawnPosition;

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

        return root;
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

    #endregion

    #region Fuselage Setup

    private void InstantiateFuselage(GameObject root)
    {
        GameObject fuselageObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        SetupFuselageTransform(fuselageObj, root);

        // Add the fuselage component and set it up
        Fuselage fuselage = fuselageObj.AddComponent<Fuselage>();
        fuselage.Serialize(profile.fuselageData);
    }

    private void SetupFuselageTransform(GameObject fuselageObj, GameObject root)
    {
        fuselageObj.name = "Fuselage";
        Vector3 scale = CalculateScale(
            profile.fuselageData.length,
            profile.fuselageData.diameter,
            profile.fuselageData.frontalArea,
            profile.fuselageData.sideArea
        );

        fuselageObj.transform.SetParent(root.transform);
        fuselageObj.transform.localPosition = profile.fuselagePositionData.Position;
        fuselageObj.transform.localEulerAngles = profile.fuselagePositionData.Rotation;
        fuselageObj.transform.localScale = scale;
    }

    /// <summary>
    /// Calculates the unity scale of the fuselage based on length, diameter, frontal area, and side area.
    /// </summary>
    /// <remarks>
    /// The normal unity coordinate system for scale is (width, height, length).
    /// </remarks>
    /// <param name="length">Length of the fuselage.</param>
    /// <param name="diameter">Diameter of the fuselage.</param>
    /// <param name="frontalArea">Front area of the fuselage.</param>
    /// <param name="sideArea">Side area of the fuselage.</param>
    /// <returns>Vector3 object representing the scale of the object.</returns>
    private Vector3 CalculateScale(float length, float diameter, float frontalArea, float sideArea)
    {
        // 1. Length is Z (Forward)
        float z = length;

        // 2. Height (Y) is derived from Side Area
        // Side Area = Length * Height -> Height = Side Area / Length
        float y = (z > 0) ? (sideArea / z) : Mathf.Sqrt(sideArea);

        // 3. Width (X) is derived from Frontal Area
        // Frontal Area (Ellipse) = (PI/4) * Width * Height
        // Width = (4 * Frontal Area) / (PI * Height)
        float x = (y > 0) ? (4f * frontalArea) / (Mathf.PI * y) : diameter;

        // Fallback: If calculations fail, use the Diameter as a baseline
        if (x <= 0 || float.IsNaN(x)) x = diameter;
        if (y <= 0 || float.IsNaN(y)) y = diameter;
        if (z <= 0) z = 1f;

        return new Vector3(x, y, z);
    }

    #endregion

    #region Wing Setup

    private void InstantiateWing(GameObject root)
    {
        GameObject wingObj;

        if (profile.wingPositionData.Mirror)
            wingObj = InstantiateDoubleWing(root);
        else
            wingObj = InstantiateSingleWing(root);

        wingObj.transform.SetParent(root.transform, false);
    }

    private GameObject InstantiateDoubleWing(GameObject root)
    {
        // Create a container for the two wings
        // Create two wings with opposite positions
        // Set the two wings as children of the container
        // Return the container

        return new GameObject();
    }

    private GameObject InstantiateSingleWing(GameObject root)
    {
        // Create one wing with the profile position
        // Return the created wing

        return new GameObject();
    }

    private GameObject CreateWing(string name, bool reversed)
    {
        // Create a wing
        // need the name and if its reversed or not

        // Create the object with the name of name
        // Set the position of it (multiply x-position by -1 if reversed)

        return new GameObject();
    }

    #endregion
}