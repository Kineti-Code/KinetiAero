using UnityEngine;
using UnityEditor;
using Assets.Scripts.Aircraft.Data.AircraftProfiles;
using UnityEngine.InputSystem;
using Assets.Scripts.Aircraft.Aerodynamics;
using Assets.Scripts.Aircraft.Aerodynamics.Fuselage;
using Assets.Scripts.Aircraft.Types.Static;
using Assets.Scripts.Aircraft.Control;
using Assets.Scripts.Aircraft.Control.ControlSurfaces;
using System.Collections.Generic;

public class AircraftCreator : EditorWindow
{
    private struct ControlSurfaceTransform
    {
        public Vector3 hingePos;
        public Vector3 meshScale;
        public Vector3 meshLocalOffset;

        public ControlSurfaceTransform(Vector3 hingePos, Vector3 meshScale, Vector3 meshLocalOffset)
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

        // Create horizontal stab
        InstantiateHorizontalStabilizer(root);

        // Create vertical stab
        InstantiateVerticalStabilizer(root);

        // Select the new plane object in the inspector
        Selection.activeGameObject = root;
        Undo.RegisterCreatedObjectUndo(root, "Generate Aircraft"); // Let users undo the creation
    }

    #region General Helpers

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

    private static void SetParents(HashSet<GameObject> children, GameObject parent, bool worldPositionStays)
    {
        foreach (GameObject child in children)
            SetParent(child, parent, worldPositionStays);
    }

    private static void SetParent(GameObject child, GameObject parent, bool worldPositionStays)
    {
        child.transform.SetParent(parent.transform, worldPositionStays);
    }

    #endregion

    #region Airfoil Helpers

    private GameObject CreateControlSurface<T, D>(string name, GameObject parentObj, AirfoilDimensions mainSurfaceDimensions, AirfoilDimensions controlSurfaceDimensions, Aerofoil.AerofoilOrientation orientation, D controlSurfaceData, float outboardPercent, FlightSurfacePosition surfacePosition, bool reversed, InversionMode inversionMode) where T : BaseControlSurface<D> where D : BaseControlSurfaceData
    {
        return CreateControlSurface<T, D>(
            name,
            parentObj,
            mainSurfaceDimensions,
            controlSurfaceDimensions,
            orientation,
            controlSurfaceData,
            outboardPercent,
            (int)surfacePosition,
            reversed,
            inversionMode
        );
    }

    private GameObject CreateControlSurface<T, D>(string name, GameObject parentObj, AirfoilDimensions mainSurfaceDimensions, AirfoilDimensions controlSurfaceDimensions, Aerofoil.AerofoilOrientation orientation, D controlSurfaceData, float outboardPercent, float chordPercent, bool reversed, InversionMode inversionMode) where T : BaseControlSurface<D> where D : BaseControlSurfaceData
    {
        ControlSurfaceTransform componentData = GetControlSurfaceData(
            mainSurfaceDimensions,
            controlSurfaceDimensions,
            orientation,
            outboardPercent,
            chordPercent,
            reversed
        );

        GameObject componentHinge = new(name + "_Hinge");
        SetParent(componentHinge, parentObj, false);
        componentHinge.transform.localPosition = componentData.hingePos;

        T controlSurface = componentHinge.AddComponent<T>();
        controlSurface.Serialize(controlSurfaceData, inversionMode);

        GameObject component = CreateNamedPrimitive(PrimitiveType.Cube, name);
        SetParent(component, componentHinge, false);
        component.transform.localPosition = componentData.meshLocalOffset;
        component.transform.localScale = componentData.meshScale;

        return component;
    }

    private static Vector3 GetAirfoilDimensions(AirfoilDimensions dimensions, Aerofoil.AerofoilOrientation orientation)
    {
        return GetAirfoilDimensions(
            dimensions.span,
            dimensions.thicknessRatio,
            dimensions.mac,
            orientation
        );
    }

