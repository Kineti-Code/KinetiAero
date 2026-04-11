using Assets.Scripts.Aircraft.Aerodynamics.Airfoil;
using Assets.Scripts.Aircraft.Types.Static;
using UnityEngine;

public class WingAssembly : MonoBehaviour
{
    public WingAssemblyData assemblyReferences;

    [Header("Aerofoils")]
    public Airfoil MainWingFoil { get; private set; }
    public Airfoil AileronFoil { get; private set; }
    public Airfoil FlapFoil { get; private set; }
    public Airfoil SlatFoil { get; private set; }
    public Airfoil SpoilerFoil { get; private set; }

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

    private Airfoil GetAerofoil(GameObject airfoilParent)
    {
        if (airfoilParent == null) return null;
        return airfoilParent.GetComponent<Airfoil>();
    }

    public void Serialize(WingAssemblyData assemblyReferences)
    {
        this.assemblyReferences = assemblyReferences;
    }
}
