using System;
using UnityEngine;

[CreateAssetMenu(fileName = "Airfoil Blueprints", menuName = "Aircraft/New Airfoil Blueprints")]
public class AirfoilBlueprints : ScriptableObject
{
    public AirfoilGeometryData[] geometryData;
    public AirfoilPhysicsData[] physicsData;
    public AeroDefinition[] aeroDefinition;
}