    private static Vector3 GetAirfoilDimensions(float span, float thicknessRatio, float mac, Aerofoil.AerofoilOrientation orientation)
    {
        float thickness = thicknessRatio * mac;

        float x = orientation == Aerofoil.AerofoilOrientation.Vertical ? thickness : span;
        float y = orientation == Aerofoil.AerofoilOrientation.Vertical ? span : thickness;

        return new Vector3
        {
            x = x,
            y = y,
            z = mac
        };
    }

    private ControlSurfaceTransform GetControlSurfaceData(AirfoilDimensions mainDimensions, AirfoilDimensions surfaceDimensions, Aerofoil.AerofoilOrientation orientation, float outboardPercent, float chordPercent, bool reversed)
    {
        // 1. Calculate Physical Dimensions
        float surfaceThickness = surfaceDimensions.thicknessRatio * surfaceDimensions.mac;
        float mainThickness = mainDimensions.thicknessRatio * mainDimensions.mac;

        // 2. Generic Span Position (The "Length" of the surface)
        float halfSurfaceSpan = surfaceDimensions.span / 2f;
        float inboardLimit = (-mainDimensions.span / 2f) + halfSurfaceSpan;
        float outboardLimit = (mainDimensions.span / 2f) - halfSurfaceSpan;
        float spanPos = Mathf.Lerp(inboardLimit, outboardLimit, outboardPercent);

        // 3. Sweep and Chord Position (Z is almost always Chord/Forward-Back)
        float sweepOffset = Mathf.Tan(mainDimensions.wingSweepAngle * Mathf.Deg2Rad) * Mathf.Abs(spanPos);
        float hingeZ = Mathf.Lerp(mainDimensions.mac / 2f, -mainDimensions.mac / 2f, chordPercent) - sweepOffset;

        // 4. Thickness Offset (The "Height" out of the surface)
        bool isSurfaceMounted = chordPercent > 0.05f && chordPercent < 0.95f;
        float thickOffset = isSurfaceMounted ? (mainThickness / 2f) : 0;

        // 5. Build the Vectors based on Orientation
        Vector3 hingePos;
        Vector3 meshScale;
        Vector3 meshOffset;

        // Mesh Z Offset (Pivot logic)
        float meshZOffset = (chordPercent < 0.5f) ? (surfaceDimensions.mac / 2f) : (-surfaceDimensions.mac / 2f);
        float meshThickOffset = isSurfaceMounted ? (surfaceThickness / 2f) : 0;

        if (orientation == Aerofoil.AerofoilOrientation.Horizontal)
        {
            // X = Span, Y = Thickness, Z = Chord
            hingePos = new Vector3(spanPos * (reversed ? -1 : 1), thickOffset, hingeZ);
            meshScale = new Vector3(surfaceDimensions.span, surfaceThickness, surfaceDimensions.mac);
            meshOffset = new Vector3(0, meshThickOffset, meshZOffset);
        }
        else // Vertical Orientation
        {
            // Y = Span, X = Thickness, Z = Chord
            // For a vertical fin, 'thickOffset' moves it left/right 
            // and 'spanPos' moves it UP/DOWN.
            hingePos = new Vector3(thickOffset, spanPos, hingeZ);
            meshScale = new Vector3(surfaceThickness, surfaceDimensions.span, surfaceDimensions.mac);
            meshOffset = new Vector3(meshThickOffset, 0, meshZOffset);
        }

        return new ControlSurfaceTransform
        {
            hingePos = hingePos,
            meshScale = meshScale,
            meshLocalOffset = meshOffset
        };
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

        HashSet<GameObject> wings = new()
        {
            CreateWing("L_Wing", true),
            CreateWing("R_Wing", false)
        };

        SetParents(wings, wingsObj, false);
    }

