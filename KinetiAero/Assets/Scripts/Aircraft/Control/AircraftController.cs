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

            OnThrustChanged?.Invoke("All", targetThrustSetting); // "All" will be a special keyword that sets thrust for all engines. Each engine will also listen for its own specific ID.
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

    public event Action<ControlChannel, float> OnControlSurfaceChanged;
    public event Action<string, float> OnThrustChanged;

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

    private void OnTurn(InputAction.CallbackContext context)
    {
        if (context.canceled)
        {
            Debug.Log("Setting turn amount: 0");
            return;
        }

        float targetTurnAmount = context.ReadValue<float>();
        Debug.Log($"Setting turn amount: {targetTurnAmount}");

        OnControlSurfaceChanged?.Invoke(ControlChannel.Roll, targetTurnAmount);
    }

    private void OnPitch(InputAction.CallbackContext context)
    {
        if (context.canceled)
        {
            Debug.Log("Setting pitch amount: 0");
            return;
        }

        float targetPitchAmount = context.ReadValue<float>();
        Debug.Log($"Setting pitch amount: {targetPitchAmount}");

        OnControlSurfaceChanged?.Invoke(ControlChannel.Pitch, targetPitchAmount);
    }

    private void OnSetRudder(InputAction.CallbackContext context)
    {
        if (context.canceled)
        {
            Debug.Log("Setting rudder amount: 0");
            return;
        }

        float targetRudderSetting = context.ReadValue<float>();
        Debug.Log($"Setting rudder amount: {targetRudderSetting}");

        OnControlSurfaceChanged?.Invoke(ControlChannel.Yaw, targetRudderSetting);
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

        OnControlSurfaceChanged?.Invoke(ControlChannel.Flap, flapDelta);
    }
}
