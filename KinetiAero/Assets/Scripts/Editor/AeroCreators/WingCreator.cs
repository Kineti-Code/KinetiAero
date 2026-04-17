using Assets.Scripts.Types;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class WingCreator : AeroObjectCreator<AirfoilGeometricData>
{
    #region Settings & State

    private float oswaldEfficiency;
    private float parasiticDragCoefficient;

    [MenuItem("Tools/Aircraft Creator/Wing Creator")]
    private static void ShowWindow() => GetWindow<WingCreator>("Wing Creator");

    #endregion

    #region Base Class Overrides

    protected override string GetDefaultFileName() => "NewWing";

    protected override AirfoilGeometricData CreateInitialData()
    {
        AirfoilGeometricData asset = CreateInstance<AirfoilGeometricData>();
        massFuelData = new MassFuelData();
        return asset;
    }

    protected override float GetCurrentVolume() => 0;

    protected override void DrawGeometrySettings()
    {
        GUILayout.Label("Efficiency", EditorStyles.boldLabel);
        oswaldEfficiency = Mathf.Clamp(EditorGUILayout.FloatField("Oswald Efficiency", oswaldEfficiency), 0, 1);
        parasiticDragCoefficient = Mathf.Clamp(EditorGUILayout.FloatField("Parasitic Drag Coefficient", parasiticDragCoefficient), 0, 1);
    }

    protected override Mesh GenerateMesh(AirfoilGeometricData data)
    {
        return new Mesh();
    }

    protected override void AddSpecificComponents(GameObject go, Mesh generatedMesh, AirfoilGeometricData data)
    {
        
    }

    #endregion
}
