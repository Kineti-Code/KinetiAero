using Assets.Scripts.Aircraft.Aerodynamics;
using UnityEngine;

public abstract class ControlSurfaceProfile : ScriptableObject
{
    public string channel;
    public Aerofoil.AerofoilOrientation orientation;
    public float travelSpeed;
    public AnimationCurve sensitivityCurve = AnimationCurve.Linear(0, 0, 1, 1);
}

[CreateAssetMenu(fileName = "LinearControlProfile", menuName = "Aircraft/Controls/New Linear Control Profile")]
public class LinearControlProfile : ControlSurfaceProfile
{
    public Vector2 bounds = new(-25, 25);
}

[CreateAssetMenu(fileName = "SteppedControlProfile", menuName = "Aircraft/Controls/New Stepped Control Profile")]
public class SteppedControlProfile : ControlSurfaceProfile
{
    public DetentProfile detentProfile;
}

[CreateAssetMenu(fileName = "BinaryControlProfile", menuName = "Aircraft/Controls/New Binary Control Profile")]
public class BinaryControlProfile : ControlSurfaceProfile
{
    public float closedAngle = 0f;
    public float openAngle = 60f;
}
