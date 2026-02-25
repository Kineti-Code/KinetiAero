using UnityEngine;

/// <summary>
/// Static class containing aerospace constants and calculations for use in the simulator.
/// </summary>
public static class AeroMath
{
    /// <summary>
    /// Earth's gravitational constant in m/s^2
    /// </summary>
    public const float STANDARD_GRAVITY = 9.80665f;

    /// <summary>
    /// Atmospheric pressure at sea level in kg/m^3
    /// </summary>
    public const float ATMOSPHERIC_PRESSURE = 1.225f;

    /// <summary>
    /// Scale height of air density in the atmosphere. Measured in meters.
    /// </summary>
    public const float SCALE_HEIGHT = 8500f;

    /// <summary>
    /// Gets the atmospheric density at a given altitude using an exponential decay model.
    /// </summary>
    /// <param name="altitude">Current altitude of the object.</param>
    /// <returns>Atmospheric density.</returns>
    public static float AtmosphericDensity(float altitude)
    {
        return ATMOSPHERIC_PRESSURE * Mathf.Exp(-altitude / SCALE_HEIGHT);
    }

    /// <summary>
    /// Calculates the area of a wing using its span and chord length.
    /// </summary>
    /// <param name="wingSpan">The distance from one wingtip to the other in meters. Must be greater than zero.</param>
    /// <param name="wingChord">The width of the wing at its widest point in meters. Must be greater than zero.</param>
    /// <returns>Wing area in meters^2.</returns>
    public static float Area(float wingSpan, float wingChord)
    {
        return wingSpan * wingChord;
    }

    /// <summary>
    /// Gets wing aspect ratio based on wingspan and area.
    /// Calculated with wingspan^2 / area.
    /// </summary>
    /// <param name="wingSpan">Wingspan in meters.</param>
    /// <param name="area">Area in meters squared.</param>
    /// <returns>Wing aspect ratio.</returns>
    public static float AspectRatio(float wingSpan, float area)
    {
        return (wingSpan * wingSpan) / area;
    }

    /// <summary>
    /// Gets induced drag coefficient of an object based on its lift coefficient, aspect ratio, and Oswald efficiency number.
    /// Uses formula Cd = CL^2 / (pi * AR * oswaldEfficiency).
    /// </summary>
    /// <param name="liftCoefficient">Lift coefficient of the object.</param>
    /// <param name="aspectRatio">Aspect ratio of the wing</param>
    /// <param name="oswaldEfficiency"></param>
    /// <returns></returns>
    public static float InducedDragCoefficient(float liftCoefficient, float aspectRatio, float oswaldEfficiency)
    {
        return (liftCoefficient * liftCoefficient) / (Mathf.PI * aspectRatio * oswaldEfficiency);
    }

    /// <summary>
    /// Calculates dynamic pressure (Pa) from velocity and air density.
    /// Dynamic pressure is 0.5 * velocity^2 * air density.
    /// </summary>
    /// <param name="velocity">Velocity of the object.</param>
    /// <param name="airDensity">Air density.</param>
    /// <returns>Dynamic pressure in Pascals.</returns>
    public static float DynamicPressure(float velocity, float airDensity)
    {
        return 0.5f * velocity * velocity * airDensity;
    }

    /// <summary>
    /// Gets lift force (N) based on dynamic pressure, surface area, and lift coefficient using
    /// the standard formula L = Pd * A * Cl.
    /// </summary>
    /// <param name="dynamicPressure">Dynamic pressure on the object in Pa (use dynamic pressure method).</param>
    /// <param name="surfaceArea">Surface area of the object in m^2.</param>
    /// <param name="liftCoefficient">Lift coefficient of the object</param>
    /// <returns>Lift force produced by the object in Newtons.</returns>
    public static float Lift(float dynamicPressure, float surfaceArea, float liftCoefficient)
    {
        return dynamicPressure * surfaceArea * liftCoefficient;
    }

    /// <summary>
    /// Gets parasitic drag force (N) based on velocity, air density, surface area, and drag coefficient using
    /// the standard formula L = 0.5 * ρ * v^2 * A * Cd.
    /// </summary>
    /// <param name="dynamicPressure">Dynamic pressure on the object in Pa (use dynamic pressure method).</param>
    /// <param name="surfaceArea">Surface area of the object.</param>
    /// <param name="parasiticDragCoefficient">Parasitic drag coefficient of the object</param>
    /// <returns>Parasitic drag force on the object in Newtons.</returns>
    public static float ParasiticDrag(float dynamicPressure, float surfaceArea, float parasiticDragCoefficient)
    {
        return dynamicPressure * surfaceArea * parasiticDragCoefficient;
    }

    /// <summary>
    /// Calculates induced drag of a wing (N). This is the drag created as a result of lift produced by the wing.
    /// Calculated with 0.5 * air density * velocity^2 * wing area * drag coefficient.
    /// </summary>
    /// <param name="dynamicPressure">Dynamic pressure on the object in Pa (use dynamic pressure method).</param>
    /// <param name="surfaceArea">Area of the wing in m^2.</param>
    /// <param name="inducedDragCoefficient">Induced drag coefficient of the wing (use induced drag coefficient method).</param>
    /// <returns>Induced drag produced by the wing in Newtons.</returns>
    public static float InducedDrag(float dynamicPressure, float surfaceArea, float inducedDragCoefficient)
    {
        return dynamicPressure * surfaceArea * inducedDragCoefficient;
    }

    /// <summary>
    /// Gets sum of parasitic and induced drag (N).
    /// </summary>
    /// <param name="dynamicPressure">Dynamic pressure on the object in Pa (use dynamic pressure method).</param>
    /// <param name="surfaceArea">Area of the wing in m^2.</param>
    /// <param name="liftCoefficient">Lift coefficient of the object.</param>
    /// <param name="aspectRatio">Aspect ratio of the wing</param>
    /// <param name="oswaldEfficiency"></param>
    /// <param name="parasiticDragCoefficient">Parasitic drag coefficient of the wing.</param>
    /// <returns>Drag force that should be applied to the object in Newtons.</returns>
    public static float Drag(float dynamicPressure, float surfaceArea, float liftCoefficient, float aspectRatio, float oswaldEfficiency, float parasiticDragCoefficient)
    {
        float parasiticDrag = ParasiticDrag(dynamicPressure, surfaceArea, parasiticDragCoefficient);

        float inducedDragCoefficient = InducedDragCoefficient(liftCoefficient, aspectRatio, oswaldEfficiency);
        float inducedDrag = InducedDrag(dynamicPressure, surfaceArea, inducedDragCoefficient);

        return parasiticDrag + inducedDrag;
    }

    /// <summary>
    /// Calculates angle of attack of an object.
    /// </summary>
    /// <param name="relativeVelocity">Local velocity of the object rigidbody.</param>
    /// <param name="transform">Transform of the object.</param>
    /// <returns>Angle of attack in degrees.</returns>
    public static float AngleOfAttack(Vector3 relativeVelocity, Transform transform)
    {
        // Converts the global velocity to local coordinates of the wing.
        // Shows how much air hits from front vs bottom to find angle of attack.
        Vector3 localAirspeed = transform.InverseTransformDirection(relativeVelocity);

        // Arc Tangent (-y/x) finds angle of attack in radians
        // -localAirspeed.y because negative airspeed in the y direction means air is hitting from bottom, so angle of attack increases.
        // Multiply by radtodeg to convert to degrees for other calculations.
        float aoa = Mathf.Atan2(-localAirspeed.y, localAirspeed.z) * Mathf.Rad2Deg;

        return aoa;
    }
}
