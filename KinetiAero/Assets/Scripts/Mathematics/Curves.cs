using UnityEngine;

namespace Assets.Scripts.Mathematics
{
    // TODO: Comment on new methods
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
        public static Vector3 Bezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
        {
            return Mathf.Pow(1 - t, 2) * p0 + 2 * (1 - t) * t * p1 + Mathf.Pow(t, 2) * p2;
        }

        public static void GetSplinePoints(Vector3[] points, int index, out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3)
        {
            int count = points.Length;
            p1 = points[index];
            p2 = points[Mathf.Min(index + 1, count - 1)];

            // Project P0 backwards from P1 using the direction of P1 to P2
            p0 = (index == 0) ? p1 - (p2 - p1) : points[index - 1];

            // Project P3 forwards from P2 using the direction of P1 to P2
            p3 = (index >= count - 2) ? p2 + (p2 - p1) : points[index + 2];
        }

        public static void GetSplinePoints(Vector2[] points, int index, out Vector2 p0, out Vector2 p1, out Vector2 p2, out Vector2 p3)
        {
            int count = points.Length;
            p1 = points[index];
            p2 = points[Mathf.Min(index + 1, count - 1)];

            p0 = (index == 0) ? p1 - (p2 - p1) : points[index - 1];
            p3 = (index >= count - 2) ? p2 + (p2 - p1) : points[index + 2];
        }

        public static void GetSplinePoints(float[] points, int index, out float p0, out float p1, out float p2, out float p3)
        {
            int count = points.Length;
            p1 = points[index];
            p2 = points[Mathf.Min(index + 1, count - 1)];

            p0 = (index == 0) ? p1 - (p2 - p1) : points[index - 1];
            p3 = (index >= count - 2) ? p2 + (p2 - p1) : points[index + 2];
        }

        /// <summary>
        /// Interpolates between points using two interpolation points and two control points. Good for modeling tapers.
        /// </summary>
        /// <remarks>
        /// This is based on the centripetal Catmull-Rom spline meaning it accounts for distance between points.
        /// </remarks>
        /// <param name="p0">Control point 1.</param>
        /// <param name="p1">Interpolation point 1.</param>
        /// <param name="p2">Interpolation point 2.</param>
        /// <param name="p3">Control point 2.</param>
        /// <param name="t">Interpolation factor (0 to 1).</param>
        /// <returns>Output of Catmull-Rom interpolation.</returns>
        public static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t1 = GetT(0, p0, p1);
            float t2 = GetT(t1, p1, p2);
            float t3 = GetT(t2, p2, p3);
            float T = Mathf.Lerp(t1, t2, t);

            // Barry-Goldman algorithm for non-uniform Catmull-Rom interpolation (nested linear interpolation)

            Vector3 A1 = (t1 - T) / t1 * p0 + T / t1 * p1;
            Vector3 A2 = (t2 - T) / (t2 - t1) * p1 + (T - t1) / (t2 - t1) * p2;
            Vector3 A3 = (t3 - T) / (t3 - t2) * p2 + (T - t2) / (t3 - t2) * p3;

            Vector3 B1 = (t2 - T) / t2 * A1 + T / t2 * A2;
            Vector3 B2 = (t3 - T) / (t3 - t1) * A2 + (T - t1) / (t3 - t1) * A3;

            return (t2 - T) / (t2 - t1) * B1 + (T - t1) / (t2 - t1) * B2;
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
        public static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t1 = GetT(0, p0, p1);
            float t2 = GetT(t1, p1, p2);
            float t3 = GetT(t2, p2, p3);
            float T = Mathf.Lerp(t1, t2, t);

            // Barry-Goldman algorithm for non-uniform Catmull-Rom interpolation (nested linear interpolation)

            Vector2 A1 = (t1 - T) / t1 * p0 + T / t1 * p1;
            Vector2 A2 = (t2 - T) / (t2 - t1) * p1 + (T - t1) / (t2 - t1) * p2;
            Vector2 A3 = (t3 - T) / (t3 - t2) * p2 + (T - t2) / (t3 - t2) * p3;

            Vector2 B1 = (t2 - T) / t2 * A1 + T / t2 * A2;
            Vector2 B2 = (t3 - T) / (t3 - t1) * A2 + (T - t1) / (t3 - t1) * A3;

            return (t2 - T) / (t2 - t1) * B1 + (T - t1) / (t2 - t1) * B2;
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
        public static float CatmullRom(float p0, float p1, float p2, float p3, float t)
        {
            float t1 = GetT(0, p0, p1);
            float t2 = GetT(t1, p1, p2);
            float t3 = GetT(t2, p2, p3);
            float T = Mathf.Lerp(t1, t2, t);

            // Barry-Goldman algorithm for non-uniform Catmull-Rom interpolation (nested linear interpolation)

            float A1 = (t1 - T) / t1 * p0 + T / t1 * p1;
            float A2 = (t2 - T) / (t2 - t1) * p1 + (T - t1) / (t2 - t1) * p2;
            float A3 = (t3 - T) / (t3 - t2) * p2 + (T - t2) / (t3 - t2) * p3;

            float B1 = (t2 - T) / t2 * A1 + T / t2 * A2;
            float B2 = (t3 - T) / (t3 - t1) * A2 + (T - t1) / (t3 - t1) * A3;

            return (t2 - T) / (t2 - t1) * B1 + (T - t1) / (t2 - t1) * B2;
        }

        private static float GetT(float t, Vector3 p0, Vector3 p1)
        {
            float d = Vector3.Distance(p0, p1);
            return Mathf.Pow(Mathf.Max(d, 0.000001f), 0.5f) + t;
        }

        private static float GetT(float t, Vector2 p0, Vector2 p1)
        {
            float d = Vector2.Distance(p0, p1);
            return Mathf.Pow(Mathf.Max(d, 0.000001f), 0.5f) + t;
        }

        private static float GetT(float t, float p0, float p1)
        {
            float d = Mathf.Abs(p1 - p0);
            return Mathf.Pow(Mathf.Max(d, 0.000001f), 0.5f) + t;
        }
    }
}
