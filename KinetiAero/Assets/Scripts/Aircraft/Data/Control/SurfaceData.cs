using Assets.Scripts.Aircraft.Data.General;
using Assets.Scripts.Aircraft.Data.General.ControlSurfaceProfiles;
using System;

[Serializable]
public abstract class BaseControlSurfaceData
{
    public bool reverse;
    public abstract ControlSurfaceProfile BaseProfile { get; }
}

[Serializable]
public class LinearSurfaceData : BaseControlSurfaceData
{
    public LinearControlProfile linearProfile;
    public override ControlSurfaceProfile BaseProfile => linearProfile;
}

[Serializable]
public class SteppedSurfaceData : BaseControlSurfaceData
{
    public SteppedControlProfile steppedProfile;
    public override ControlSurfaceProfile BaseProfile => steppedProfile;
}

[Serializable]
public class BinarySurfaceData : BaseControlSurfaceData
{
    public BinaryControlProfile binaryProfile;
    public override ControlSurfaceProfile BaseProfile => binaryProfile;
}
