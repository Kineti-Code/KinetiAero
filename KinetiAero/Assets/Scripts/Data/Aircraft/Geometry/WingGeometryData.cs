using Assets.Scripts.Mathematics;
using System.Net.NetworkInformation;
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

        // TODO: Document stuff here
        #region Main Wing

        public float GetChordAtSemispanPosition(float semiSpanPosition)
        {
            float totalSemiSpan = WingSpan * 0.5f;
            float clampedSpanPosition = Mathf.Clamp(semiSpanPosition, 0f, totalSemiSpan);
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

        #endregion

        #region Aileron

        public float RollMomentArm(float fuselageRadius)
        {
            float sum = 0;

            foreach (AileronGeometryData aileron in controlGeometryData.aileronData)
            {
                float aileronCentroid = AileronCentroid(aileron);
                float aileronPlanformArea = AileronPlanformArea(aileron);

                sum += (aileronCentroid + fuselageRadius) * aileronPlanformArea;
            }
                
            return sum / AileronsPlanformArea;
        }

        public float WingChordAtAileron(AileronGeometryData aileron)
        {
            if (!controlGeometryData.HasAileron(aileron)) return 0f;

            float aileronCentroid = aileron.Centroid(WingSpan / 2f);
            return GetChordAtSemispanPosition(aileronCentroid);
        }

        public float AileronStartPos(AileronGeometryData aileron)
        {
            if (!controlGeometryData.HasAileron(aileron)) return 0f;

            return aileron.StartPos(WingSpan / 2f);
        }

        public float AileronCentroid(AileronGeometryData aileron)
        {
            if (!controlGeometryData.HasAileron(aileron)) return 0f;

            return aileron.Centroid(WingSpan / 2f);
        }
        
        public float AileronSpan(AileronGeometryData aileron)
        {
            if (!controlGeometryData.HasAileron(aileron)) return 0f;

            return aileron.Span(WingSpan / 2f);
        }

        public float AileronChord(AileronGeometryData aileron)
        {
            if (!controlGeometryData.HasAileron(aileron)) return 0f;

            return aileron.Chord(WingChordAtAileron(aileron));
        }

        public float AileronPlanformArea(AileronGeometryData aileron)
        {
            if (!controlGeometryData.HasAileron(aileron)) return 0f;

            return aileron.PlanformArea(WingSpan / 2f, WingChordAtAileron(aileron));
        }

        public float AileronsSpan
        {
            get
            {
                float totalSpan = 0f;

                foreach (AileronGeometryData aileron in controlGeometryData.aileronData)
                    totalSpan += aileron.Span(WingSpan / 2f);

                return totalSpan;
            }
        }

        public float AileronsPlanformArea
        {
            get
            {
                float planformArea = 0f;

                foreach (AileronGeometryData aileron in controlGeometryData.aileronData)
                    planformArea += aileron.PlanformArea(WingSpan / 2f, WingChordAtAileron(aileron));

                return planformArea;
            }
        }

        public float AileronControlEffectivenessDerivative
        {
            get
            {
                float liftCurveSlope = AeroMath.LiftSlope(AspectRatio, AngleUnit.Radians);
                float normalizationFactor = (2f * liftCurveSlope) / (PlanformArea * WingSpan);

                float controlEffectivenessMoment = 0f;

                foreach (AileronGeometryData aileron in controlGeometryData.aileronData)
                {
                    float aileronCentroid = aileron.Centroid(WingSpan / 2f);
                    float wingChordAtAileron = GetChordAtSemispanPosition(aileronCentroid);
                    float aileronChord = aileron.Chord(wingChordAtAileron);
                    float aileronPlanformArea = aileron.PlanformArea(WingSpan, wingChordAtAileron);

                    float localWingChord = GetChordAtSemispanPosition(aileronCentroid);
                    if (localWingChord <= 0f) continue;

                    float chordRatio = aileronChord / localWingChord;
                    float aileronEffectivenessFactor = Mathf.Min(1.2f * Mathf.Sqrt(chordRatio), 0.6f);

                    controlEffectivenessMoment += aileronEffectivenessFactor * aileronCentroid * aileronPlanformArea;
                }

                return 2f * normalizationFactor * controlEffectivenessMoment;
            }
        }

        #endregion

        public void OnValidate()
        {
            for (int i = 0; i < geometryData.Length; i++)
            {
                if (i == geometryData.Length - 1) break;

                AirfoilGeometry currentGeo = geometryData[i];
                AirfoilGeometry nextGeo = geometryData[i + 1];

                // current segment incidence + twist >= -90 and <= 90

                if (currentGeo.incidence + currentGeo.twist < -90f)
                    currentGeo.twist = -90f - currentGeo.incidence;
                else if (currentGeo.incidence + currentGeo.twist > 90f)
                    currentGeo.twist = 90f - currentGeo.incidence;

                // previous segment tip chord = next segment root chord
                nextGeo.rootChord = currentGeo.tipChord;

                // previous segment incidence + twist = next segment incidence
                nextGeo.incidence = currentGeo.incidence + currentGeo.twist;
            }
        }
    }
}
