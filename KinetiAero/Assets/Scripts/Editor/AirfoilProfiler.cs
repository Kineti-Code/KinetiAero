using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class AirfoilProfiler : EditorWindow
{
    #region Data Containers

    /// <summary>
    /// Stores (x, y_u, y_l) pairs to parse .dat files.
    /// </summary>
    private struct AirfoilCoordinatePair
    {
        public float x;
        public float yUpper;
        public float yLower;

        public AirfoilCoordinatePair(float x, float yUpper, float yLower)
        {
            this.x = x;
            this.yUpper = yUpper;
            this.yLower = yLower;
        }

        public readonly float Thickness()
        {
            return yUpper - yLower;
        }

        public readonly float MeanCamber()
        {
            return (yUpper + yLower) / 2f;
        }
    }

    /// <summary>
    /// Stores camber and thickness data for airfoils normally obtained from NACA profiles or data files.
    /// </summary>
    private struct AirfoilDimensionData
    {
        public float maxCamberRatio;
        public float maxCamberLocation;
        public float maxThicknessRatio;
        public bool isInitialized;

        public AirfoilDimensionData(float maxCamberRatio, float maxCamberLocation, float maxThicknessRatio)
        {
            this.maxCamberRatio = maxCamberRatio;
            this.maxCamberLocation = maxCamberLocation;
            this.maxThicknessRatio = maxThicknessRatio;
            isInitialized = true;
        }

        public readonly override string ToString()
        {
            return
                $"Max Camber: {maxCamberRatio * 100:F0}% of chord\n" +
                $"Max Camber Location: {maxCamberLocation * 100:F0}% of chord\n" +
                $"Max Thickness: {maxThicknessRatio * 100:F0}% of chord";
        }
    }

    private enum AirfoilProfileType
    {
        NACA,
        DataFile
    }

    #endregion

    #region Initialization

    private AirfoilProfileType profileType;
    private string nacaDigits = "2412";
    private string datFilePath;
    private AirfoilDimensionData airfoilDimensionalData;

    [MenuItem("Tools/Aircraft Creator/Airfoil Profiler")]
    private static void ShowWindow() => GetWindow<AirfoilProfiler>("Airfoil Profiler");

    #endregion

    #region General

    private void OnGUI()
    {
        GUILayout.Label("Airfoil Profiler", EditorStyles.boldLabel);

        EditorGUILayout.Space(5);

        profileType = (AirfoilProfileType)EditorGUILayout.EnumPopup("Profile Source", profileType);

        EditorGUILayout.Space(5);

        if (profileType == AirfoilProfileType.NACA)
        {
            nacaDigits = EditorGUILayout.TextField("NACA 4-Digit", nacaDigits);
            if (GUILayout.Button("Parse NACA"))
                ParseNACAProfile(nacaDigits);
        }

        else
        {
            EditorGUILayout.BeginHorizontal();

            EditorGUILayout.TextField("File Path", datFilePath);
            if (GUILayout.Button("Browse", GUILayout.Width(60)))
                datFilePath = EditorUtility.OpenFilePanel("Select Airfoil Data", "", "dat");

            EditorGUILayout.EndHorizontal();

            if (GUILayout.Button("Parse .dat"))
                ParseDatFile(datFilePath);
        }

        EditorGUILayout.Space(10);

        if (airfoilDimensionalData.isInitialized)
        {
            EditorGUILayout.HelpBox(airfoilDimensionalData.ToString(), MessageType.Info);
            if (GUILayout.Button("Save Profile"))
                SaveAirfoilAsset();
        }

        else
            EditorGUILayout.HelpBox("Press the parse button above to see airfoil characteristics.", MessageType.Info);
    }

    private void SaveAirfoilAsset()
    {
        // Open the Save File Panel forcing user to save in project
        string path = EditorUtility.SaveFilePanelInProject(
            "Save Airfoil Profile",
            "NewAirfoilProfile",
            "asset",
            "Enter a name for the airfoil profile asset"
        );

        if (string.IsNullOrEmpty(path)) return;

        AirfoilProfile newProfile = CreateInstance<AirfoilProfile>();

        newProfile.maxCamberRatio = airfoilDimensionalData.maxCamberRatio;
        newProfile.maxCamberPosition = airfoilDimensionalData.maxCamberLocation;
        newProfile.maxThicknessRatio = airfoilDimensionalData.maxThicknessRatio;

        AssetDatabase.CreateAsset(newProfile, path);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // Focus new asset in the Project window
        EditorUtility.FocusProjectWindow();
        Selection.activeObject = newProfile;

        Debug.Log($"Airfoil Profile saved to: {path}");
    }

    #endregion

    #region Parsing

    private void ParseNACAProfile(string code)
    {
        if (code.Length != 4 || !int.TryParse(code, out _))
        {
            Debug.LogError("Invalid NACA 4-digit code.");
            return;
        }

        float maxCamber = (code[0] - '0') / 100f; // 2 -> 0.02
        float maxCamberPosition = (code[1] - '0') / 10f;  // 4 -> 0.4
        float maxThickness = int.Parse(code[2..]) / 100f; // 12 -> 0.12

        airfoilDimensionalData = new AirfoilDimensionData(maxCamber, maxCamberPosition, maxThickness);
    }

    private void ParseDatFile(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            Debug.LogError("Invalid file-path");
            return;
        }

        string[] lines = File.ReadAllLines(path);

        // Get all upper and lower points

        List<Vector2> upperPoints = new();
        List<Vector2> lowerPoints = new();

        bool passedLeadingEdge = false; // Normal .dat files start at trailing edge, go to leading edge, and then go back down
        float lastX = float.MaxValue;

        foreach (string line in lines)
        {
            string[] parts = line.Trim().Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries); // Split by spaces & remove empty entries
            if (parts.Length < 2) continue;

            if (float.TryParse(parts[0], out float x) && float.TryParse(parts[1], out float y))
            {
                if (x > lastX) passedLeadingEdge = true;

                if (!passedLeadingEdge)
                    upperPoints.Add(new Vector2(x, y));
                else
                    lowerPoints.Add(new Vector2(x, y));

                lastX = x;
            }
        }

        List<AirfoilCoordinatePair> pairs = new();

        foreach (Vector2 top in upperPoints)
        {
            Vector2 bestMatch = FindClosestLowerPoint(top.x, lowerPoints);
            pairs.Add(new AirfoilCoordinatePair(top.x, top.y, bestMatch.y));
        }

        float maxCamber = 0f;
        float maxCamberPosition = 0f;
        float maxThickness = 0f;

        foreach (AirfoilCoordinatePair pair in pairs)
        {
            float meanCamber = pair.MeanCamber();
            float position = pair.x;
            float thickness = pair.Thickness();

            if (meanCamber > maxCamber)
            {
                maxCamberPosition = position;
                maxCamber = meanCamber;
            }

            if (thickness > maxThickness)
                maxThickness = thickness;
        }

        airfoilDimensionalData = new AirfoilDimensionData(maxCamber, maxCamberPosition, maxThickness);
    }

    private Vector2 FindClosestLowerPoint(float targetX, List<Vector2> lowerPoints)
    {
        // Handle edge cases (if target is outside the range of lower points)
        if (targetX >= lowerPoints[0].x) return lowerPoints[0];
        if (targetX <= lowerPoints[^1].x) return lowerPoints[^1];

        // Find the two points surrounding targetX
        for (int i = 0; i < lowerPoints.Count - 1; i++)
        {
            Vector2 pA = lowerPoints[i];
            Vector2 pB = lowerPoints[i + 1];

            // Check if targetX falls between these two points
            if ((targetX <= pA.x && targetX >= pB.x) || (targetX >= pA.x && targetX <= pB.x))
            {
                float t = (targetX - pA.x) / (pB.x - pA.x);

                // Return the interpolated point
                float interpolatedY = Mathf.Lerp(pA.y, pB.y, t);
                return new Vector2(targetX, interpolatedY);
            }
        }

        return lowerPoints[0]; // Fallback
    }

    #endregion
}