    private GameObject CreateWing(string name, bool reversed)
    {
        GameObject wingObj = new(name);

        // Set the position of it (multiply x-position by -1 if reversed; x only)
        Vector3 wingObjPosition = HadamardProduct(profile.wingPositionData.Position, Vector3.right);
        if (reversed)
            wingObjPosition *= -1;

        wingObj.transform.localPosition = wingObjPosition;

        // Create variables for all components to be referenced in wing assembly

        GameObject mainWing;
        GameObject aileron;
        GameObject flaps = null;
        GameObject slats = null;
        GameObject spoilers = null;

        // Main wing cube (name + _Main)

        mainWing = CreateNamedPrimitive(PrimitiveType.Cube, name + "_Main").AddAerofoil(profile.wingData.mainWingData);
        SetParent(mainWing, wingObj, false);
        mainWing.transform.localPosition = Vector3.zero; // Main wing should be at the local origin
        mainWing.transform.localScale = GetAirfoilDimensions(profile.wingData.mainWingData.dimensions, profile.wingData.mainWingData.airfoilOrientation);

        // Aileron (name + _Aileron)

        aileron = CreateControlSurface<LinearControlSurface, LinearSurfaceData>(
            name + "_Aileron",
            wingObj,
            profile.wingData.mainWingData.dimensions,
            profile.wingData.aileronData.dimensions,
            profile.wingData.aileronData.airfoilOrientation,
            profile.wingData.aileronControlData,
            profile.wingData.aileronOutboardPercent,
            FlightSurfacePosition.TrailingEdge,
            reversed,
            (reversed) ? InversionMode.Inverted : InversionMode.Standard
        ).AddAerofoil(profile.wingData.aileronData);

        // Flaps (name + _Flaps)

        if (profile.wingData.includeFlaps) 
            flaps = CreateControlSurface<SteppedControlSurface, SteppedSurfaceData>(
                name + "_Flaps",
                wingObj,
                profile.wingData.mainWingData.dimensions,
                profile.wingData.flapsData.dimensions,
                profile.wingData.flapsData.airfoilOrientation,
                profile.wingData.flapsControlData,
                profile.wingData.flapsOutboardPercent,
                FlightSurfacePosition.TrailingEdge,
                reversed,
                InversionMode.Standard
            ).AddAerofoil(profile.wingData.flapsData);

        // Slats (name + _Slats)

        if (profile.wingData.includeSlats) 
            slats = CreateControlSurface<SteppedControlSurface, SteppedSurfaceData>(
                name + "_Slats",
                wingObj,
                profile.wingData.mainWingData.dimensions,
                profile.wingData.slatDimensions,
                Aerofoil.AerofoilOrientation.Horizontal,
                profile.wingData.slatsControlData,
                profile.wingData.slatsOutboardPercent,
                FlightSurfacePosition.LeadingEdge,
                reversed,
                InversionMode.Standard
            ).AddSlat(profile.wingData.slatsData);

        // Spoilers (name + _Spoilers)

        if (profile.wingData.includeSpoilers) 
            spoilers = CreateControlSurface<LinearControlSurface, LinearSurfaceData>(
                name + "_Spoilers",
                wingObj,
                profile.wingData.mainWingData.dimensions,
                profile.wingData.spoilersData.dimensions,
                profile.wingData.spoilersData.airfoilOrientation,
                profile.wingData.spoilersControlData,
                profile.wingData.spoilersOutboardPercent,
                profile.wingData.spoilersChordwisePercent,
                reversed,
                InversionMode.Standard
            ).AddAerofoil(profile.wingData.spoilersData);

        // Add wing assembly component since it can now reference the gameobjects

        WingAssemblyData assemblyData = new(
            mainWing,
            aileron,
            flaps,
            slats,
            spoilers
        );

        wingObj.AddComponent<WingAssembly>().Serialize(assemblyData);

        return wingObj;
    }

    #endregion

    #region Horizontal Stabilizer

