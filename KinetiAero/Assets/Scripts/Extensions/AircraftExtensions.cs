using Assets.Scripts.Physical.Aircraft;
using Assets.Scripts.Types;
using UnityEngine;

public static class AircraftExtensions
{
    public static GameObject AddAeroMesh(this GameObject obj, Mesh mesh, Material material = null)
    {
        Material finalMat = material != null ? material : Resources.Load<Material>("DefaultMaterial");

        obj.AddComponent<MeshFilter>().mesh = mesh;
        obj.AddComponent<MeshRenderer>().material = finalMat;

        return obj;
    }

    public static GameObject AddAerofoil(this GameObject obj, AirfoilData data)
    {
        obj.AddComponent<Airfoil>().Serialize(data);
        return obj;
    }

    public static GameObject AddFuselage(this GameObject obj, FuselageData data)
    {
        obj.AddComponent<Fuselage>().Serialize(data);
        return obj;
    }

    public static GameObject AddSlat(this GameObject obj, SlatData data)
    {
        obj.AddComponent<Slat>().Serialize(data);
        return obj;
    }
}