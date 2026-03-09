using Assets.Scripts.Aircraft.Aerodynamics;
using UnityEngine;

[CreateAssetMenu(fileName = "Airfoil Profile", menuName = "Aircraft/New Airfoil Profile")]
public class AirfoilProfile : ScriptableObject
{
    public AnimationCurve liftCurve;
    public float criticalMachOffset;
}
