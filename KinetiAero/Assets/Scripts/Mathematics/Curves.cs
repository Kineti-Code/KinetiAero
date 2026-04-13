using UnityEngine;

/// <summary>
/// Contains interpolation functions used to create smooth aircraft geometry.
/// </summary>
public static class Curves
{
    /// <summary>
    /// Interpolates between points using two interpolation points and a control point. Good for modeling bulges.
    /// </summary>
    /// <param name="p0">Starting point.</param>
    /// <param name="p1">Control point (pulls the curve towards itself).</param>
    /// <param name="p2">Ending point.</param>
    /// <param name="t">Interpolation factor (0 to 1).</param>
    /// <returns>Output of quadratic bezier interpolation.</returns>
    public static Vector3 CalculateBezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
    {
        return Mathf.Pow(1 - t, 2) * p0 + 2 * (1 - t) * t * p1 + Mathf.Pow(t, 2) * p2;
    }

    /// <summary>
    /// Interpolates between points using two interpolation points and two control points. Good for modeling tapers.
    /// </summary>
    /// <param name="p0">Control point 1.</param>
    /// <param name="p1">Interpolation point 1.</param>
    /// <param name="p2">Interpolation point 2.</param>
    /// <param name="p3">Control point 2.</param>
    /// <param name="t">Interpolation factor (0 to 1).</param>
    /// <returns>Output of Catmull-Rom interpolation.</returns>
    public static Vector3 GetCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;

        return 0.5f * (
            (2f * p1) +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3
        );
    }

    /// <summary>
    /// Interpolates between points using two interpolation points and two control points. Good for modeling tapers.
    /// </summary>
    /// <param name="p0">Control point 1.</param>
    /// <param name="p1">Interpolation point 1.</param>
    /// <param name="p2">Interpolation point 2.</param>
    /// <param name="p3">Control point 2.</param>
    /// <param name="t">Interpolation factor (0 to 1).</param>
    /// <returns>Output of Catmull-Rom interpolation.</returns>
    public static Vector2 GetCatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;

        return 0.5f * (
            (2f * p1) +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3
        );
    }

    /// <summary>
    /// Interpolates between numbers using two interpolation numbers and two control numbers. Good for modeling tapers.
    /// </summary>
    /// <param name="p0">Control number 1.</param>
    /// <param name="p1">Interpolation number 1.</param>
    /// <param name="p2">Interpolation number 2.</param>
    /// <param name="p3">Control number 2.</param>
    /// <param name="t">Interpolation factor (0 to 1).</param>
    /// <returns>Output of Catmull-Rom interpolation.</returns>
    public static float GetCatmullRom(float p0, float p1, float p2, float p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;

        return 0.5f * (
            (2f * p1) +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3
        );
    }
}
