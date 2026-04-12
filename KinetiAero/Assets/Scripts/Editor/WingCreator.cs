using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class WingCreator : EditorWindow
{
    #region Data Containers

    /// <summary>
    /// How the wing segments are put together.
    /// </summary>
    private enum InterpolationType
    {
        Linear,
        Bezier,
        Spline
    }

    #endregion

    #region Initialization

    private string meshName = "NewWing";

    private AirfoilGeometricData geometricData;
    private float oswaldEfficiency = 0.77f;
    private float parasiticDragCoefficient = 0.03f;

    [MenuItem("Tools/Aircraft Creator/Wing Creator")]
    private static void ShowWindow() => GetWindow<WingCreator>("Wing Creator");

    #endregion

    #region General

    private void OnGUI()
    {
        GUILayout.Label("Airfoil Configuration", EditorStyles.boldLabel);
        meshName = EditorGUILayout.TextField("Wing Mesh Name", meshName);

        
    }

    #endregion

    #region Parsing



    #endregion
}
