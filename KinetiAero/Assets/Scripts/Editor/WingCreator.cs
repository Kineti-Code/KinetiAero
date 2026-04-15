using Assets.Scripts.Types;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class WingCreator : EditorWindow
{
    #region Settings & State

    [MenuItem("Tools/Aircraft Creator/Wing Creator")]
    private static void ShowWindow() => GetWindow<WingCreator>("Wing Creator");

    #endregion

    #region Base Class Overrides

    //protected override string GetDefaultFileName() => "NewWing";

    //protected override AirfoilGeometricData CreateInitialData()
    //{
    //    AirfoilGeometricData asset = CreateInstance<AirfoilGeometricData>();
    //    massFuelData = new MassFuelData();
    //    return asset;
    //}

    #endregion
}
