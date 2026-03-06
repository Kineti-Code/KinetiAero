using Assets.Scripts.Aircraft.Aerodynamics;
using UnityEngine;

[CreateAssetMenu(fileName = "Airfoil Profile", menuName = "Aircraft/New Airfoil Profile")]
public class AirfoilProfile : ScriptableObject
{
    public Aerofoil.AerofoilOrientation orientation;
    public AnimationCurve liftCurve;

    public float wingSweepAngle;
    public float thicknessRatio;
    public float criticalMachOffset;
}
