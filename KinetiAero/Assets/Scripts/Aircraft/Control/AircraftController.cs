using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Aircraft))]
public class AircraftController : MonoBehaviour
{
    [SerializeField] private InputActionAsset aircraftControls;
}
