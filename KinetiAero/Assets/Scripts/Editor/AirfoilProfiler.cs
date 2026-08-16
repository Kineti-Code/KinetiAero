using Assets.Scripts.Data.Aircraft.Physics;
using Assets.Scripts.Types;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

    private enum AirfoilProfileType
    {
        NACA,
        DataFile
    }

    #endregion

    #region Initialization

    [Header("General")]
    private bool airfoilDataInitialized;

    [Header("Inputs")]
    private AirfoilProfileType profileType;
    private string nacaDigits = "2412";
    private int totalPoints = 50;
    private string datFilePath;

    [Header("Outputs")]
    private AirfoilDimensionData airfoilData;
    private AirfoilDimensionData AirfoilData
    {
        get => airfoilData;
        set
        {
            airfoilData = value;
            airfoilDataInitialized = true;
        }
    }

    [Header("Debugging")]
    private readonly bool DEBUG_AIRFOIL_COORDINATES = true;

    [MenuItem("Tools/Aircraft Creator/Airfoil Profiler")]
    private static void ShowWindow() => GetWindow<AirfoilProfiler>("Airfoil Profiler");

    #endregion

    #region General

    private void OnGUI()
    {
        GUILayout.Label("Airfoil Settings", EditorStyles.boldLabel);

        profileType = (AirfoilProfileType)EditorGUILayout.EnumPopup("Profile Source", profileType);

        EditorGUILayout.Space(5);

        if (profileType == AirfoilProfileType.NACA)
        {
            nacaDigits = EditorGUILayout.TextField("NACA 4-Digit", nacaDigits);
            totalPoints = Mathf.Max(EditorGUILayout.IntField("Total Points", totalPoints), 1);
            if (GUILayout.Button("Parse NACA"))
                ParseNACAProfile(nacaDigits, totalPoints);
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

        if (airfoilDataInitialized)
        {
            GUILayout.Label("Outputs", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(AirfoilData.ToString(), MessageType.Info);

            EditorGUILayout.Space(5);

            if (GUILayout.Button("Save Profile"))
                SaveAirfoilAsset();
        }

        else
            EditorGUILayout.HelpBox("Press the parse button above to see airfoil characteristics.", MessageType.Info);
    }

    private void SaveAirfoilAsset()
    {
        string assetName;

        if (profileType == AirfoilProfileType.NACA)
            assetName = $"NACA{nacaDigits}-Profile";
        else
            assetName = $"{Path.GetFileNameWithoutExtension(datFilePath)}-Profile";
            

        string path = EditorUtility.SaveFilePanelInProject(
            "Save Airfoil Profile",
            assetName,
            "asset",
            "Enter a name for the airfoil profile asset"
        );

        if (string.IsNullOrEmpty(path)) return;

        AirfoilProfile newProfile = CreateInstance<AirfoilProfile>();
        newProfile.Serialize(AirfoilData);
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

    /// <summary>
    /// Converts NACA code into array of upper and lower airfoil points. Stores in AirfoilData object.
    /// </summary>
    /// <remarks>
    /// NACA code first is parsed as three floats (max camber ratio, max camber location, max thickness ratio).
    /// Then the floats (0-1) are passed into GetNACAGeometry with totalPoints.
    /// This returns upper and lower airfoil coords, which are optionally debugged in console and stored in AirfoilData object.
    /// </remarks>
    /// <param name="code">4-digit NACA code (ex: 2412).</param>
    /// <param name="totalPoints">Total number of points to be generated across upper and lower airfoil surface.</param>
    private void ParseNACAProfile(string code, int totalPoints)
    {
        if (code.Length != 4 || !int.TryParse(code, out _))
        {
            Debug.LogError("Invalid NACA 4-digit code.");
            return;
        }

        float maxCamberRatio = (code[0] - '0') / 100f; // 2 -> 0.02
        float maxCamberLocation = (code[1] - '0') / 10f;  // 4 -> 0.4
        float maxThicknessRatio = int.Parse(code[2..]) / 100f; // 12 -> 0.12
        var (upper, lower) = GetNACAGeometry(maxCamberRatio, maxCamberLocation, maxThicknessRatio, totalPoints);

        if (DEBUG_AIRFOIL_COORDINATES) DebugCoordinates(upper, lower);

        AirfoilData = new AirfoilDimensionData(maxCamberRatio, maxCamberLocation, maxThicknessRatio, upper, lower);
    }

    private void ParseDatFile(string path)
    {
        if (string.IsNullOrEmpty(path)) { Debug.LogError("Invalid file-path"); return; }

        string[] lines = File.ReadAllLines(path);
        List<Vector2> upperPoints = new();
        List<Vector2> lowerPoints = new();

        // 1. Pre-scan for format: Does the file have a blank line between data blocks?
        bool hasBlankLineBreak = false;
        for (int i = 1; i < lines.Length - 1; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]) && !string.IsNullOrWhiteSpace(lines[i + 1]))
            {
                hasBlankLineBreak = true;
                break;
            }
        }

        bool parsingLower = false;
        float lastX = -1f; // Start low since we expect 0-1 or 1-0

        foreach (string line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                // Format A (Split): Blank line explicitly marks the switch
                if (upperPoints.Count > 0) parsingLower = true;
                continue;
            }

            string[] parts = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;

            if (float.TryParse(parts[0], out float x) && float.TryParse(parts[1], out float y))
            {
                // Skip metadata (like "103 103")
                if (x > 1.1f || y > 1.1f) continue;

                // Format B (Wrap-around): No blank line, so we detect the LE by X reversal
                // Standard Selig format goes TE (1.0) -> LE (0.0) -> TE (1.0)
                if (!hasBlankLineBreak && upperPoints.Count > 0 && !parsingLower)
                {
                    if (x > lastX) parsingLower = true;
                }

                if (!parsingLower) upperPoints.Add(new Vector2(x, y));
                else lowerPoints.Add(new Vector2(x, y));

                lastX = x;
            }
        }

        (Vector2[] upperArray, Vector2[] lowerArray) = NormalizeAirfoilCoords(upperPoints, lowerPoints);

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

        if (DEBUG_AIRFOIL_COORDINATES) DebugCoordinates(upperArray, lowerArray);

        AirfoilData = new AirfoilDimensionData(maxCamber, maxCamberPosition, maxThickness, upperArray, lowerArray);
    }

    private (Vector2[] upperCoords, Vector2[] lowerCoords) NormalizeAirfoilCoords(List<Vector2> upper, List<Vector2> lower)
    {
        // Upper should go from trailing edge (x=1) to leading edge (x=0)
        if (upper.Count > 0 && upper[0].x < upper[^1].x)
            upper.Reverse();

        // Lower should go from leading edge (x=0) to trailing edge (x=1)
        if (lower.Count > 0 && lower[0].x > lower[^1].x)
            lower.Reverse();

        return (upper.ToArray(), lower.ToArray());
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

    private void DebugCoordinates(Vector2[] upper, Vector2[] lower)
    {
        string output = $"Total: {upper.Length + lower.Length} points\n";
        output += "Upper: \n";
        foreach (Vector2 upperCoord in upper)
            output += $"({upperCoord.x}, {upperCoord.y})\n";
        output += "Lower: \n";
        foreach (Vector2 lowerCoord in lower)
            output += $"({lowerCoord.x}, {lowerCoord.y})\n";

        Debug.Log(output);
    }

    #endregion Parsing

    #region Mathematics

    /// <summary>
    /// Generates 2D points that can be plotted to generate an airfoil and returns them. Uses NACA 4-digit profile specific equations.
    /// </summary>
    /// <param name="maxCamberRatio"></param>
    /// <param name="maxCamberLocation"></param>
    /// <param name="maxThicknessRatio"></param>
    /// <param name="totalPoints"></param>
    /// <returns>Upper and lower arrays of coordinate pairs for specified airfoil.</returns>
    private (Vector2[] upper, Vector2[] lower) GetNACAGeometry(float maxCamberRatio, float maxCamberLocation, float maxThicknessRatio, int totalPoints)
    {
        // For-loop iteration variable since loop generates one upper and one lower coordinate for each i value
        int sideSteps = totalPoints / 2;

        // Used inside for loop to prevent index out of bounds errors
        int sideStepsMinus1 = sideSteps - 1; // Subtracting by one ensures that last point generated will be at trailing edge (i / sideStepsLoop) will be 1 at last i-value

        Vector2[] upper = new Vector2[sideSteps];
        Vector2[] lower = new Vector2[sideSteps];

        for (int i = 0; i < sideSteps; i++)
        {
            // Cosine spacing - turns i which increases linearly into x which increases non-linearly
            // Angle goes between 0 and pi (3.14)
            float beta = Mathf.PI * i / sideStepsMinus1;
            // Chord increases slowly near 0 and 1 (property of cosien)
            float x = 0.5f * (1f - Mathf.Cos(beta));

            float thicknessDistribution = AirfoilThickness(maxThicknessRatio, x);
            float meanCamber = MeanCamberLine(maxCamberRatio, maxCamberLocation, x);

            float camberGradient = CamberGradient(maxCamberRatio, maxCamberLocation, x);
            float theta = Mathf.Atan(camberGradient);

            float sinTheta = Mathf.Sin(theta);
            float cosTheta = Mathf.Cos(theta);

            // Upper surface coords
            float xUpper = x - thicknessDistribution * sinTheta;
            float yUpper = meanCamber + thicknessDistribution * cosTheta;

            // Lower surface coords
            float xLower = x + thicknessDistribution * sinTheta;
            float yLower = meanCamber - thicknessDistribution * cosTheta;

            upper[i] = new Vector2(xUpper, yUpper);
            lower[sideStepsMinus1 - i] = new Vector2(xLower, yLower);
        }

        return NormalizeAirfoilCoords(upper.ToList(), lower.ToList());
    }

    /// <summary>
    /// Calculates thickness of an airfoil at any point along the chord.
    /// </summary>
    /// <remarks>
    /// This is an approximation for NACA 4-digit profiles reported in NACA Report 460 (https://ntrs.nasa.gov/citations/19930091108)
    /// </remarks>
    /// <param name="maxThicknessRatio">Maximum thickness to chord ratio (last 2 digits of NACA profile).</param>
    /// <param name="x">Distance along chord (0-1).</param>
    /// <returns>Thickness of the wing at given point.</returns>
    private float AirfoilThickness(float maxThicknessRatio, float x)
    {
        const float A = 1.4845f;
        const float B = -0.630f;
        const float C = -1.758f;
        const float D = 1.4215f;
        const float E = -0.518f; // Modified from -0.5075 to close trailing edge fully for mesh generation

        float ax = A * Mathf.Sqrt(x);
        float bx = B * x;
        float cx = C * x * x;
        float dx = D * x * x * x;
        float ex = E * x * x * x * x;

        return maxThicknessRatio * (ax + bx + cx + dx + ex);
    }

    /// <summary>
    /// Calculates mean camber of NACA 4-digit profile at any point along airfoil chord.
    /// </summary>
    /// <remarks>
    /// Basically this gives the y-position of mean camber line at any x-value. Formula is from NAS   a.
    /// Normally this formula has x divided by c (chord length) but chord length is normalized to 1 so it is not needed.
    /// </remarks>
    /// <param name="maxCamberRatio">Maximum camber to thickness ratio (1st digit of NACA profile).</param>
    /// <param name="maxCamberLocation">Location of maximum camber relative to chord (2nd digit of NACA profile).</param>
    /// <param name="x">Distance along chord (0-1).</param>
    /// <returns>Mean camber at given point.</returns>
    private float MeanCamberLine(float maxCamberRatio, float maxCamberLocation, float x)
    {
        if (maxCamberLocation == 0) return 0;

        if (x <= maxCamberLocation)
            return maxCamberRatio / (maxCamberLocation * maxCamberLocation) *
                ((2 * maxCamberLocation * x) - (x * x));
        else
            return maxCamberRatio / Mathf.Pow(1 - maxCamberLocation, 2) * 
                ((1 - 2 * maxCamberLocation) + (2 * maxCamberLocation * x) - (x * x));
    }

    /// <summary>
    /// Calculates camber gradient of NACA 4-digit profile at any point along airfoil chord.
    /// </summary>
    /// <remarks>
    /// This is the derivative of the mean camber equation with respect to x.
    /// </remarks>
    /// <param name="maxCamberRatio">Maximum camber to thickness ratio (1st digit of NACA profile).</param>
    /// <param name="maxCamberLocation">Location of maximum camber relative to chord (2nd digit of NACA profile).</param>
    /// <param name="x">Distance along chord (0-1).</param>
    /// <returns>Camber gradient at given point.</returns>
    private float CamberGradient(float maxCamberRatio, float maxCamberLocation, float x)
    {
        if (maxCamberLocation == 0) return 0;

        if (x <= maxCamberLocation)
            return 2 * maxCamberRatio / (maxCamberLocation * maxCamberLocation) * (maxCamberLocation - x);
        else
            return 2 * maxCamberRatio / Mathf.Pow(1 - maxCamberLocation, 2) * (maxCamberLocation - x);
    }

    #endregion
}

