using UnityEngine;
using UnityEngine.InputSystem;
using DG.Tweening;

public enum InputState
{
    Idle,
    UsingCleaningTool,
    PlacingFurniture,
}

public class InputManager : SingletonMonoBehaviour<InputManager>
{
    [Header("Layer Setup")]
    public LayerMask boxLayer;

    private InputState _currentState = InputState.Idle;
    public InputState CurrentState
    {
        get => _currentState;
        set
        {
            if (_currentState == value) return;
            ExitState(_currentState);
            _currentState = value;
            EnterState(_currentState);
        }
    }

    private InputSystem_Actions _inputActions;
    private InputAction _placeAction;
    private InputAction _rotateAction;
    private InputAction _mousePositionAction;
    private InputAction _idleClickAction;

    private Camera mainCam;

    public Vector2 MousePosition => _mousePositionAction.ReadValue<Vector2>();

    private void Awake()
    {
        _inputActions = new InputSystem_Actions();

        var furnitureMap = _inputActions.FurniturePlacement;
        _placeAction = furnitureMap.Place;
        _rotateAction = furnitureMap.Rotate;
        _mousePositionAction = furnitureMap.MousePosition;

        _idleClickAction = _placeAction;
    }

    private void Start()
    {
        mainCam = Camera.main;
        EnterState(_currentState);
    }

    private void OnDestroy()
    {
        ExitState(_currentState);
        _inputActions?.Dispose();
    }

    private void EnterState(InputState state)
    {
        switch (state)
        {
            case InputState.Idle:
                _inputActions.FurniturePlacement.Enable();
                _idleClickAction.performed += OnIdleClickPerformed;
                break;

            case InputState.PlacingFurniture:
                _inputActions.FurniturePlacement.Enable();
                _placeAction.performed += OnPlacePerformed;
                _rotateAction.performed += OnRotatePerformed;
                break;

            case InputState.UsingCleaningTool:
                break;
        }

        Debug.Log($"[InputManager] Enter state: {state}");
    }

    private void ExitState(InputState state)
    {
        switch (state)
        {
            case InputState.Idle:
                _idleClickAction.performed -= OnIdleClickPerformed;
                break;

            case InputState.PlacingFurniture:
                _placeAction.performed -= OnPlacePerformed;
                _rotateAction.performed -= OnRotatePerformed;

                if (FurniturePlacementSystem.Instance != null && FurniturePlacementSystem.Instance.IsDragging)
                {
                    FurniturePlacementSystem.Instance.CancelPlacement();
                }
                break;

            case InputState.UsingCleaningTool:
                break;
        }

        Debug.Log($"[InputManager] Exit state: {state}");
    }

    public void StartPlacingFurniture() => CurrentState = InputState.PlacingFurniture;
    public void StartUsingCleaningTool() => CurrentState = InputState.UsingCleaningTool;
    public void GoIdle() => CurrentState = InputState.Idle;

    private void OnIdleClickPerformed(InputAction.CallbackContext ctx)
    {
        if (TryInteractWithBox()) return;
        TryPickUpFromIdle();
    }

    private bool TryInteractWithBox()
    {
        if (boxLayer == 0) return false;

        Ray ray = mainCam.ScreenPointToRay(MousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, boxLayer))
        {
            var box = hit.collider.GetComponentInParent<BoxManager>();
            if (box != null)
            {
                box.Interact();
                return true;
            }
        }
        return false;
    }

    private void TryPickUpFromIdle()
    {
        if (FurniturePlacementSystem.Instance == null) return;

        Ray ray = mainCam.ScreenPointToRay(MousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, FurniturePlacementSystem.Instance.FurnitureLayer))
            return;

        CurrentState = InputState.PlacingFurniture;
        FurniturePlacementSystem.Instance.StartPlacement(hit.transform);
    }

    private void OnPlacePerformed(InputAction.CallbackContext ctx)
    {
        if (FurniturePlacementSystem.Instance == null) return;

        if (!FurniturePlacementSystem.Instance.IsDragging)
        {
            TryPickUp();
        }
        else
        {
            FurniturePlacementSystem.Instance.DropFurniture(() => {
                GoIdle();
            });
        }
    }

    private void OnRotatePerformed(InputAction.CallbackContext ctx)
    {
        if (FurniturePlacementSystem.Instance != null && FurniturePlacementSystem.Instance.IsDragging)
        {
            FurniturePlacementSystem.Instance.RotateFurniture();
        }
    }

    private void TryPickUp()
    {
        if (FurniturePlacementSystem.Instance == null) return;

        Ray ray = mainCam.ScreenPointToRay(MousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, FurniturePlacementSystem.Instance.FurnitureLayer))
        {
            FurniturePlacementSystem.Instance.StartPlacement(hit.transform);
        }
    }
}