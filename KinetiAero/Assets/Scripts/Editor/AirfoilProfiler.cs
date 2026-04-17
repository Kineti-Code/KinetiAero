using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Assets.Scripts.Types;
using System.Linq;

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
    private string datFilePath;
    private InitializationSetting liftCurveInitializationSetting;
    private float camberEffectivenessFactor;

    [Header("Outputs")]
    private BaseAirfoilData airfoilData;
    private BaseAirfoilData AirfoilData
    {
        get => airfoilData;
        set
        {
            airfoilData = value;
            airfoilDataInitialized = true;
        }
    }

    [MenuItem("Tools/Aircraft Creator/Airfoil Profiler")]
    private static void ShowWindow() => GetWindow<AirfoilProfiler>("Airfoil Profiler");

    #endregion

    #region General

    private void OnGUI()
    {
        GUILayout.Label("Lift Curve", EditorStyles.boldLabel);

        liftCurveInitializationSetting = (InitializationSetting)EditorGUILayout.EnumPopup("Curve Generation Type", liftCurveInitializationSetting);

        if (liftCurveInitializationSetting == InitializationSetting.Automatic)
            camberEffectivenessFactor = EditorGUILayout.FloatField("Camber Factor", camberEffectivenessFactor);

        EditorGUILayout.Space(10);

        GUILayout.Label("Airfoil Settings", EditorStyles.boldLabel);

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

        if (airfoilDataInitialized)
        {
            GUILayout.Label("Outputs", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(AirfoilData.ToString(), MessageType.Info);
            airfoilData.liftCurve = EditorGUILayout.CurveField("Lift Curve", airfoilData.liftCurve);

            EditorGUILayout.Space(5);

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
        newProfile.SerializeProfile(AirfoilData);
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

        float maxCamberRatio = (code[0] - '0') / 100f; // 2 -> 0.02
        float maxCamberLocation = (code[1] - '0') / 10f;  // 4 -> 0.4
        float maxThicknessRatio = int.Parse(code[2..]) / 100f; // 12 -> 0.12

        var (airfoilCoords, airfoilLeadingEdgeIndex) = GetNacaGeometry(maxCamberRatio, maxCamberLocation, maxThicknessRatio, 50);
        AnimationCurve airfoilLiftCurve = GetLiftCurve();

        AirfoilData = new BaseAirfoilData(maxCamberRatio, maxCamberLocation, maxThicknessRatio, airfoilCoords, airfoilLeadingEdgeIndex, airfoilLiftCurve);
        airfoilDataInitialized = true;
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
        int leadingEdgeIndex = 0;
        float lastX = float.MaxValue;

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];

            string[] parts = line.Trim().Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries); // Split by spaces & remove empty entries
            if (parts.Length < 2) continue;

            if (float.TryParse(parts[0], out float x) && float.TryParse(parts[1], out float y))
            {
                if (x > lastX)
                {
                    passedLeadingEdge = true;
                    leadingEdgeIndex = i;
                }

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
        Vector2[] airfoilCoords = upperPoints.Concat(lowerPoints).ToArray();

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

        AirfoilData = new BaseAirfoilData(maxCamber, maxCamberPosition, maxThickness, airfoilCoords, leadingEdgeIndex, GetLiftCurve());
        airfoilDataInitialized = true;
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

    #endregion Parsing

    #region Mathematics

    private (Vector2[] points, int leadingEdgeIndex) GetNacaGeometry(float maxCamberRatio, float maxCamberLocation, float maxThicknessRatio, int stepSize)
    {
        int totalPoints = (stepSize * 2) + 1;
        Vector2[] points = new Vector2[totalPoints];
        int leadingEdgeIndex = stepSize;

        for (int i = 0; i <= stepSize; i++)
        {
            // Using cosine to determine x distributes more steps along airfoil edges for better accuracy
            float beta = Mathf.PI * i / stepSize;
            float x = 0.5f * (1f - Mathf.Cos(beta));

            float yt = ThicknessDistribution(maxThicknessRatio, x);
            float yc = MeanCamber(maxCamberRatio, maxCamberLocation, x);

            float dyc_dx = CamberGradient(maxCamberRatio, maxCamberLocation, x);
            float theta = Mathf.Atan(dyc_dx);

            float sinTheta = Mathf.Sin(theta);
            float cosTheta = Mathf.Cos(theta);

            // Upper surface coords
            float xu = x - yt * sinTheta;
            float yu = yc + yt * cosTheta;

            // Lower surface coords
            float xl = x + yt * sinTheta;
            float yl = yc - yt * cosTheta;

            points[stepSize + i] = new Vector2(xu, yu);
            points[stepSize - i] = new Vector2(xl, yl);
        }

        return (points, leadingEdgeIndex);
    }

    /// <summary>
    /// Calculates thickness distribution for NACA 4-digit profile at any point along airfoil chord.
    /// </summary>
    /// <param name="maxThicknessRatio">Maximum thickness to chord ratio (last 2 digits of NACA profile).</param>
    /// <param name="x">Distance along chord (0-1).</param>
    /// <returns>Thickness of the wing at given point.</returns>
    private float ThicknessDistribution(float maxThicknessRatio, float x)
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
    /// <param name="maxCamberRatio">Maximum camber to thickness ratio (1st digit of NACA profile).</param>
    /// <param name="maxCamberLocation">Location of maximum camber relative to chord (2nd digit of NACA profile).</param>
    /// <param name="x">Distance along chord (0-1).</param>
    /// <returns>Mean camber at given point.</returns>
    private float MeanCamber(float maxCamberRatio, float maxCamberLocation, float x)
    {
        if (maxCamberLocation == 0) return 0;

        if (x <= maxCamberLocation)
            return maxCamberRatio / (maxCamberLocation * maxCamberLocation) * ((2 * maxCamberLocation * x) - (x * x));
        else
            return maxCamberRatio / Mathf.Pow(1 - maxCamberLocation, 2) * ((1 - 2 * maxCamberLocation) + (2 * maxCamberLocation * x) - (x * x));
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

        if (x < maxCamberLocation)
            return 2 * maxCamberRatio / (maxCamberLocation * maxCamberLocation) * (maxCamberLocation - x);
        else
            return 2 * maxCamberRatio / Mathf.Pow(1 - maxCamberLocation, 2) * (maxCamberLocation - x);
    }

    private AnimationCurve GetLiftCurve()
    {
        return new AnimationCurve();
    }

    private float GetZeroLiftAoa()
    {
        return 0f;
    }

    #endregion
}

