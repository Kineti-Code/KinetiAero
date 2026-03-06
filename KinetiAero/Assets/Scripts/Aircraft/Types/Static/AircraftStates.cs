using UnityEngine;

public struct AtmosphericState
{
    public float rho;
    public float speedOfSound;
    public float mach;

    public AtmosphericState(float rho, float speedOfSound, float mach)
    {
        this.rho = rho;
        this.speedOfSound = speedOfSound;
        this.mach = mach;
    }
}

public struct AircraftState
{
    public float altitude;
    public Vector3 velocity;

    public AircraftState(float altitude, Vector3 velocity)
    {
        this.altitude = altitude;
        this.velocity = velocity;
    }
}
