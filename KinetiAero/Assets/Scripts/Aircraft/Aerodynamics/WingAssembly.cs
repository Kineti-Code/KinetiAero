using Assets.Scripts.Aircraft.Aerodynamics;
using UnityEngine;

public class WingAssembly : MonoBehaviour
{
    [Header("References")]
    [field: SerializeField] public GameObject MainWing { get; private set; }
    [field: SerializeField] public GameObject Aileron { get; private set; }
    [field: SerializeField] public GameObject Flaps { get; private set; }
    [field: SerializeField] public GameObject Slats { get; private set; }
    [field: SerializeField] public GameObject Spoilers { get; private set; }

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
        MainWingFoil = GetAerofoil(MainWing);
        AileronFoil = GetAerofoil(Aileron);
        FlapFoil = GetAerofoil(Flaps);
        SlatFoil = GetAerofoil(Slats);
        SpoilerFoil = GetAerofoil(Spoilers);
    }

    private Aerofoil GetAerofoil(GameObject airfoilParent)
    {
        if (airfoilParent == null) return null;
        return airfoilParent.GetComponent<Aerofoil>();
    }
}
