using Assets.Scripts.Aircraft;
using Assets.Scripts.Aircraft.Data.AircraftProfiles;
using Assets.Scripts.Aircraft.Types.Static;
using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Aircraft), typeof(PlayerInput))]
public class AircraftController : MonoBehaviour, IAircraftComponent
{
    [SerializeField] private ControllerData data;

    #region Private Data

    [Header("References")]
    private PlayerInput playerInput;

    [Header("General")]
    private bool controlFlapsKeyboard; // Allows the F key to act as a switch between thrust and flap controls

    [Header("Thrust Settings")]
    private bool changingThrustSetting;
    private float targetThrustSetting;
    private float TargetThrustSetting
    {
        get => targetThrustSetting;
        set
        {
            targetThrustSetting = Mathf.Clamp01(value);
            Debug.Log($"Setting target thrust: {targetThrustSetting * 100:F0}%");

            OnControlChanged?.Invoke(data.channels.allEnginesChannel, targetThrustSetting); // "All" will be a special keyword that sets thrust for all engines. Each engine will also listen for its own specific ID.
        }
    }
    private float thrustDelta;
    private float lastThrustIncrementTime;

    [Header("Flap Settings")]
    private int currentFlapIndex;
    private int CurrentFlapIndex
    {
        get => currentFlapIndex;
        set
        {
            if (value < 0 || value >= data.flapDetentProfile.detents.Length) return;

            currentFlapIndex = value;

            float normalizedFlapPreset = (float)currentFlapIndex / (data.flapDetentProfile.detents.Length - 1);
            OnControlChanged?.Invoke(data.channels.flapChannel, normalizedFlapPreset);
        }
    }

    [Header("Input Actions")]
    private InputAction turnAction;
    private InputAction pitchAction;
    private InputAction rudderAction;
    private InputAction thrustAction;
    private InputAction controlFlapsAction;
    private InputAction setFlapsKeyboardAction;
    private InputAction setFlapsGamepadAction;

    /// <summary>
    /// Called when the value of a control is changed. The string is the name of the channel being changed,
    /// and the float represents a normalized control value where 0 is the minimum and 1 is the maximum.
    /// </summary>
    public event Action<string, float> OnControlChanged;

    #endregion

    private void Awake()
    {
        playerInput = GetComponent<PlayerInput>();

        // Setup the asset here instead of Start
        playerInput.actions = Instantiate(data.inputActionAsset);
        playerInput.currentActionMap = playerInput.actions.FindActionMap("Airplane");

        // Now get and initialize actions
        GetInputActions();
        InitializeActions();
    }

    private void Start()
    {
        CurrentFlapIndex = data.startingFlapIndex;
    }

    private void OnEnable()
    {
        // The Input System automatically enables the PlayerInput actions 
        // if 'Auto-Enable' is checked on the component.
        playerInput.actions.Enable();
    }

    private void OnDisable()
    {
        DeInitializeActions();
    }

    private void GetInputActions()
    {
        var actionMap = playerInput.actions.FindActionMap("Airplane");

        turnAction = actionMap.FindAction("Turn");
        pitchAction = actionMap.FindAction("Pitch");
        rudderAction = actionMap.FindAction("Rudder");
        thrustAction = actionMap.FindAction("Set Thrust");
        controlFlapsAction = actionMap.FindAction("Control Flaps");
        setFlapsKeyboardAction = actionMap.FindAction("Set Flaps Keyboard");
        setFlapsGamepadAction = actionMap.FindAction("Set Flaps Gamepad");
    }

    private void InitializeActions()
    {
        turnAction.performed += OnTurn;
        turnAction.canceled += OnTurn;

        pitchAction.performed += OnPitch;
        pitchAction.canceled += OnPitch;

        rudderAction.performed += OnSetRudder;
        rudderAction.canceled += OnSetRudder;

        thrustAction.performed += OnSetThrust;
        thrustAction.canceled += OnSetThrust;

        controlFlapsAction.performed += OnSetFlapsControl;
        controlFlapsAction.canceled += OnSetFlapsControl;

        setFlapsKeyboardAction.performed += OnSetFlapsKeyboard;
        setFlapsKeyboardAction.canceled += OnSetFlapsKeyboard;

        setFlapsGamepadAction.performed += OnSetFlapsGamepad;
        setFlapsGamepadAction.canceled += OnSetFlapsGamepad;
    }

