using UnityEngine;
using UnityEditor;
using Assets.Scripts.Aircraft.Data.AircraftProfiles;
using UnityEngine.InputSystem;
using Assets.Scripts.Aircraft.Aerodynamics;
using Assets.Scripts.Aircraft.Types.Static;
using UnityEngine.XR;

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
        InstantiateWingAssembly(root);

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

    /// <summary>
    /// Creates and returns primitive object with the specified name.
    /// </summary>
    /// <param name="type">Type of primitive to create.</param>
    /// <param name="name">Name to assign to the primitive object.</param>
    /// <returns>Named object of the specified primitive type.</returns>
    private static GameObject CreateNamedPrimitive(PrimitiveType type, string name)
    {
        GameObject obj = GameObject.CreatePrimitive(type);
        obj.name = name;

        return obj;
    }

    /// <summary>
    /// Calculates and returns HadamardProduct of two 3D vectors.
    /// </summary>
    /// <param name="v1">First vector.</param>
    /// <param name="v2">Second vector.</param>
    /// <returns></returns>
    private static Vector3 HadamardProduct(Vector3 v1, Vector3 v2)
    {
        return new Vector3(
            v1.x * v2.x,
            v1.y * v2.y,
            v1.z * v2.z
        );
    }

    private static void SetLocalPositionAndRotation(GameObject obj, Vector3 position, Vector3 rotation)
    {
        Quaternion quatRotation = Quaternion.Euler(rotation);
        obj.transform.SetLocalPositionAndRotation(position, quatRotation);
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
        GameObject fuselageObj = CreateNamedPrimitive(PrimitiveType.Cube, "Fuselage");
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

    private void InstantiateWingAssembly(GameObject root)
    {
        // Create a container for the two wings
        // Set the container rotation and position (y and z)
        // Create two wings where one is reversed and one isn't
        // Set the two wings as children of the container
        // Return the container

        GameObject wingsObj = new("Wings");
        SetParent(wingsObj, root, false);
        SetLocalPositionAndRotation(
            wingsObj,
            HadamardProduct(profile.wingPositionData.Position, new Vector3(0, 1, 1)),
            profile.wingPositionData.Rotation
        );

        GameObject leftWingObj = CreateWing("L_Wing", true);
        GameObject rightWingObj = CreateWing("R_Wing", false);

        SetParent(leftWingObj, wingsObj, false);
        SetParent(rightWingObj, wingsObj, false);
    }

    private GameObject CreateWing(string name, bool reversed)
    {
        // Create a wing
        // need the name and if its reversed or not

        // Create the object with the name of name
        GameObject wingObj = new(name);

        // Set the position of it (multiply x-position by -1 if reversed; x only)
        Vector3 wingObjPosition = HadamardProduct(profile.wingPositionData.Position, Vector3.right);
        if (reversed)
            wingObjPosition *= -1;

        wingObj.transform.localPosition = wingObjPosition;

        // Create all the children objects from top to bottom & scale them
        // Only main wing & Ailerons are required to build an airplane

        // First part of hierarchy
        // Main wing cube (name + _Main)

        GameObject mainWing = CreateNamedPrimitive(PrimitiveType.Cube, name + "_Main");
        SetParent(mainWing, wingObj, false);
        mainWing.transform.localPosition = Vector3.zero; // Main wing should be at the local origin
        mainWing.transform.localScale = GetWingDimensions(
            profile.wingData.mainWingData.span,
            profile.wingData.mainWingData.airfoilProfile.thicknessRatio,
            profile.wingData.mainWingData.mac
        );

        // Aileron hinge (name + _Aileron_Hinge)

        ComponentTransform aileronData = GetEdgeControlSurfaceData(
            profile.wingData.mainWingData,
            profile.wingData.aileronData,
            FlightSurfacePosition.TrailingEdge,
            profile.wingData.aileronOutboardPercent,
            reversed
        );

        GameObject aileronHinge = new(name + "_Aileron_Hinge");
        SetParent(aileronHinge, wingObj, false);
        aileronHinge.transform.localPosition = aileronData.hingePos;

        // Aileron cube (name + _Aileron)

        GameObject aileronObj = CreateNamedPrimitive(PrimitiveType.Cube, name + "_Aileron");
        SetParent(aileronObj, aileronHinge, false);
        aileronObj.transform.localPosition = aileronData.meshLocalOffset;
        aileronObj.transform.localScale = aileronData.meshScale;

        // Flap hinge (name + _Flap_Hinge)

        ComponentTransform flapData = GetEdgeControlSurfaceData(
            profile.wingData.mainWingData,
            profile.wingData.flapsData,
            FlightSurfacePosition.TrailingEdge,
            profile.wingData.flapsOutboardPercent,
            reversed
        );

        GameObject flapHinge = new(name + "_Flap_Hinge");
        SetParent(flapHinge, wingObj, false);
        flapHinge.transform.localPosition = flapData.hingePos;

        // Flap cube (name + _Flaps)

        GameObject flapsObj = CreateNamedPrimitive(PrimitiveType.Cube, name + "_Flaps");
        SetParent(flapsObj, flapHinge, false);
        flapsObj.transform.localPosition = flapData.meshLocalOffset;
        flapsObj.transform.localScale = flapData.meshScale;

        // Slat hinge (name + _Slat_Hinge)
        // Spoiler hinge (name + _Spoiler_Hinge)

        // Slat cube (name + _Slats)
        // Spoilers cube (name + _Spoilers)

        // Set positions of the parent objects

        // Create scripts from bottom to top
        // Aileron, flaps, spoilers --> Aerofoil script
        // Slat --> Slat script

        // Aileron hinge, flap hinge, slat hinge, spoiler hinge --> control surface script
        // Main wing --> Aerofoil 

        return wingObj;
    }

    private static Vector3 GetWingDimensions(float span, float thicknessRatio, float mac)
    {
        return new Vector3
        {
            x = span,
            y = thicknessRatio * mac,
            z = mac
        };
    }

    public struct ComponentTransform
    {
        public Vector3 hingePos;
        public Vector3 meshScale;
        public Vector3 meshLocalOffset;

        public ComponentTransform(Vector3 hingePos, Vector3 meshScale, Vector3 meshLocalOffset)
        {
            this.hingePos = hingePos;
            this.meshScale = meshScale;
            this.meshLocalOffset = meshLocalOffset;
        }
    }
    
    private enum FlightSurfacePosition
    {
        LeadingEdge,
        TrailingEdge,
    }

    private ComponentTransform GetEdgeControlSurfaceData(AirfoilData mainWing, AirfoilData surface, FlightSurfacePosition surfacePosition, float outboardPercent, bool reversed)
    {
        return GetControlSurfaceData(
            mainWing,
            surface,
            outboardPercent,
            (int)surfacePosition,
            reversed
        );
    }

    private ComponentTransform GetControlSurfaceData(AirfoilData mainWing, AirfoilData surface, float outboardPercent, float chordPercent, bool reversed)
    {
        // 1. Calculate Physical Scale
        // Derive thickness from the ratio and MAC to ensure proportional sizing.
        float surfaceThickness = surface.airfoilProfile.thicknessRatio * surface.mac;
        Vector3 meshScale = new(surface.span, surfaceThickness, surface.mac);

        // 2. Calculate Horizontal Position (X)
        // Lerps from inboard to outboard limit so aileron doesn't stick out further than the wing

        float halfSurfaceSpan = surface.span / 2f;
        float inboardLimit = (-mainWing.span / 2f) + halfSurfaceSpan;
        float ouboardLimit = (mainWing.span / 2f) - halfSurfaceSpan;

        float xPos = Mathf.Lerp(inboardLimit, ouboardLimit, outboardPercent);

        // 3. Calculate Sweep Correction (Z)
        // Shift the hinge back based on the wing's sweep angle at this specific X position.
        float sweepOffset = Mathf.Tan(mainWing.wingSweepAngle * Mathf.Deg2Rad) * Mathf.Abs(xPos);

        // 4. Calculate Chordwise Position (Z)
        // Lerps from Leading Edge (+Mac/2) to Trailing Edge (-Mac/2) and applies sweep.
        float hingeZ = Mathf.Lerp(mainWing.mac / 2f, -mainWing.mac / 2f, chordPercent) - sweepOffset;

        // 5. Calculate Vertical Position (Y)
        // If it's a spoiler (not on an edge), place the hinge on the wing's upper skin.
        float mainWingThickness = mainWing.airfoilProfile.thicknessRatio * mainWing.mac;
        bool isSurfaceMounted = chordPercent > 0.05f && chordPercent < 0.95f;
        float yPos = isSurfaceMounted ? (mainWingThickness / 2f) : 0;

        // 6. Calculate Mesh Local Offset
        // Pivot at the back for Slats (near LE), pivot at front for everything else.
        float meshZOffset = (chordPercent < 0.5f) ? (surface.mac / 2f) : (-surface.mac / 2f);

        // For surface-mounted parts, lift the mesh so it sits on top of the hinge.
        float meshYOffset = isSurfaceMounted ? (surfaceThickness / 2f) : 0;

        Vector3 meshOffset = new(0, meshYOffset, meshZOffset);

        return new ComponentTransform
        {
            hingePos = new Vector3(xPos * (reversed ? -1 : 1), yPos, hingeZ),
            meshScale = meshScale,
            meshLocalOffset = meshOffset
        };
    }

    #endregion
}