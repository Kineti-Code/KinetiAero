using Assets.Scripts.Aircraft.Aerodynamics;
using Assets.Scripts.Aircraft.Types.Static;
using UnityEngine;

public class WingAssembly : MonoBehaviour
{
    public WingAssemblyData assemblyReferences;

    [Header("Aerofoils")]
    public Aerofoil MainWingFoil { get; private set; }
    public Aerofoil AileronFoil { get; private set; }
    public Aerofoil FlapFoil { get; private set; }
    public Aerofoil SlatFoil { get; private set; }
    public Aerofoil SpoilerFoil { get; private set; }

    [Header("Modifiers")]
    private float aoaSlatOffset;
    public float AoASlatOffset
    {
        get => aoaSlatOffset;
        set
        {
            aoaSlatOffset = value;
            if (MainWingFoil != null) MainWingFoil.ChangeAoAOffset(aoaSlatOffset);
        }
    }

    private void Awake()
    {
        MainWingFoil = GetAerofoil(assemblyReferences.mainWing);
        AileronFoil = GetAerofoil(assemblyReferences.aileron);
        FlapFoil = GetAerofoil(assemblyReferences.flaps);
        SlatFoil = GetAerofoil(assemblyReferences.slats);
        SpoilerFoil = GetAerofoil(assemblyReferences.spoilers);
    }

    private Aerofoil GetAerofoil(GameObject airfoilParent)
    {
        if (airfoilParent == null) return null;
        return airfoilParent.GetComponent<Aerofoil>();
    }

    public void Serialize(WingAssemblyData assemblyReferences)
    {
        this.assemblyReferences = assemblyReferences;
    }
}
