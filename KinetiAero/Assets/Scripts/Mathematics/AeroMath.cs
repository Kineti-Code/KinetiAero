using UnityEngine;

namespace Assets.Scripts.Mathematics
{
    /// <summary>
    /// Static class containing aerospace constants and calculations for use in the simulator.
    /// </summary>
    public static class AeroMath
    {
        #region Constants

        /// <summary>
        /// Earth's gravitational constant in m/s^2
        /// </summary>
        public const float GRAVITATIONAL_ACCELERATION = 9.80665f;

        /// <summary>
        /// The adiabatic index is the ratio of a gas's heat capacity at constant pressure to
        /// it's heat capacity at constant volume. It is also called the heat capacity ratio, 
        /// ratio of specific heats, or Laplace's coefficient.
        /// </summary>
        public const float ADIABATIC_INDEX = 1.4f;

        /// <summary>
        /// Atmospheric density at sea level in kg/m^3
        /// </summary>
        public const float SEA_LEVEL_ATMOSPHERIC_DENSITY = 1.225f;

        /// <summary>
        /// Atmospheric pressure at sea level in Pascals (Pa).
        /// </summary>
        public const float SEA_LEVEL_PRESSURE = 101325f;

        /// <summary>
        /// Standard temperature at sea level in Kelvin (K).
        /// </summary>
        public const float SEA_LEVEL_TEMPERATURE = 288.15f;

        /// <summary>
        /// Approximation for how much temperature decreases by per meter of altitude gained. Measured in K/m.
        /// </summary>
        public const float TEMPERATURE_LAPSE_RATE = 0.0065f;

        /// <summary>
        /// The molar mass of dry air in kg/mol.
        /// </summary>
        public const float MOLAR_MASS_AIR = 0.0289644f;

        /// <summary>
        /// The universal gas constant in Joules per Kelvin per mole (J/K/m).
        /// </summary>
        public const float UNIVERSAL_GAS_CONSTANT = 8.31445f;

        /// <summary>
        /// Represents the specific gas constant of air as the quotient of the universal gas constant and dry air's molar mass.
        /// </summary>
        public const float AIR_SPECIFIC_GAS_CONSTANT = UNIVERSAL_GAS_CONSTANT / MOLAR_MASS_AIR;

        /// <summary>
        /// Exponent used in the pressure equation (gM/RL).
        /// </summary>
        public const float PRESSURE_EXPONENT = (GRAVITATIONAL_ACCELERATION * MOLAR_MASS_AIR) / (UNIVERSAL_GAS_CONSTANT * TEMPERATURE_LAPSE_RATE);

        

        #endregion

        #region Atmosphere & Environment

        /// <summary>
        /// Calculates temperature delta in Kelvin (K). This is an approximation for how much temperature
        /// has decreased by after gaining a certain amount of altitude. It is calculated by lapse rate * altitude.
        /// </summary>
        /// <remarks>
        /// This is used to calculate temperature and pressure.
        /// </remarks>
        /// <param name="altitude">Current altitude (m).</param>
        /// <returns>Temperature delta in Kelvin (K).</returns>
        public static float TemperatureDelta(float altitude)
        {
            return TEMPERATURE_LAPSE_RATE * altitude;
        }

        /// <summary>
        /// Calculates the temperature (K) at a given altitude.
        /// </summary>
        /// <remarks>
        /// Uses an approximation involving temperature lapse rate for the purposes of the simulation.
        /// </remarks>
        /// <param name="altitude">Current altitude in meters (m).</param>
        /// <returns>Temperature at the current altitude in Kelvin (K).</returns>
        public static float Temperature(float altitude)
        {
            float temp = SEA_LEVEL_TEMPERATURE - TemperatureDelta(altitude);
            return Mathf.Max(temp, 0.1f); // Since this is in Kelvin keep temperature above absolute zero
        }

        /// <summary>
        /// Returns the current static pressure (Pa) at a specific altitude.
        /// </summary>
        /// <remarks>
        /// Uses an approximation for temperature involving a temperature lapse rate.
        /// </remarks>
        /// <param name="altitude">Current altitude in meters (m).</param>
        /// <returns>Current pressure in Pascals (Pa).</returns>
        public static float Pressure(float altitude)
        {
            float baseValue = 1 - (TemperatureDelta(altitude) / (SEA_LEVEL_TEMPERATURE));
            baseValue = Mathf.Max(baseValue, 0f);

            return SEA_LEVEL_PRESSURE * Mathf.Pow(baseValue, PRESSURE_EXPONENT);
        }

        /// <summary>
        /// Calculates atmospheric density (kg/m^3) using altitude.
        /// </summary>
        /// <remarks>
        /// This calculates the density using the pressure and temperature methods.
        /// </remarks>
        /// <param name="altitude">Current altitude in meters (m).</param>
        /// <returns>Current atmospheric density in kilograms per meter cubed.</returns>
        public static float AtmosphericDensity(float altitude)
        {
            float pressure = Pressure(altitude);
            float temperature = Temperature(altitude);

            return pressure / (AIR_SPECIFIC_GAS_CONSTANT * temperature);
        }

