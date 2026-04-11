using Assets.Scripts.Physical.Aircraft;
using Assets.Scripts.Types.Static;
using UnityEngine;

public static class AircraftExtensions
{
    public static GameObject AddAerofoil(this GameObject obj, AirfoilData data)
    {
        var aerofoil = obj.AddComponent<Airfoil>();
        aerofoil.Serialize(data);
        return obj;
    }

    public static GameObject AddFuselage(this GameObject obj, FuselageData data)
    {
        var fuselage = obj.AddComponent<Fuselage>();
        fuselage.Serialize(data);
        return obj;
    }

    public static GameObject AddSlat(this GameObject obj, SlatData data)
    {
        var slat = obj.AddComponent<Slat>();
        slat.Serialize(data);
        return obj;
    }
}