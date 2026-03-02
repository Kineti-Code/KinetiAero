using Assets.Scripts.Aircraft;
using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Aircraft), typeof(PlayerInput))]
public class AircraftController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private InputActionAsset aircraftInputAsset;
    private PlayerInput playerInput;

    [Header("General")]
    private bool controlFlapsKeyboard; // Allows the F key to act as a switch between thrust and flap controls

    [Header("Channels")]
    [SerializeField] private string rollChannel;
    [SerializeField] private string pitchChannel;
    [SerializeField] private string yawChannel;
    [SerializeField] private string allEnginesChannel;
    [SerializeField] private string engine1Channel;
    [SerializeField] private string engine2Channel;
    [SerializeField] private string flapChannel;

    [Header("Thrust Settings")]
    [SerializeField] private float thrustSettingDelay = 0.25f;
    private bool changingThrustSetting;
    private float targetThrustSetting;
    private float TargetThrustSetting
    {
        get => targetThrustSetting;
        set
        {
            targetThrustSetting = Mathf.Clamp01(value);
            Debug.Log($"Setting target thrust: {targetThrustSetting * 100:F0}%");

            OnControlChanged?.Invoke(allEnginesChannel, targetThrustSetting); // "All" will be a special keyword that sets thrust for all engines. Each engine will also listen for its own specific ID.
        }
    }
    private float thrustDelta;
    private float lastThrustIncrementTime;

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

    private void Awake()
    {
        playerInput = GetComponent<PlayerInput>();

        // Setup the asset here instead of Start
        playerInput.actions = Instantiate(aircraftInputAsset);
        playerInput.currentActionMap = playerInput.actions.FindActionMap("Airplane");

        // Now get and initialize actions
        GetInputActions();
        InitializeActions();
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

    private void OnTurn(InputAction.CallbackContext context)
    {
        if (context.canceled)
        {
            Debug.Log("Setting turn amount: 0");
            return;
        }

        float targetTurnAmount = context.ReadValue<float>();
        float normalizedTurnAmount = NormalizeControl(targetTurnAmount);

        Debug.Log($"Setting normalized turn amount: {normalizedTurnAmount}");

        OnControlChanged?.Invoke(rollChannel, targetTurnAmount);
    }

    private void OnPitch(InputAction.CallbackContext context)
    {
        if (context.canceled)
        {
            Debug.Log("Setting pitch amount: 0");
            return;
        }

        float targetPitchAmount = context.ReadValue<float>();
        float normalizedPitchAmount = NormalizeControl(targetPitchAmount);

        Debug.Log($"Setting normalized pitch amount: {normalizedPitchAmount}");

        OnControlChanged?.Invoke(pitchChannel, normalizedPitchAmount);
    }

    private void OnSetRudder(InputAction.CallbackContext context)
    {
        if (context.canceled)
        {
            Debug.Log("Setting rudder amount: 0");
            return;
        }

        float targetRudderSetting = context.ReadValue<float>();
        float normalizedRudderSetting = NormalizeControl(targetRudderSetting);

        Debug.Log($"Setting rudder amount: {normalizedRudderSetting}");

        OnControlChanged?.Invoke(yawChannel, normalizedRudderSetting);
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
        if (lastThrustIncrementTime < thrustSettingDelay) return;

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

        SetFlaps((int)context.ReadValue<float>());
    }

    private void OnSetFlapsGamepad(InputAction.CallbackContext context)
    {
        if (!context.performed) return;

        controlFlapsKeyboard = false;
        SetFlaps((int)context.ReadValue<float>());
    }

    private void SetFlaps(int flapDelta)
    {
        Debug.Log($"Changing flap setting by {flapDelta}");

        OnControlChanged?.Invoke(flapChannel, NormalizeControl(flapDelta));
    }
}
