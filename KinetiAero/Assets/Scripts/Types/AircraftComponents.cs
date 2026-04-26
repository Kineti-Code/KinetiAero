using Assets.Scripts.Data.Aircraft;
using Assets.Scripts.Physical.Aircraft;
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Assets.Scripts.Types
{
    #region Enums

    public enum InversionMode
    {
        Inverted = -1,
        Standard = 1
    }

    #endregion Enums

    #region General Properties

    [Serializable]
    public class PositionData : IHasTransform
    {
        [Tooltip("Position of this surface relative to center of the aircraft.")]
        [SerializeField] private Vector3 position;

        public Vector3 Position
        {
            get => position;
            set => position = value;
        }

        [Tooltip("Rotation of this surface in euler angles (duh).")]
        [SerializeField] private Vector3 rotation;

        public Vector3 Rotation
        {
            get => rotation;
            set => rotation = value;
        }
    }

    [Serializable]
    public class MirrorablePositionData : PositionData, IMirrorable
    {
        [SerializeField] private bool mirror = true;

        public bool Mirror
        {
            get => mirror;
            set => mirror = value;
        }
    }

    #endregion General Properties

    #region Physical Properties

    [Serializable]
    public class AirplaneMaterials
    {
        [Header("Fuselage")]
        public Material fuselageMaterial;

        [Header("Wings")]
        public bool monoWing;

        public WingMaterials centerWingMaterials;
        public WingMaterials leftWingMaterials;
        public WingMaterials rightWingMaterials;

        [Header("Horizontal Stabilizer")]
        public bool monoHorizontalStabilizer;

        public HorizontalStabilizerMaterials horizontalStabilizerMaterials;
        public HorizontalStabilizerMaterials leftHorizontalStabilizerMaterials;
        public HorizontalStabilizerMaterials rightHorizontalStabilizerMaterials;

        [Header("Vertical Stabilizer")]
        public VerticalStabilizerMaterials verticalStabilizerMaterials;
    }

    [Serializable]
    public class WingMaterials
    {
        public Material baseMaterial;
        public Material aileronMaterial;
        public Material flapsMaterial;
        public Material slatsMaterial;
        public Material spoilersMaterial;
    }

    [Serializable]
    public class HorizontalStabilizerMaterials
    {
        public Material baseMaterial;
        public Material elevatorMaterial;
    }

    [Serializable]
    public class VerticalStabilizerMaterials
    {
        public Material baseMaterial;
        public Material rudderMaterial;
    }

    #endregion Physical Properties

    #region General Aero

    public struct AirfoilDimensionData
    {
        public float maxCamberRatio;
        public float maxCamberLocation;
        public float maxThicknessRatio;
        public Vector2[] airfoilCoords;
        public int leadingEdgeIndex;

        public AirfoilDimensionData(float maxCamberRatio, float maxCamberLocation, float maxThicknessRatio, Vector2[] airfoilCoords, int leadingEdgeIndex)
        {
            this.maxCamberRatio = maxCamberRatio;
            this.maxCamberLocation = maxCamberLocation;
            this.maxThicknessRatio = maxThicknessRatio;
            this.airfoilCoords = airfoilCoords;
            this.leadingEdgeIndex = leadingEdgeIndex;
        }

        public readonly override string ToString()
        {
            return
                $"Max Camber: {maxCamberRatio * 100:F0}% of chord\n" +
                $"Max Camber Location: {maxCamberLocation * 100:F0}% of chord\n" +
                $"Max Thickness: {maxThicknessRatio * 100:F0}% of chord";
        }
    }

    [Serializable]
    public class AirfoilData
    {
        public AnimationCurve liftCurve;
        [Min(0)] public float kornFactor;
        public AirfoilDimensions dimensions;

        [Header("Physics Metadata")]
        public Airfoil.AirfoilOrientation airfoilOrientation;

        public float oswaldEfficiency;
        public float parasiticDragCoefficient;

        public AirfoilData(AnimationCurve liftCurve, float kornFactor, AirfoilDimensions dimensions, Airfoil.AirfoilOrientation airfoilOrientation, float oswaldEfficiency, float parasiticDragCoefficient)
        {
            this.liftCurve = liftCurve;
            this.kornFactor = kornFactor;
            this.dimensions = dimensions;
            this.airfoilOrientation = airfoilOrientation;
            this.oswaldEfficiency = oswaldEfficiency;
            this.parasiticDragCoefficient = parasiticDragCoefficient;
        }
    }

    [Serializable]
    public class AirfoilDimensions
    {
        public float span;
        public float mac;
        public float thicknessRatio;
        public float wingSweepAngle;

        public AirfoilDimensions(float span, float mac, float thicknessRatio, float wingSweepAngle)
        {
            this.span = span;
            this.mac = mac;
            this.thicknessRatio = thicknessRatio;
            this.wingSweepAngle = wingSweepAngle;
        }
    }

    #endregion General Aero

    #region Component Data

    [Serializable]
    public class ControllerData
    {
        [Header("Project References")]
        public InputActionAsset inputActionAsset;

        [Header("Channels")]
        public AirplaneChannels channels;

        [Header("Thrust Settings")]
        public float thrustSetDelay = 0.05f;

        [Header("Flap Settings")]
        public DetentProfile flapDetentProfile;

        public int startingFlapIndex = 0;
    }

    [Serializable]
    public class AirplaneChannels
    {
        [Header("Control")]
        public string rollChannel = "Roll";

        public string pitchChannel = "Pitch";
        public string yawChannel = "Yaw";
        public string flapChannel = "Flap";

        [Header("Thrust")]
        public string allEnginesChannel = "AllEngines";

        public string engine1Channel = "Engine1";
        public string engine2Channel = "Engine2";

        [Header("Braking")]
        public string airBrakeChannel = "AirBrake";

        public string groundBrakeChannel = "Brakes";
        public string parkingBrakeChannel = "PBrakes";
    }

    /// <summary>
    /// Needed to simulate fuel depletion and COM changes over time.
    /// </summary>
    [Serializable]
    public struct MassFuelData
    {
        public float zeroFuelMass;
        public float fuelTankVolume;

        public MassFuelData(float zeroFuelMass, float fuelTankVolume)
        {
            this.zeroFuelMass = zeroFuelMass;
            this.fuelTankVolume = fuelTankVolume;
        }

        public readonly override string ToString()
        {
            return $"Zero Fuel Mass: {zeroFuelMass:F2} kg \n Max Fuel Volume: {fuelTankVolume:F2} m³";
        }
    }

    /// <summary>
    /// Needed to validate maximum fuel volume for aircraft components.
    /// </summary>
    [Serializable]
    public struct VolumeData
    {
        public float volume;

        public VolumeData(float volume)
        {
            this.volume = volume;
        }

        public readonly override string ToString()
        {
            return $"Volume: {volume:F2} m³";
        }
    }

    /// <summary>
    /// Stores dimensions used to define fuselage. Frontal area, side area, length, diameter, and volume.
    /// </summary>
    [Serializable]
    public struct FuselageDimensions
    {
        public float frontalArea;
        public float sideArea;
        public float length;
        public float equivDiameter;
        public VolumeData volumeData;

        public FuselageDimensions(float frontalArea, float sideArea, float length, float equivDiameter, VolumeData volumeData)
        {
            this.frontalArea = frontalArea;
            this.sideArea = sideArea;
            this.length = length;
            this.equivDiameter = equivDiameter;
            this.volumeData = volumeData;
        }

        public readonly override string ToString()
        {
            return $"Frontal Area: {frontalArea:F3} m² \n Side Area: {sideArea:F2} m² \n Length: {length:F2} m \n Equivalent Diameter: {equivDiameter:F2} m \n {volumeData}";
        }
    }

    [Serializable]
    public class FuselageData
    {
        public float frontalArea;
        public float sideArea;
        public float length;
        public float equivDiameter;
        public float bodyLiftSlope;
        public float parasiticDragCoefficient;
        public float sideslipDragCoefficient;
        public float criticalMachOffset;
        public MassFuelData massFuelData;

        public FuselageData(FuselageDimensions dimensions, float bodyLiftSlope, float parasiticDragCoefficient, float sideslipDragCoefficient, float criticalMachOffset, MassFuelData massFuelData)
        {
            frontalArea = dimensions.frontalArea;
            sideArea = dimensions.sideArea;
            length = dimensions.length;
            equivDiameter = dimensions.equivDiameter;
            this.bodyLiftSlope = bodyLiftSlope;
            this.parasiticDragCoefficient = parasiticDragCoefficient;
            this.sideslipDragCoefficient = sideslipDragCoefficient;
            this.criticalMachOffset = criticalMachOffset;
            this.massFuelData = massFuelData;
        }

        public FuselageData(float frontalArea, float sideArea, float length, float equivDiameter, float bodyLiftSlope, float parasiticDragCoefficient, float sideslipDragCoefficient, float criticalMachOffset, MassFuelData massFuelData)
        {
            this.frontalArea = frontalArea;
            this.sideArea = sideArea;
            this.length = length;
            this.equivDiameter = equivDiameter;
            this.bodyLiftSlope = bodyLiftSlope;
            this.parasiticDragCoefficient = parasiticDragCoefficient;
            this.sideslipDragCoefficient = sideslipDragCoefficient;
            this.criticalMachOffset = criticalMachOffset;
            this.massFuelData = massFuelData;
        }
    }

    [Serializable]
    public class WingAssemblyData
    {
        public GameObject mainWing;
        public GameObject aileron;
        public GameObject flaps;
        public GameObject slats;
        public GameObject spoilers;
        public MassFuelData massFuelData;

        public WingAssemblyData(GameObject mainWing, GameObject aileron, GameObject flaps, GameObject slats, GameObject spoilers, MassFuelData massFuelData)
        {
            this.mainWing = mainWing;
            this.aileron = aileron;
            this.flaps = flaps;
            this.slats = slats;
            this.spoilers = spoilers;
            this.massFuelData = massFuelData;
        }
    }

    [Serializable]
    public class WingData
    {
        [Header("Main Wing")]
        public AirfoilData mainWingData;

        [Header("Aileron")]
        [Tooltip("Percent from the inside of the wing to the edge this control surface should be positioned.")]
        [Range(0, 1)] public float aileronOutboardPercent;

        public AirfoilData aileronData;
        public LinearSurfaceData aileronControlData;

        [Header("Flaps")]
        public bool includeFlaps = true;

        [Tooltip("Percent from the inside of the wing to the edge this control surface should be positioned.")]
        [Range(0, 1)] public float flapsOutboardPercent;

        public AirfoilData flapsData;
        public SteppedSurfaceData flapsControlData;

        [Header("Slats")]
        public bool includeSlats = true;

        [Tooltip("Percent from the inside of the wing to the edge this control surface should be positioned.")]
        [Range(0, 1)] public float slatsOutboardPercent;

        [Tooltip("Defines physical dimensions of the slats (since physical dimensions are not required for calculating aerodynamic impact of slats).")]
        public AirfoilDimensions slatDimensions;

        public SlatData slatsData;
        public SteppedSurfaceData slatsControlData;

        [Header("Spoilers")]
        public bool includeSpoilers = true;

        [Tooltip("Percent from the inside of the wing to the edge this control surface should be positioned.")]
        [Range(0, 1)] public float spoilersOutboardPercent;

        [Tooltip("Percent from the front to back of the wing this control surface should be positioned.")]
        [Range(0, 1)] public float spoilersChordwisePercent;

        public AirfoilData spoilersData;
        public LinearSurfaceData spoilersControlData;
    }

    [Serializable]
    public class SlatData
    {
        public float maxStallOffset;
    }

    [Serializable]
    public class HorizontalStabilizerData
    {
        [Header("Main")]
        public AirfoilData horizontalStabData;

        [Header("Elevator")]
        public AirfoilData elevatorData;

        [Range(0, 1)] public float elevatorOutboardPercent;
        public LinearSurfaceData elevatorControlData;

        [Header("Mass & Fuel")]
        public MassFuelData massFuelData;
    }

    [Serializable]
    public class VerticalStabilizerData
    {
        [Header("Main")]
        public AirfoilData verticalStabData;

        [Header("Rudder")]
        public AirfoilData rudderData;

        [Range(0, 1)] public float rudderOutboardPercent;
        public LinearSurfaceData rudderControlData;
    }

    #endregion Component Data
}