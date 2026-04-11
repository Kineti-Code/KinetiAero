using UnityEditor;
using UnityEngine;

public class WingCreator : EditorWindow
{
    public enum AirfoilProfileType
    {
        NACA,
        DataFile
    }

    private string meshName = "NewWing";

    private AirfoilProfileType profileType = AirfoilProfileType.NACA;
    private float wingSpan;
    private float wingSweepAngle;
    private float oswaldEfficiency;
    private float parasiticDragCoefficient;
    private AnimationCurve liftCurve;
    private float camberEffectivenessFactor;
    
}
