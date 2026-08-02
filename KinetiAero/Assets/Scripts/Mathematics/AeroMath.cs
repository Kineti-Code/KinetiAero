using Assets.Scripts.Data.Aircraft.Geometry;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Rendering.DebugUI;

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
        /// Vector representation of the force of gravity.
        /// </summary>
        public static Vector3 GRAVITY_FORCE = GRAVITATIONAL_ACCELERATION * Vector3.down;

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
        private static float Temperature(float altitude)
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
        private static float Pressure(float altitude)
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

        /// <summary>
        /// Calculates critical mach number of an airfoil based on Korns Equation.
        /// Beyond this speed, shockwaves begin to form on the wing, reducing lift and increasing drag (wave drag).
        /// </summary>
        /// <param name="thicknessRatio">Wing thickness over the wing chord.</param>
        /// <param name="liftCoefficient">Lift coefficient of the airfoil.</param>
        /// <param name="wingSweepAngle">Wing sweep angle in degrees.</param>
        /// <param name="kornFactor">Korn factor of the wing (usually between 0.8 for basic wings and 1.05 for advanced supercritical airfoils).</param>
        /// <returns>Critical mach number of the airfoil.</returns>
        public static float WingCriticalMach(float thicknessRatio, float liftCoefficient, float wingSweepAngle, float kornFactor)
        {
            float mCritStraight = kornFactor - (Mathf.Abs(liftCoefficient) * 0.1f) - thicknessRatio;

            float cosSweep = Mathf.Max(Mathf.Cos(wingSweepAngle * Mathf.Deg2Rad), 0.1f);
            float mCrit = mCritStraight / Mathf.Sqrt(cosSweep);

            // Safety clamp because basically no airfoil will have critical mach number not between these two values
            return Mathf.Clamp(mCrit, 0.3f, 0.9f);
        }

        public static float BodyCriticalMach(float finenessRatio, float aoa, float offset)
        {
            // Higher fineness ratio (length / diameter) gives higher critical mach

            float baseMcrit = 0.85f - (1.0f / finenessRatio);

            float anglePenalty = Mathf.Abs(aoa) * 0.005f;

            float mCritBody = baseMcrit - anglePenalty;

            return Mathf.Clamp(mCritBody, 0.5f, 0.85f) + offset;
        }

        #endregion

        #region Geometry & Planes

        public static float MeanAerodynamicChord(float rootChord, float tipChord)
        {
            return (2f / 3f) * (rootChord + tipChord - (rootChord * tipChord / (rootChord + tipChord)));
        }

        /// <summary>
        /// Calculates the Planform Area of an aerodynamic surface using its span and average aerodynamic chord length.
        /// </summary>
        /// <param name="span">The distance from one tip to the other in meters. Must be greater than zero.</param>
        /// <param name="rootChord">The length of the wing at the root in meters. Must be greater than zero.</param>
        /// <param name="tipChord">The length of the wing at the tip in meters.</param>
        /// <returns>Wing Planform Area in meters^2.</returns>
        public static float PlanformArea(float span, float rootChord, float tipChord)
        {
            return PlanformArea(span, (rootChord + tipChord) * 0.5f);
        }

        /// <summary>
        /// Calculates the Planform Area of an aerodynamic surface using its span and average aerodynamic chord length.
        /// </summary>
        /// <param name="span">The distance from one tip to the other in meters. Must be greater than zero.</param>
        /// <param name="MAC">The mean aerodynamic chord of the wing in meters. Must be greater than zero.</param>
        /// <returns>Wing Planform Area in meters^2.</returns>
        public static float PlanformArea(float span, float MAC)
        {
            return span * MAC;
        }

        /// <summary>
        /// Gets wing aspect ratio based on wingspan and planformArea.
        /// Calculated with wingspan^2 / planformArea.
        /// </summary>
        /// <param name="wingSpan">Wingspan in meters.</param>
        /// <param name="planformArea">Planform area (2D area of top of the wing) in meters squared.</param>
        /// <returns>Wing aspect ratio.</returns>
        public static float AspectRatio(float wingSpan, float planformArea)
        {
            return (wingSpan * wingSpan) / planformArea;
        }

        public static float FinenessRatio(float length, float diameter)
        {
            return length / diameter;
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

        /// <summary>
        /// Calculates slope of lift curve in linear region.
        /// </summary>
        /// <param name="aspectRatio">Aspect ratio of the surface.</param>
        /// <param name="oswaldEfficiency">Oswald efficiency factor.</param>
        /// <param name="unit">Unit for the output angle (radians or degrees).</param>
        /// <returns>Slope of lift curve in linear region.</returns>
        public static float LiftSlope(float aspectRatio, float oswaldEfficiency, AngleUnit unit)
        {
            float C_l_alpha_2D = 2f * Mathf.PI;

            float denominator = 1f + C_l_alpha_2D / (aspectRatio * oswaldEfficiency * Mathf.PI);
            float liftSlopeRad = C_l_alpha_2D / denominator;

            return unit == AngleUnit.Radians ? liftSlopeRad : liftSlopeRad * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Calculates zero lift angle (lift coefficient of zero).
        /// </summary>
        /// <param name="maxCamberRatio">Maximum camber to chord ratio.</param>
        /// <param name="camberEffectivenessFactor">Camber effectiveness factor. Often notated as k_1.</param>
        /// <returns>Zero lift angle in degrees.</returns>
        public static float ZeroLiftAngle(float maxCamberRatio, float camberEffectivenessFactor)
        {
            return -Mathf.Clamp(camberEffectivenessFactor, 1f, 1.1f) * maxCamberRatio * 100f;
        }

        /// <summary>
        /// Calculates 3D stall angle of a wing/wing-segment.
        /// </summary>
        /// <param name="maxThicknessRatio">Maximum thickness to chord ratio.</param>
        /// <param name="maxCamberRatio">Maximum camber to chord ratio.</param>
        /// <param name="maxLiftCoefficient">Maximum lift coefficient.</param>
        /// <param name="segmentAspectRatio">Segment aspect ratio.</param>
        /// <param name="oswaldEfficiency">Oswald efficiency factor.</param>
        /// <returns>Stall angle in degrees.</returns>
        public static float StallAngle(float maxThicknessRatio, float maxCamberRatio, float maxLiftCoefficient, float segmentAspectRatio, float oswaldEfficiency)
        {
            float t = maxThicknessRatio > 1.0f ? maxThicknessRatio : maxThicknessRatio * 100f;
            float c = maxCamberRatio > 1.0f ? maxCamberRatio : maxCamberRatio * 100f;

            float stallAngle2D = 15f + ((t - 12f) / 2f) - ((c - 2f) / 4f);

            // Clamp the AR so it isn't too large for small subdivisions
            float effectiveAR = Mathf.Max(segmentAspectRatio, 5.0f);
            float inducedAoA = maxLiftCoefficient / (effectiveAR * oswaldEfficiency * Mathf.PI) * Mathf.Rad2Deg;

            return stallAngle2D + inducedAoA;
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
        /// <returns>The induced drag coefficient (C_Di).</returns>
        public static float InducedDragCoefficient(float liftCoefficient, float aspectRatio, float oswaldEfficiency)
        {
            return (liftCoefficient * liftCoefficient) / (Mathf.PI * aspectRatio * oswaldEfficiency);
        }

        /// <summary>
        /// Calculates wave drag coefficient of an object based on it's current mach number and the critical mach.
        /// </summary>
        /// <param name="machNumber">How fast the object is going relative to the local speed of sound.</param>
        /// <param name="criticalMach">Threshold where air flow over the wing exceeds Mach 1.</param>
        /// <returns>The wave drag coefficient.</returns>
        public static float WaveDragCoefficient(float machNumber, float criticalMach)
        {
            if (machNumber < criticalMach) return 0f;

            float mDiff = machNumber - criticalMach;
            return 20f * Mathf.Pow(mDiff, 4);
        }

        /// <summary>
        /// Calculates maximum lift coefficient.
        /// </summary>
        /// <remarks>
        /// Uses a semi-empirical formula based on a value of 1.6 for NACA 2412.
        /// </remarks>
        /// <param name="maxCamberRatio">Maximum camber to chord ratio.</param>
        /// <param name="maxThicknessRatio">Maximum thickness to chord ratio.</param>
        /// <returns>Maximum lift coefficient.</returns>
        public static float MaxLiftCoefficient(float maxCamberRatio, float maxThicknessRatio)
        {
            return 1.6f + ((maxCamberRatio - 2) / 10) + ((maxThicknessRatio - 12) / 50);
        }

        /// <summary>
        /// Calculates lift coefficient ~8 degrees after stall angle.
        /// </summary>
        /// <param name="maxLiftCoeffient">Maximum lift coefficient.</param>
        /// <param name="maxThicknessRatio">Maximum thickness to chord ratio.</param>
        /// <returns>Lift coefficient after initial stall.</returns>
        public static float PostStallLiftCoefficient(float maxLiftCoeffient, float maxThicknessRatio)
        {
            return maxLiftCoeffient * (0.5f + maxThicknessRatio);
        }

        // TODO: document ts
        public static float AileronControlEffectivenessDerivative(float oswaldEfficiency, WingGeometryData wing)
        {
            float wingAspectRatio = wing.AspectRatio;
            float wingPlanformArea = wing.PlanformArea;
            float wingSpan = wing.WingSpan;

            float liftCurveSlope = LiftSlope(wingAspectRatio, oswaldEfficiency, AngleUnit.Radians);
            float normalizationFactor = (2f * liftCurveSlope) / (wingPlanformArea * wingSpan);

            float controlEffectivenessMoment = 0f;

            foreach (AileronGeometryData aileron in wing.controlGeometryData.aileronData)
            {
                float localWingChord = wing.GetChordAtSpanPosition(aileron.Centroid);
                if (localWingChord <= 0f) continue;

                float chordRatio = aileron.chord / localWingChord;
                float aileronEffectivenessFactor = Mathf.Min(1.2f * Mathf.Sqrt(chordRatio), 0.6f);

                controlEffectivenessMoment += aileronEffectivenessFactor * aileron.Centroid * aileron.PlanformArea;
            }

            return 2f * normalizationFactor * controlEffectivenessMoment;
        }

        #endregion

        #region Force Calculations

        public static Vector3 ResolveForceVectors(Vector3 velocity, float liftMag, float dragMag, Vector3 surfaceNormal, Vector3 spanDirection)
        {
            Vector3 dragDir = -velocity.normalized;
            Vector3 liftDir = Vector3.Cross(dragDir, spanDirection).normalized;

            if (Vector3.Dot(liftDir, surfaceNormal) < 0)
                liftDir = -liftDir;

            Vector3 dragVector = dragDir * dragMag;
            Vector3 liftVector = liftDir * liftMag;

            Vector3 netForce = dragVector + liftVector;

            return netForce;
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

        public static float PressureCenterOffset(float angleOfAttack, float length)
        {
            float offset = angleOfAttack * Mathf.Deg2Rad * length * 0.25f;
            return Mathf.Clamp(offset, -length * 0.45f, length * 0.45f);
        }

        /// <summary>
        /// Gets lift force (N) based on dynamic pressure, surface planformArea, & lift coefficient using
        /// the standard formula L = Pd * A * Cl * .
        /// </summary>
        /// <param name="dynamicPressure">Dynamic pressure on the object in Pa (use dynamic pressure method).</param>
        /// <param name="surfaceArea">Surface planformArea of the object in m^2.</param>
        /// <param name="liftCoefficient">Lift coefficient of the object</param>
        /// <returns>Lift force produced by the object in Newtons.</returns>
        public static float Lift(float dynamicPressure, float surfaceArea, float liftCoefficient)
        {
            return dynamicPressure * surfaceArea * liftCoefficient;
        }

        /// <summary>
        /// Gets parasitic drag force (N) based on dynamic pressure, surface planformArea, and parasitic drag coefficient using
        /// the standard formula L = 0.5 * ρ * v^2 * A * Cd.
        /// </summary>
        /// <param name="dynamicPressure">Dynamic pressure on the object in Pa (use dynamic pressure method).</param>
        /// <param name="surfaceArea">Surface planformArea of the object.</param>
        /// <param name="parasiticDragCoefficient">Parasitic drag coefficient of the object</param>
        /// <returns>Parasitic drag force on the object in Newtons.</returns>
        public static float ParasiticDrag(float dynamicPressure, float surfaceArea, float parasiticDragCoefficient)
        {
            return ForceFromCoefficient(dynamicPressure, surfaceArea, parasiticDragCoefficient);
        }

        /// <summary>
        /// Gets parasitic drag force (N) of a fuselage based on dynamic pressure, frontal planformArea, side planformArea,
        /// parasitic drag coefficient, sideslip drag coefficient, and sideslip angle.
        /// This is calculated by finding the effective planformArea and effective drag coefficient
        /// of the fuselage at a given sideslip angle and then using the standard drag formula.
        /// </summary>
        /// <param name="dynamicPressure">Dynamic pressure on the fuselage in Pa (use dynamic pressure method).</param>
        /// <param name="frontalArea">Area of the front of the fuselage (m^2).</param>
        /// <param name="parasiticDragCoefficient">Parasitic drag coefficient of the fuselage.</param>
        /// <param name="sideArea">Area of the side of the fuselage (m^2)</param>
        /// <param name="sideslipDragCoefficient">Sideslip drag coefficient of the fuselage.</param>
        /// <param name="sideslipAngle">Angle of the fuselage relative to oncoming airflow.</param>
        /// <returns>Parasitic drag force on the fuselage in Newtons.</returns>
        public static float FuselageDrag(float dynamicPressure, float frontalArea, float parasiticDragCoefficient, float sideArea, float sideslipDragCoefficient, float sideslipAngle)
        {
            float sideslipAngleRad = sideslipAngle * Mathf.Deg2Rad;

            float effectiveArea = frontalArea * Mathf.Abs(Mathf.Cos(sideslipAngleRad))
                + sideArea * Mathf.Sin(Mathf.Abs(sideslipAngleRad));

            float effectiveDragCoefficient = Mathf.Lerp(parasiticDragCoefficient, sideslipDragCoefficient, Mathf.Sin(Mathf.Abs(sideslipAngleRad)));

            return ForceFromCoefficient(dynamicPressure, effectiveArea, effectiveDragCoefficient);
        }

        /// <summary>
        /// Calculates induced drag of a wing (N). This is the drag created as a result of lift produced by the wing.
        /// Calculated with 0.5 * air density * velocity^2 * wing planformArea * induced drag coefficient.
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
        /// Calculates wave drag (N) produced as air over a wing approaches the speed of sound. Calculated by 0.5 * air density * velocity^2 * wing planformArea * waveDragCoefficient.
        /// </summary>
        /// <param name="dynamicPressure">Dynamic pressure on the object in Pa.</param>
        /// <param name="surfaceArea">Planform planformArea in m^2.</param>
        /// <param name="waveDragCoefficient">Wave drag coefficient of the wing (use wave drag coefficient method).</param>
        /// <returns></returns>
        public static float WaveDrag(float dynamicPressure, float surfaceArea, float waveDragCoefficient)
        {
            return ForceFromCoefficient(dynamicPressure, surfaceArea, waveDragCoefficient);
        }

        /// <summary>
        /// Helper to get drag force based on dynamic pressure, surface planformArea, and a coefficient.
        /// </summary>
        /// <param name="dynamicPressure">Dynamic pressure on the object in Pa (use dynamic pressure method).</param>
        /// <param name="surfaceArea">Surface planformArea of the object.</param>
        /// <param name="coefficient">Drag coefficient being used (parasitic or induced).</param>
        /// <returns>Coefficient of drag.</returns>
        private static float ForceFromCoefficient(float dynamicPressure, float surfaceArea, float coefficient)
        {
            return dynamicPressure * surfaceArea * coefficient;
        }

        #endregion
    }
}
