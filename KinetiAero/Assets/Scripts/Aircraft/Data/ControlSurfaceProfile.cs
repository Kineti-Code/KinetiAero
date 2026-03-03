using Assets.Scripts.Aircraft.Aerodynamics;
using UnityEngine;

[CreateAssetMenu(fileName = "ControlSurfaceProfile", menuName = "Aircraft/Controls/New Control Surface Profile")]
public class ControlSurfaceProfile : ScriptableObject
{
    public ControlMappingType mappingType;
    public string channel;
    public Aerofoil.AerofoilOrientation orientation;
    public Vector2 bounds;
    public float travelSpeed;

    [Tooltip("Only needed if mapping type is step.")]
    public DetentProfile detentProfile;
}
