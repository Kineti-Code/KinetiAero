using Assets.Scripts.Physical.Control.ControlSurfaces;
using Assets.Scripts.Types.Static;
using UnityEngine;

public class Slat : MonoBehaviour
{
    private SlatData slatData;
    private LinearControlSurface surface;
    private WingAssembly parentWing;

    private void Awake()
    {
        surface = GetComponentInParent<LinearControlSurface>();
        parentWing = GetComponentInParent<WingAssembly>();

        if (surface != null) surface.OnSurfaceMoved += UpdateWingPhysics;
    }

    private void UpdateWingPhysics(float normalizedValue)
    {
        if (parentWing == null) return;

        parentWing.AoASlatOffset = normalizedValue * slatData.maxStallOffset;
    }

    public void Serialize(SlatData slatData)
    {
        this.slatData = slatData;
    }
}
