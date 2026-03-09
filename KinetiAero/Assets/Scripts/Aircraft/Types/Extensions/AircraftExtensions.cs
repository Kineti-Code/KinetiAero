using Assets.Scripts.Aircraft.Aerodynamics;
using Assets.Scripts.Aircraft.Types.Static;
using UnityEngine;

public static class AircraftExtensions
{
    public static GameObject AddAerofoil(this GameObject obj, AirfoilData data)
    {
        var aerofoil = obj.AddComponent<Aerofoil>();
        aerofoil.Serialize(data);
        return obj;
    }

    public static GameObject AddSlat(this GameObject obj, SlatData data)
    {
        var slat = obj.AddComponent<Slat>();
        slat.Serialize(data);
        return obj;
    }
}