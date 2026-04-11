using Assets.Scripts.Aircraft.Aerodynamics.Airfoil;
using Assets.Scripts.Aircraft.Types.Static;
using System;
using System.Collections;
using UnityEngine;

namespace Assets.Scripts.Aircraft.Control
{
    public abstract class BaseControlSurface<T> : MonoBehaviour where T : BaseControlSurfaceData
    {
        [SerializeField] protected T surfaceData;
        [SerializeField] protected InversionMode inversionMode = InversionMode.Standard;
        protected float InversionSign => (float)inversionMode;

        protected float currentAngle;
        protected Coroutine rotationRoutine;
        public event Action<float> OnSurfaceMoved;

        protected void Awake()
        {
            AircraftController controller = GetComponentInParent<AircraftController>();
            controller.OnControlChanged += FilterInput;
        }

        protected void FilterInput(string channel, float input)
        {
            if (channel == surfaceData.BaseProfile.channel) ProcessInput(input);
        }

        public abstract void ProcessInput(float input);
        public abstract float GetNormalizedRotation(float rawRotation);

        public virtual void Serialize(T surfaceData, InversionMode side)
        {
            this.surfaceData = surfaceData;
            this.inversionMode = side;
        }

        protected float InverseLerp(float min, float max, float angle)
        {
            if (Mathf.Approximately(min, max)) return 0;
            return (angle - min) / (max - min);
        }

        protected void StartRotation(float target)
        {
            if (rotationRoutine != null) StopCoroutine(rotationRoutine);
            rotationRoutine = StartCoroutine(RotateTo(target));
        }

        protected IEnumerator RotateTo(float target)
        {
            // We track the CURRENT local angle on our specific axis
            float currentAngle = surfaceData.BaseProfile.orientation == Airfoil.AirfoilOrientation.Horizontal
                                 ? transform.localEulerAngles.x
                                 : transform.localEulerAngles.y;

            // Unity's eulerAngles often wrap (e.g., -10 becomes 350). 
            // This helper ensures we stay in a clean -180 to 180 range.
            if (currentAngle > 180) currentAngle -= 360;

            while (Mathf.Abs(currentAngle - target) > 0.01f)
            {
                currentAngle = Mathf.MoveTowards(currentAngle, target, surfaceData.BaseProfile.travelSpeed * Time.deltaTime);

                // Apply only to the correct LOCAL axis
                if (surfaceData.BaseProfile.orientation == Airfoil.AirfoilOrientation.Horizontal)
                    transform.localRotation = Quaternion.Euler(currentAngle, 0, 0);
                else
                    transform.localRotation = Quaternion.Euler(0, currentAngle, 0);

                OnSurfaceMoved?.Invoke(GetNormalizedRotation(target));
                yield return null;
            }

            // Final snap to target
            if (surfaceData.BaseProfile.orientation == Airfoil.AirfoilOrientation.Horizontal)
                transform.localRotation = Quaternion.Euler(target, 0, 0);
            else
                transform.localRotation = Quaternion.Euler(0, target, 0);

            rotationRoutine = null;
        }
    }
}
