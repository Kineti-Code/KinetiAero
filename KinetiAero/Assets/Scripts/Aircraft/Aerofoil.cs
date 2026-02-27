using Assets.Scripts.Mathematics;
using UnityEngine;

public class Aerofoil : MonoBehaviour
{
    private Rigidbody rb;

    [Header("Physical Properties")]
    public float surfaceArea = 20f;
    public float oswaldEfficiency = 0.9f;
    public float parasiticDragCoefficient = 0.02f;

    [Header("Initial Launch")]
    public Vector3 launchVelocity = new Vector3(0, 5, 20);

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.linearVelocity = launchVelocity;
    }

    private void ApplyGravity()
    {
        rb.AddForce(AeroMath.GRAVITATIONAL_ACCELERATION * Vector3.down, ForceMode.Acceleration);
    }

    private void FixedUpdate()
    {
        if (rb == null) return;
        ApplyGravity();

        // 1. GET ENVIRONMENT DATA
        float altitude = transform.position.y;
        float rho = AeroMath.AtmosphericDensity(altitude);
        float temp = AeroMath.Temperature(altitude);

        // 2. GET KINEMATICS
        Vector3 velocityVec = rb.linearVelocity;
        float speed = velocityVec.magnitude;

        // Check for NaN or 0 speed to prevent math explosion
        if (float.IsNaN(speed) || speed < 0.1f) return;

        float aoa = AeroMath.AngleOfAttack(velocityVec, transform);
        float aspectRatio = AeroMath.AspectRatio(5f, surfaceArea);

        // 3. CALCULATE FORCES
        float q = AeroMath.DynamicPressure(speed, rho);
        float cl = 2f * Mathf.PI * (aoa * Mathf.Deg2Rad);
        cl = Mathf.Clamp(cl, -1.2f, 1.2f); // Safety clamp for stall

        float liftMag = AeroMath.Lift(q, surfaceArea, cl);
        Vector3 liftDir = Vector3.Cross(rb.linearVelocity, transform.right).normalized;
        Vector3 liftForce = liftDir * liftMag;

        float dragMag = AeroMath.Drag(q, surfaceArea, cl, aspectRatio, oswaldEfficiency, parasiticDragCoefficient);
        Vector3 dragForce = -velocityVec.normalized * dragMag;

        // 4. THE DEBUG MONITOR
        // This will print every frame. If numbers go crazy, you'll see exactly which one.
        Debug.Log($"[AERO DEBUG] Alt: {altitude:F1}m | Rho: {rho:F4} | AoA: {aoa:F1}° | Lift: {liftMag:F0}N | Drag: {dragMag:F0}N | Velocity: {rb.linearVelocity:F1}m/s");

        // 5. SAFETY CHECK: If force is insane, don't apply it!
        Vector3 totalForce = liftForce + dragForce;
        if (totalForce.magnitude > 1000000f || float.IsNaN(totalForce.x))
        {
            Debug.LogError($"!!! PHYSICS EXPLOSION PREVENTED !!! Total Force: {totalForce}");
            rb.linearVelocity = Vector3.zero; // Emergency stop
            return;
        }

        rb.AddForce(totalForce);

        // VISUAL DEBUG (Scene View only)
        Debug.DrawRay(transform.position, liftForce * 0.01f, Color.green);
        Debug.DrawRay(transform.position, dragForce * 0.01f, Color.red);
    }
}