using Assets.Scripts.Mathematics;
using System.Collections.Generic;
using UnityEngine;

public interface IAircraftComponent
{
    public AerodynamicForce GetForce(AircraftState aircraftState, AtmosphericState atmosphericState, float normalDynamicPressure);
}

public struct AerodynamicForce
{
    public Vector3 force;
    public Vector3 position;

    public AerodynamicForce(Vector3 force, Vector3 position)
    {
        this.force = force;
        this.position = position;
    }

    public readonly override string ToString()
    {
        return $"Force: {force:F2} | " +
               $"Position: {position:F2}";
    }
}

[RequireComponent(typeof(Rigidbody))]
public class Aircraft : MonoBehaviour
{
    private Rigidbody rb;
    private IAircraftComponent[] aircraftComponents;

    [SerializeField] private Vector3 launchVelocity;

    [Header("Constants")]
    private const float MOVEMENT_THRESHOLD = 0.01f;
    private const float MAX_GFORCE = 981f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        aircraftComponents = GetComponentsInChildren<IAircraftComponent>();

        rb.linearVelocity = launchVelocity;
    }

    private void FixedUpdate()
    {
        ApplyGravity();

        AircraftState aircraftState = GetAircraftState();
        AtmosphericState atmosphericState = GetAtmosphericState(aircraftState);
        float normalDynamicPressure = AeroMath.DynamicPressure(aircraftState.velocity.magnitude, atmosphericState.rho);

        Vector3 totalForce = Vector3.zero;
        Vector3 totalTorque = Vector3.zero;

        foreach (IAircraftComponent component in aircraftComponents)
        {
            AerodynamicForce aeroForce = component.GetForce(aircraftState, atmosphericState, normalDynamicPressure);

            totalForce += aeroForce.force;

            Vector3 forceDistance = aeroForce.position - rb.worldCenterOfMass;
            totalTorque += Vector3.Cross(forceDistance, aeroForce.force);
        }

        totalForce = ClampForce(totalForce);

        rb.AddForce(totalForce);
        rb.AddTorque(totalTorque);
    }

    private AircraftState GetAircraftState()
    {
        float altitude = transform.position.y;
        Vector3 velocity = rb.linearVelocity;

        return new AircraftState(altitude, velocity);
    }

    private AtmosphericState GetAtmosphericState(AircraftState currentAircraftState)
    {
        float rho = AeroMath.AtmosphericDensity(currentAircraftState.altitude); // Rho stands for atmospheric pressure
        float speedOfSound = AeroMath.SpeedOfSound(currentAircraftState.altitude);
        float machNumber = AeroMath.MachNumber(currentAircraftState.velocity.magnitude, speedOfSound);

        return new AtmosphericState(rho, speedOfSound, machNumber);
    }

    private void ApplyGravity()
    {
        rb.AddForce(AeroMath.GRAVITY_FORCE * rb.mass);
    }

    private void ApplyForce(AerodynamicForce aeroForce)
    {
        rb.AddForceAtPosition(ClampForce(aeroForce.force), aeroForce.position);
    }

    private Vector3 ClampForce(Vector3 rawForce)
    {
        Vector3 safeForce = rawForce;

        float aeroForceMagnitude = safeForce.magnitude;
        float gForce = aeroForceMagnitude / rb.mass;

        if (gForce > MAX_GFORCE)
        {
            Debug.LogWarning(">100G-forces experienced. Force too high for current mass!");
            safeForce = Vector3.ClampMagnitude(safeForce, rb.mass * MAX_GFORCE);
        }

        return safeForce;
    }
}
