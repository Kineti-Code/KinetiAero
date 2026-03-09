using Assets.Scripts.Aircraft.Aerodynamics;
using Assets.Scripts.Aircraft.Data.AircraftProfiles;
using Assets.Scripts.Aircraft.Types.Static;
using System;
using System.Collections;
using UnityEngine;

// TODO: Divide this into base class and child classes for different types of surfaces (linear, step, binary)
public class ControlSurface : MonoBehaviour
{
    [SerializeField] private ControlSurfaceData surfaceData;

    private AircraftController controller;
    private Vector3 realBounds;
    private Coroutine rotationRoutine;
    public event Action<float> OnSurfaceMoved;

    private void Awake()
    {
        if (surfaceData.surfaceProfile == null) return;

        controller = GetComponentInParent<AircraftController>();

        if (surfaceData.surfaceProfile.mappingType != ControlMappingType.Stepped) SetRealBounds();

        controller.OnControlChanged += SetOrientation;
    }

    public void Serialize(ControlSurfaceData surfaceData)
    {
        this.surfaceData = surfaceData;
    }

    private void SetRealBounds()
    {
        if (surfaceData.reverse) realBounds = new Vector2(surfaceData.surfaceProfile.bounds.y, surfaceData.surfaceProfile.bounds.x);
        else realBounds = surfaceData.surfaceProfile.bounds;
    }

    // TODO: Change rotation name and how it works because it just gives a percentage between the min and max
    private void SetOrientation(string channel, float normalizedRotation)
    {
        if (channel != surfaceData.surfaceProfile.channel) return;

        float targetAngle = 0;

        switch (surfaceData.surfaceProfile.mappingType)
        {
            case ControlMappingType.Linear:
                targetAngle = GetRotation(normalizedRotation);
                break;

            case ControlMappingType.Stepped:
                int index = Mathf.RoundToInt(normalizedRotation * (surfaceData.surfaceProfile.detentProfile.detents.Length - 1));
                index = Mathf.Clamp(index, 0, surfaceData.surfaceProfile.detentProfile.detents.Length - 1);
                targetAngle = surfaceData.surfaceProfile.detentProfile.detents[index];
                break;

            case ControlMappingType.Binary:
                if (normalizedRotation > 0.1) targetAngle = realBounds.y;
                else targetAngle = realBounds.x;
                break;
        }

        StartRotation(targetAngle);
    }

    private float GetRotation(float normalizedRotation)
    {
        return Mathf.Lerp(realBounds.x, realBounds.y, normalizedRotation);
    }

    private float GetNormalizedRotation(float currentRawAngle)
    {
        float min, max;

        if (surfaceData.surfaceProfile.mappingType == ControlMappingType.Stepped)
        {
            min = surfaceData.surfaceProfile.detentProfile.detents[0];
            max = surfaceData.surfaceProfile.detentProfile.detents[^1];
        }
        else
        {
            // Use the raw bounds from the profile
            min = realBounds.x;
            max = realBounds.y;
        }

        // Unclamped InverseLerp allows for reflex/over-extension values since physics might need that at somepoint idk
        if (Mathf.Approximately(min, max)) return 0;
        return (currentRawAngle - min) / (max - min);
    }

    private void StartRotation(float rotation)
    {
        if (rotationRoutine != null) StopCoroutine(rotationRoutine);
        rotationRoutine = StartCoroutine(Rotate(rotation));
    }

    private IEnumerator Rotate(float targetAngle)
    {
        // We track the CURRENT local angle on our specific axis
        float currentAngle = surfaceData.surfaceProfile.orientation == Aerofoil.AerofoilOrientation.Horizontal
                             ? transform.localEulerAngles.x
                             : transform.localEulerAngles.y;

        // Unity's eulerAngles often wrap (e.g., -10 becomes 350). 
        // This helper ensures we stay in a clean -180 to 180 range.
        if (currentAngle > 180) currentAngle -= 360;

        while (Mathf.Abs(currentAngle - targetAngle) > 0.01f)
        {
            currentAngle = Mathf.MoveTowards(currentAngle, targetAngle, surfaceData.surfaceProfile.travelSpeed * Time.deltaTime);

            // Apply only to the correct LOCAL axis
            if (surfaceData.surfaceProfile.orientation == Aerofoil.AerofoilOrientation.Horizontal)
                transform.localRotation = Quaternion.Euler(currentAngle, 0, 0);
            else
                transform.localRotation = Quaternion.Euler(0, currentAngle, 0);

            OnSurfaceMoved?.Invoke(GetNormalizedRotation(targetAngle));
            yield return null;
        }

        // Final snap to target
        if (surfaceData.surfaceProfile.orientation == Aerofoil.AerofoilOrientation.Horizontal)
            transform.localRotation = Quaternion.Euler(targetAngle, 0, 0);
        else
            transform.localRotation = Quaternion.Euler(0, targetAngle, 0);

        rotationRoutine = null;
    }
}