        /// <summary>
        /// Calculates the speed of sound in air (m/s).
        /// </summary>
        /// <param name="altitude">Current aircraft altitude (m).</param>
        /// <returns>Speed of sound at current aircraft altitude in meters per second.</returns>
        public static float SpeedOfSound(float altitude)
        {
            float temperature = Temperature(altitude);
            return Mathf.Sqrt(ADIABATIC_INDEX * AIR_SPECIFIC_GAS_CONSTANT * temperature);
        }

        /// <summary>   
        /// Calculates the mach number based on velocity and current speed of sound.
        /// </summary>
        /// <param name="velocity">Velocity of the aircraft.</param>
        /// <param name="speedOfSound">Speed of sound at the current altitude (use speed of sound method).</param>
        /// <returns>Mach number (1 means aircraft is moving at the speed of sound).</returns>
        public static float MachNumber(float velocity, float speedOfSound)
        {
            return velocity / speedOfSound;
        }

        #endregion

        #region Geometry & Planes

        /// <summary>
        /// Calculates the area of a wing using its span and chord length.
        /// </summary>
        /// <param name="wingSpan">The distance from one wingtip to the other in meters. Must be greater than zero.</param>
        /// <param name="meanAerodynamicChord">The MAC of the wing in meters. Must be greater than zero.</param>
        /// <returns>Wing area in meters^2.</returns>
        public static float Area(float wingSpan, float meanAerodynamicChord)
        {
            return wingSpan * meanAerodynamicChord;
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
        /// Calculates the average velocity of air over the wing based on it's wing sweep angle.
        /// </summary>
        /// <param name="velocity">Velocity of the aircraft in m/s.</param>
        /// <param name="wingsweepAngle">Wingsweep angle in degrees.</param>
        /// <returns>Velocity of air flowing over the wing.</returns>
        public static float WingsweepVelocity(float velocity, float wingsweepAngle)
        {
            float cosSweep = Mathf.Cos(wingsweepAngle * Mathf.Deg2Rad);
            return velocity * cosSweep * cosSweep;
        }

        #endregion

        #region Kinematics (Angles)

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

        /// <summary>
        /// Calculates side-slip angle (Beta) of an object.
        /// Can calculate horizontal forces on vertical stabilizers (Rudders).
        /// </summary>
        /// <param name="relativeVelocity">Local velocity of the object rigidbody.</param>
        /// <param name="transform">Transform of the object.</param>
        /// <returns>Side-slip angle in degrees.</returns>
        public static float SideSlipAngle(Vector3 relativeVelocity, Transform transform)
        {
            Vector3 localAirspeed = transform.InverseTransformDirection(relativeVelocity);

            // x is horizontal, z is forward.
            // Tells how much air is hitting the side of the tail fin.
            return Mathf.Atan2(localAirspeed.x, localAirspeed.z) * Mathf.Rad2Deg;
        }

        #endregion

        #region Aerodynamic Coefficients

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
        /// Calculates how much lift coefficient changes as a result of wing deflection.
        /// This delta can be impacted by flaps, slats, or ailerons.
        /// </summary>
        /// <param name="deflectionAngle">How much this portion of the wing is deflected by. Usually -1 to 1 for wings and -30 to 30 degrees for flaps/slats.</param>
        /// <param name="effectiveness">Effectiveness of the deflection angle (usually 0.01 to 0.05 per degree).</param>
        /// <returns>How much lift coefficient should be modified by.</returns>
        public static float ControlSurfaceLiftDelta(float deflectionAngle, float effectiveness)
        {
            return deflectionAngle * effectiveness;
        }

        #endregion

        #region Force Calculations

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
        /// Gets lift force (N) based on dynamic pressure, surface area, & lift coefficient using
        /// the standard formula L = Pd * A * Cl * .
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
        /// Gets parasitic drag force (N) based on dynamic pressure, surface area, and drag coefficient using
        /// the standard formula L = 0.5 * ρ * v^2 * A * Cd.
        /// </summary>
        /// <param name="dynamicPressure">Dynamic pressure on the object in Pa (use dynamic pressure method).</param>
        /// <param name="surfaceArea">Surface area of the object.</param>
        /// <param name="parasiticDragCoefficient">Parasitic drag coefficient of the object</param>
        /// <returns>Parasitic drag force on the object in Newtons.</returns>
        public static float ParasiticDrag(float dynamicPressure, float surfaceArea, float parasiticDragCoefficient)
        {
            return ForceFromCoefficient(dynamicPressure, surfaceArea, parasiticDragCoefficient);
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
            return ForceFromCoefficient(dynamicPressure, surfaceArea, inducedDragCoefficient);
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
        /// Helper to get drag force based on dynamic pressure, surface area, and a coefficient.
        /// </summary>
        /// <param name="dynamicPressure">Dynamic pressure on the object in Pa (use dynamic pressure method).</param>
        /// <param name="surfaceArea">Surface area of the object.</param>
        /// <param name="coefficient">Drag coefficient being used (parasitic or induced).</param>
        /// <returns>Coefficient of drag.</returns>
        private static float ForceFromCoefficient(float dynamicPressure, float surfaceArea, float coefficient)
        {
            return dynamicPressure * surfaceArea * coefficient;
        }

        #endregion
    }
}