    private void DeInitializeActions()
    {
        turnAction.performed -= OnTurn;
        turnAction.canceled -= OnTurn;

        pitchAction.performed -= OnPitch;
        pitchAction.canceled -= OnPitch;

        rudderAction.performed -= OnSetRudder;
        rudderAction.canceled -= OnSetRudder;

        thrustAction.performed -= OnSetThrust;
        thrustAction.canceled -= OnSetThrust;

        controlFlapsAction.performed -= OnSetFlapsControl;
        controlFlapsAction.canceled -= OnSetFlapsControl;

        setFlapsKeyboardAction.performed -= OnSetFlapsKeyboard;
        setFlapsKeyboardAction.canceled -= OnSetFlapsKeyboard;

        setFlapsGamepadAction.performed -= OnSetFlapsGamepad;
        setFlapsGamepadAction.canceled -= OnSetFlapsGamepad;
    }

    /// <summary>
    /// Converts a number between -1 and 1 to something between 0 and 1.
    /// Passing zero would return a value of 0.5.
    /// </summary>
    /// <param name="rawControl">Raw input (between -1 and 1).</param>
    /// <returns>Normalized control between 0 and 1.</returns>
    private static float NormalizeControl(float rawControl)
    {
        return (rawControl + 1) * 0.5f;
    }

    public void Serialize(IAircraftData data)
    {
        var controllerData = data as ControllerData;
        this.data = controllerData;
    }

    private void OnTurn(InputAction.CallbackContext context)
    {
        float targetTurnAmount;

        if (context.canceled) targetTurnAmount = 0f;
        else targetTurnAmount = context.ReadValue<float>();
        
        float normalizedTurnAmount = NormalizeControl(targetTurnAmount);

        OnControlChanged?.Invoke(data.channels.rollChannel, normalizedTurnAmount);
    }

    private void OnPitch(InputAction.CallbackContext context)
    {
        float targetPitchAmount;

        if (context.canceled) targetPitchAmount = 0f;
        else targetPitchAmount = context.ReadValue<float>();
        
        float normalizedPitchAmount = NormalizeControl(targetPitchAmount);

        OnControlChanged?.Invoke(data.channels.pitchChannel, normalizedPitchAmount);
    }

    private void OnSetRudder(InputAction.CallbackContext context)
    {
        float targetRudderSetting;

        if (context.canceled) targetRudderSetting = 0f;
        else targetRudderSetting = context.ReadValue<float>();

        float normalizedRudderSetting = NormalizeControl(targetRudderSetting);

        OnControlChanged?.Invoke(data.channels.yawChannel, normalizedRudderSetting);
    }

    private void OnSetThrust(InputAction.CallbackContext context)
    {
        if (controlFlapsKeyboard || context.canceled)
        {
            thrustDelta = 0f;
            lastThrustIncrementTime = 0f;
            changingThrustSetting = false;
            return;
        }

        thrustDelta = (int)context.ReadValue<float>() / 100f; // Divide to convert from whole numbers to decimals
        changingThrustSetting = true;
        TargetThrustSetting += thrustDelta;
    }

    private void Update()
    {
        UpdateTargetThrust();
    }

    private void UpdateTargetThrust()
    {
        if (!changingThrustSetting) return;

        lastThrustIncrementTime += Time.deltaTime;
        if (lastThrustIncrementTime < data.thrustSetDelay) return;

        TargetThrustSetting += thrustDelta;
        lastThrustIncrementTime = 0f;
    }

    private void OnSetFlapsControl(InputAction.CallbackContext context)
    {
        controlFlapsKeyboard = context.performed;
    }

    private void OnSetFlapsKeyboard(InputAction.CallbackContext context)
    {
        if (!controlFlapsKeyboard || !context.performed) return;

        CurrentFlapIndex += Mathf.RoundToInt(context.ReadValue<float>());
    }

    private void OnSetFlapsGamepad(InputAction.CallbackContext context)
    {
        if (!context.performed) return;

        controlFlapsKeyboard = false;
        CurrentFlapIndex += Mathf.RoundToInt(context.ReadValue<float>());
    }
}
