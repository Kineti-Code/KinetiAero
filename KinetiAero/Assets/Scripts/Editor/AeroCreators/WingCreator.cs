using Assets.Scripts.Types;
using UnityEditor;
using UnityEngine;

public class WingCreator : AeroObjectCreator<AirfoilDefinition>
{
    #region Settings & State

    [MenuItem("Tools/Aircraft Creator/Wing Creator")]
    private static void ShowWindow() => GetWindow<WingCreator>("Wing Creator");

    #endregion

    #region Base Class Overrides

    protected override string GetDefaultFileName() => "NewWing";

    protected override AirfoilDefinition CreateInitialData()
    {
        AirfoilDefinition asset = CreateInstance<AirfoilDefinition>();
        massFuelData = new MassFuelData();
        return asset;
    }

    protected override float GetCurrentVolume() => 0;

    protected override void DrawGeometrySettings()
    {

    }

    protected override Mesh GenerateMesh(AirfoilDefinition data)
    {
        return new Mesh();
    }

    protected override void AddSpecificComponents(GameObject go, Mesh generatedMesh, AirfoilDefinition data)
    {
        
    }

    #endregion
}
