using Assets.Scripts.Aircraft.Aerodynamics;
using Assets.Scripts.Aircraft.Types.Static;
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Assets.Scripts.Aircraft.Data.AircraftProfiles
{
    [CreateAssetMenu(fileName = "AirplaneProfile", menuName = "Aircraft/New Airplane Profile")]
    public class AirplaneProfile : ScriptableObject
    {
        [Header("General")]
        public string aircraftName = "New Aircraft";
        public float aircraftMass;
        public Vector3 aircraftCM;

        [Header("Controller Data")]
        public ControllerData aircraftControllerData;

        [Header("Fuselage")]
        public PositionData fuselagePositionData;
        public FuselageData fuselageData;

        [Header("Wing")]
        public MirrorablePositionData wingPositionData;
        public WingData wingData;

        [Header("Horizontal Stabilizer")]
        public MirrorablePositionData horizontalStabilizerPositionData;
        public HorizontalStabilizerData horizontalStabilizerData;

        [Header("Vertical Stabilizer")]
        public PositionData verticalStabilizerPositionData;
        public VerticalStabilizerData verticalStabilizerData;
    }

    #region Interfaces

    public interface IAircraftData { }

    public interface IHasTransform
    {
        public Vector3 Position { get; set; }
        public Vector3 Rotation { get; set; }
    }

    public interface IMirrorable : IHasTransform
    {
        public bool Mirror { get; set; }
    }

    #endregion
}
