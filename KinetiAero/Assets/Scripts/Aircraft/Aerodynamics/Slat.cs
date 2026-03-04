using UnityEngine;

public class Slat : MonoBehaviour
{
    [Tooltip("Maximum amount the slat can increase the maximum wing angle of attack by.")]
    [SerializeField] private float maxStallOffset = 10f;

    private ControlSurface surface;
    private WingAssembly parentWing;

    private void Awake()
    {
        surface = GetComponentInParent<ControlSurface>();
        parentWing = GetComponentInParent<WingAssembly>();

        if (surface != null) surface.OnSurfaceMoved += UpdateWingPhysics;
    }

    private void UpdateWingPhysics(float normalizedValue)
    {
        if (parentWing == null) return;

        parentWing.AoASlatOffset = normalizedValue * maxStallOffset;
    }
}
