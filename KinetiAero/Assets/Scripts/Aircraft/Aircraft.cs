using Assets.Scripts.Mathematics;
using System.Collections.Generic;
using UnityEngine;

public interface IAircraftComponent
{
    public AerodynamicForce GetForce(AircraftState aircraftState, AtmosphericState atmosphericState, float normalDynamicPressure);
}

public interface IAeroDebug
{
    public bool ShowDebugLogs { get; set; }
    public bool ShowDebugGizmos { get; set; }
    public float GizmoScale { get; set; }
    public DebugData DebugData { get; set; }
    public void LogForces(DebugData debugData);
    public void DrawGizmos(AerodynamicForce totalAeroforce);
}

[RequireComponent(typeof(Rigidbody))]
public class Aircraft : AircraftBase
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

        AerodynamicForce totalAeroForce = new();

        foreach (IAircraftComponent component in aircraftComponents)
        {
            AerodynamicForce aeroForce = component.GetForce(aircraftState, atmosphericState, normalDynamicPressure);
            totalAeroForce += aeroForce;
        }

        Vector3 totalForce = ClampForce(totalAeroForce.ForceSummation());
        Vector3 totalTorque = Vector3.Cross(totalAeroForce.position - rb.worldCenterOfMass, totalForce);

        rb.AddForce(totalForce);
        rb.AddTorque(totalTorque);

        DebugData = new DebugData(
            AeroMath.AngleOfAttack(rb.linearVelocity, transform),
            atmosphericState.mach,
            rb.linearVelocity,
            totalAeroForce
        );
    }

    // Use debug data instead of aerodynamic forces
    public override void DrawGizmos(AerodynamicForce aeroForce)
    {
        base.DrawGizmos(aeroForce);

        // Draw velocity
        Gizmos.color = Color.yellow;
        Gizmos.DrawRay(aeroForce.position, GizmoScale * rb.linearVelocity);

        // Draw gravity
        Gizmos.color = Color.green;
        Gizmos.DrawRay(aeroForce.position, GizmoScale * rb.mass * AeroMath.GRAVITY_FORCE);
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