    private void InstantiateHorizontalStabilizer(GameObject root)
    {
        GameObject horizontalStabObj = new("H_Stab");
        horizontalStabObj.transform.SetParent(root.transform);
        horizontalStabObj.transform.localPosition = HadamardProduct(profile.horizontalStabilizerPositionData.Position, new Vector3(0, 1, 1));

        HashSet<GameObject> stabs = new();

        if (profile.horizontalStabilizerPositionData.Mirror)
        {
            GameObject lStab = CreateHorizontalStabilizer("L", true);
            GameObject rStab = CreateHorizontalStabilizer("R", false);
            stabs.Add(lStab);
            stabs.Add(rStab);
        } 

        else
        {
            GameObject cStab = CreateHorizontalStabilizer("C", false);
            stabs.Add(cStab);
        }

        SetParents(stabs, horizontalStabObj, false);
    }

    private GameObject CreateHorizontalStabilizer(string name, bool reversed)
    {
        // Full name should be name + "_H_Stab"

        GameObject stabBase = new(name + "_H_Stab");
        stabBase.transform.localPosition = HadamardProduct(profile.horizontalStabilizerPositionData.Position * (reversed ? -1 : 1), Vector3.right);

        // Create main stabilizer

        GameObject stabMain = CreateNamedPrimitive(PrimitiveType.Cube, name + "_H_Stab_Main").AddAerofoil(profile.horizontalStabilizerData.horizontalStabData);
        SetParent(stabMain, stabBase, false);
        stabMain.transform.localPosition = Vector3.zero;
        stabMain.transform.localScale = GetAirfoilDimensions(profile.horizontalStabilizerData.horizontalStabData.dimensions, profile.horizontalStabilizerData.horizontalStabData.airfoilOrientation);

        // Create elevator

        CreateControlSurface<LinearControlSurface, LinearSurfaceData>(
            name + "_Elevator",
            stabBase,
            profile.horizontalStabilizerData.horizontalStabData.dimensions,
            profile.horizontalStabilizerData.elevatorData.dimensions,
            profile.horizontalStabilizerData.elevatorData.airfoilOrientation,
            profile.horizontalStabilizerData.elevatorControlData,
            profile.horizontalStabilizerData.elevatorOutboardPercent,
            FlightSurfacePosition.TrailingEdge,
            reversed,
            InversionMode.Inverted
        ).AddAerofoil(profile.horizontalStabilizerData.elevatorData);

        return stabBase;
    }

    #endregion

    #region Vertical Stabilizer

    private void InstantiateVerticalStabilizer(GameObject root) // Assuming vertical stabilizers can't be mirrored because it makes life easier
    {
        // Create the parent

        GameObject verticalStabObj = new("V_Stab");
        SetParent(verticalStabObj, root, false);
        verticalStabObj.transform.localPosition = profile.verticalStabilizerPositionData.Position;

        // Create the main object

        GameObject stabMain = CreateNamedPrimitive(PrimitiveType.Cube, "V_Stab_Main").AddAerofoil(profile.verticalStabilizerData.verticalStabData);
        SetParent(stabMain, verticalStabObj, false);
        stabMain.transform.localPosition = Vector3.zero; // All positioning is already handled by the V_Stab object
        stabMain.transform.localScale = GetAirfoilDimensions(profile.verticalStabilizerData.verticalStabData.dimensions, profile.verticalStabilizerData.verticalStabData.airfoilOrientation);

        // Create the rudder

        CreateControlSurface<LinearControlSurface, LinearSurfaceData>(
            name + "V_Stab_Rudder",
            verticalStabObj,
            profile.verticalStabilizerData.verticalStabData.dimensions,
            profile.verticalStabilizerData.rudderData.dimensions,
            profile.verticalStabilizerData.rudderData.airfoilOrientation,
            profile.verticalStabilizerData.rudderControlData,
            profile.verticalStabilizerData.rudderOutboardPercent,
            FlightSurfacePosition.TrailingEdge,
            false,
            InversionMode.Inverted
        ).AddAerofoil(profile.verticalStabilizerData.rudderData);
    }

    #endregion
}