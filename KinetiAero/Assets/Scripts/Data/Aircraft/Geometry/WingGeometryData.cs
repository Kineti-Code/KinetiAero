using Assets.Scripts.Mathematics;
using UnityEngine;

namespace Assets.Scripts.Data.Aircraft.Geometry
{
    /// <summary>
    /// Contains geometry data to define aircraft wing
    /// </summary>
    [CreateAssetMenu(fileName = "Airfoil Geometry Data", menuName = "Aircraft/New Airfoil Geometry Data")]
    public class WingGeometryData : ScriptableObject
    {
        public AirfoilGeometry[] geometryData;
        public WingControlGeometryData controlGeometryData;

        public float GetChordAtSpanPosition(float spanPosition)
        {
            float totalSemiSpan = WingSpan * 0.5f;
            float clampedSpanPosition = Mathf.Clamp(spanPosition, 0f, totalSemiSpan);
            float accumulatedSpan = 0f;

            foreach (AirfoilGeometry panel in geometryData)
            {
                if (clampedSpanPosition <= accumulatedSpan + panel.span)
                {
                    float localSpanPosition = clampedSpanPosition - accumulatedSpan;
                    return Mathf.Lerp(panel.rootChord, panel.tipChord, panel.span > 0f ? localSpanPosition / panel.span : 0f);
                }
                accumulatedSpan += panel.span;
            }
            return geometryData[^1].tipChord;
        }

        /// <summary>
        /// Gets the planform area for the base wing (excluding control surfaces)
        /// </summary>
        public float PlanformArea
        {
            get
            {
                float planformArea = 0f;

                foreach (AirfoilGeometry geometry in geometryData)
                    planformArea += geometry.PlanformArea;

                return 2f * planformArea;
            }
        }

        public float MeanGeometricChord
        {
            get
            {
                float weightedChordSum = 0f;
                float singleSideArea = 0f;

                foreach (AirfoilGeometry panel in geometryData)
                {
                    float panelAvgChord = (panel.rootChord + panel.tipChord) * 0.5f;
                    weightedChordSum += panelAvgChord * panel.PlanformArea;
                    singleSideArea += panel.PlanformArea;
                }

                return singleSideArea > 0f ? (weightedChordSum / singleSideArea) : 0f;
            }
        }

        public float MeanAerodynamicChord
        {
            get
            {
                float weightedMACSum = 0f;
                float singleSideArea = 0f;

                foreach (AirfoilGeometry panel in geometryData)
                {
                    float panelMac = AeroMath.MeanAerodynamicChord(panel.rootChord, panel.tipChord);
                    weightedMACSum += panelMac * panel.PlanformArea;
                    singleSideArea += panel.PlanformArea;
                }

                return singleSideArea > 0f ? (weightedMACSum / singleSideArea) : 0f;
            }
        }

        public float WingSpan
        {
            get
            {
                float wingSpan = 0f;

                foreach (AirfoilGeometry geometry in geometryData)
                    wingSpan += geometry.span;

                return 2f * wingSpan;
            }
        }

        public float AspectRatio
        {
            get { return AeroMath.AspectRatio(WingSpan, PlanformArea); }
        }

        public float TaperRatio
        {
            get { return geometryData[^1].tipChord / geometryData[0].rootChord; }
        }

        public float AverageSweep
        {
            get
            {
                float weightedSweepSum = 0f;
                float singleSideArea = 0f;

                foreach (AirfoilGeometry panel in geometryData)
                {
                    weightedSweepSum += panel.sweep * panel.PlanformArea;
                    singleSideArea += panel.PlanformArea;
                }

                return singleSideArea > 0f ? weightedSweepSum / singleSideArea : 0f;
            }
        }

        public void OnValidate()
        {
            // previous segment tip chord = next segment root chord
            // previous segment incidence + twist = next segment incidence
        }
    }
}
