using UnityEngine;

public static class AeroDebug
{
    public static void LogDesmosPoints(Vector3[] coords)
    {
        string coordLog = "";

        foreach (Vector3 coord in coords)
            coordLog += $"({coord.x:F3}, {coord.y:F3}, {coord.z:F3})\n";

        Debug.Log(coordLog);
    }

    public static void LogDesmosPoints(Vector2[] coords)
    {
        string coordLog = "";

        foreach (Vector2 coord in coords)
            coordLog += $"({coord.x:F3}, {coord.y:F3})\n";

        Debug.Log(coordLog);
    }

    public static void LogNumbers(float[] numbers)
    {
        string numLog = "";

        foreach (float number in numbers)
            numLog += number + "\n";

        Debug.Log(numLog);
    }
}
