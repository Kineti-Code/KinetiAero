using Assets.Scripts.Aircraft.Aerodynamics;
using System.Collections;
using UnityEngine;

public class ControlSurface : MonoBehaviour
{
    [SerializeField] private ControlSurfaceProfile profile;
    [SerializeField] private bool reverse;
    private AircraftController controller;

    private Vector3 OrientationAxis => profile.orientation == Aerofoil.AerofoilOrientation.Horizontal ? Vector3.right : Vector3.up;

    private Coroutine rotationRoutine;

    private void Awake()
    {
        controller = GetComponentInParent<AircraftController>();
        controller.OnControlChanged += SetOrientation;
    }

    // TODO: Change rotation name and how it works because it just gives a percentage between the min and max
    private void SetOrientation(string channel, float rotation)
    {
        if (channel != profile.channel) return;

        switch (profile.mappingType)
        {
            case ControlMappingType.Linear:
                StartRotation(rotation);
                break;

            case ControlMappingType.Stepped:
                StartRotation(profile.steps[(int)rotation]);
                break;

            case ControlMappingType.Binary:
                if (rotation > 0) StartRotation(profile.bounds.y);
                else StartRotation(profile.bounds.x);
                break;
        }
    }

    private void StartRotation(float rotation)
    {
        float clampedRotation = Mathf.Clamp(rotation, profile.bounds.x, profile.bounds.y);

        if (rotationRoutine != null) StopCoroutine(rotationRoutine);
        rotationRoutine = StartCoroutine(Rotate(clampedRotation));
    }

    private IEnumerator Rotate(float targetRotation)
    {
        Vector3 endingRotation = targetRotation * OrientationAxis;

        while (true)
            transform.rotation = Quaternion.Euler(Vector3.MoveTowards(transform.eulerAngles, endingRotation, profile.travelSpeed * Time.deltaTime));
    }
}
