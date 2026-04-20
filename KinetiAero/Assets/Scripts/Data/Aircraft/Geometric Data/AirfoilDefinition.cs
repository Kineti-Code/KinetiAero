using System;
using UnityEngine;

[CreateAssetMenu(fileName = "Airfoil Definition", menuName = "Aircraft/New Airfoil Definition")]
public class AirfoilDefinition : ScriptableObject
{
    public AeroBlueprint[] aeroBlueprints;
    [HideInInspector] public AeroDefinition[] aeroDefinition;
}
