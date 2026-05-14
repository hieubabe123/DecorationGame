using UnityEngine;
using UnityEngine.InputSystem;

public enum InputState
{
    Idle,
    UsingCleaningTool,
    PlacingFurniture,
}

public class InputManager : SingletonMonoBehaviour<InputManager>
{
    // ─── Inspector ─────────────────────────────────────────────────────────────

    [Header("Layer Setup")]
    [Tooltip("Layer gán cho các model nội thất")]
    public LayerMask furnitureLayer;
    [Tooltip("Layer gán cho sàn nhà, tường, hoặc mặt bàn")]
    public LayerMask placementSurfaceLayer;
    [Tooltip("Layer gán cho các hộp đồ (BoxManager)")]
    public LayerMask boxLayer;

    [Header("Drag Settings")]
    [Tooltip("Tốc độ bám theo chuột (càng nhỏ càng có cảm giác nặng/trễ)")]
    public float smoothSpeed = 15f;
    [Tooltip("Góc xoay mỗi khi nhấn chuột phải")]
    public float rotationAmount = 45f;
    [Tooltip("Độ thu nhỏ khi chiếu ray 4 góc (tránh false positive ở cạnh)")]
    [Range(0f, 0.2f)] public float cornerInset = 0.05f;

    // ─── State Machine ─────────────────────────────────────────────────────────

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
    private InputAction _placeAction;         // FurniturePlacement — cầm/thả đồ
    private InputAction _rotateAction;        // FurniturePlacement — xoay đồ
    private InputAction _mousePositionAction; // FurniturePlacement — vị trí chuột
    private InputAction _idleClickAction;     // Idle — click chuột trái để tương tác hộp
    private InputAction _cleanAction;         // (TODO) UsingCleaningTool

    // ─── Furniture Placement State ─────────────────────────────────────────────

    private Camera mainCam;
    private Transform currentFurniture;
    private Collider currentFurnitureCol;
    private FurnitureController currentFurnitureCtrl;
    private bool isDragging = false;
    private float lastSurfaceY = 0f;
    private float cachedHalfHeight = 0f;
    private Vector3 lastTargetPosition;

    // Layer mask tổng hợp: sàn/tường + furniture đã đặt
    private LayerMask AllSurfacesMask => placementSurfaceLayer | furnitureLayer;

    // ─── Lifecycle ─────────────────────────────────────────────────────────────

    private void Awake()
    {
        _inputActions = new InputSystem_Actions();

        // Lấy tất cả action cần dùng (chưa enable gì cả — để EnterState xử lý)
        var furnitureMap     = _inputActions.FurniturePlacement;
        _placeAction         = furnitureMap.Place;
        _rotateAction        = furnitureMap.Rotate;
        _mousePositionAction = furnitureMap.MousePosition;

        // Dùng lại action Place (chuột trái) cho tương tác ở Idle state
        _idleClickAction = _placeAction;
    }

    private void Start()
    {
        mainCam = Camera.main;

        // Bắt đầu ở Idle — không có action map nào được enable
        EnterState(_currentState);
    }

    private void OnDestroy()
    {
        // Đảm bảo cleanup khi object bị destroy
        ExitState(_currentState);
        _inputActions?.Dispose();
    }

    private void Update()
    {
        // Chỉ update vị trí furniture khi đang ở PlacingFurniture và đang cầm vật
        if (_currentState == InputState.PlacingFurniture && isDragging)
            UpdateFurniturePosition();
    }

    // ─── State Machine Core ────────────────────────────────────────────────────

    private void EnterState(InputState state)
    {
        switch (state)
        {
            case InputState.Idle:
                // Enable FurniturePlacement map chỉ để đọc chuột trái + vị trí chuột
                _inputActions.FurniturePlacement.Enable();
                _idleClickAction.performed += OnIdleClickPerformed;
                break;

            case InputState.PlacingFurniture:
                // FurniturePlacement map đã được enable từ Idle, giữ nguyên
                _placeAction.performed  += OnPlacePerformed;
                _rotateAction.performed += OnRotatePerformed;
                break;

            case InputState.UsingCleaningTool:
                // TODO: Enable cleaning tool action map khi có
                // _inputActions.CleaningTool.Enable();
                // _cleanAction.performed += OnCleanPerformed;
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
                _inputActions.FurniturePlacement.Disable();
                break;

            case InputState.PlacingFurniture:
                _placeAction.performed  -= OnPlacePerformed;
                _rotateAction.performed -= OnRotatePerformed;
                // Disable map chỉ khi quay về Idle sẽ tự Disable
                // Nếu không về Idle mà sang state khác, Disable luôn
                if (_currentState != InputState.Idle)
                    _inputActions.FurniturePlacement.Disable();

                // Force drop nếu đang cầm vật khi thoát state
                if (isDragging)
                    CancelPlacement();
                break;

            case InputState.UsingCleaningTool:
                // TODO: Disable cleaning tool action map khi có
                // _cleanAction.performed -= OnCleanPerformed;
                // _inputActions.CleaningTool.Disable();
                break;
        }

        Debug.Log($"[InputManager] Exit state: {state}");
    }

    // ─── Public API ────────────────────────────────────────────────────────────

    public void StartPlacingFurniture() => CurrentState = InputState.PlacingFurniture;
    public void StartUsingCleaningTool() => CurrentState = InputState.UsingCleaningTool;
    public void GoIdle() => CurrentState = InputState.Idle;

    // ─── Idle — Input Callbacks ────────────────────────────────────────────────

    /// <summary>
    /// Chuột trái ở state Idle: raycast tìm BoxManager và gọi Interact().
    /// </summary>
    private void OnIdleClickPerformed(InputAction.CallbackContext ctx)
    {
        TryInteractWithBox();
    }

    private void TryInteractWithBox()
    {
        if (boxLayer == 0) return; // Layer chưa được set trong Inspector

        Vector2 mousePos = _mousePositionAction.ReadValue<Vector2>();
        Ray ray = mainCam.ScreenPointToRay(mousePos);

        if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, boxLayer))
        {
            // GetComponentInParent để hỗ trợ cả trường hợp collider nằm ở child object
            var box = hit.collider.GetComponentInParent<BoxManager>();
            box?.Interact();
        }
    }

    // ─── PlacingFurniture — Input Callbacks ────────────────────────────────────

    /// <summary>
    /// Chuột trái: chưa cầm → pickup; đang cầm → drop.
    /// </summary>
    private void OnPlacePerformed(InputAction.CallbackContext ctx)
    {
        if (!isDragging)
            TryPickUp();
        else
            DropFurniture();
    }

    /// <summary>
    /// Chuột phải: xoay furniture đang cầm.
    /// </summary>
    private void OnRotatePerformed(InputAction.CallbackContext ctx)
    {
        if (isDragging)
            RotateFurniture();
    }

    // ─── PlacingFurniture — Core Logic ─────────────────────────────────────────

    private void TryPickUp()
    {
        Vector2 mousePos = _mousePositionAction.ReadValue<Vector2>();
        Ray ray = mainCam.ScreenPointToRay(mousePos);

        if (!Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, furnitureLayer))
            return;

        currentFurniture     = hit.transform;
        currentFurnitureCol  = currentFurniture.GetComponent<Collider>();
        currentFurnitureCtrl = currentFurniture.GetComponent<FurnitureController>();

        // Cache khoảng cách từ PIVOT đến ĐÁY MESH trước khi dispatch PickUpFurniture
        // (dispatch gọi OnPickedUp → col.enabled = false → col.bounds mất hiệu lực)
        if (currentFurnitureCtrl != null)
        {
            Bounds rb = currentFurnitureCtrl.GetCombinedRendererBounds();
            cachedHalfHeight = currentFurniture.position.y - rb.min.y;
        }
        else if (currentFurnitureCol != null)
        {
            cachedHalfHeight = currentFurniture.position.y - currentFurnitureCol.bounds.min.y;
        }
        else
            cachedHalfHeight = 0f;

        lastSurfaceY       = currentFurnitureCol != null
            ? currentFurnitureCol.bounds.min.y
            : currentFurniture.position.y;
        lastTargetPosition = currentFurniture.position;

        isDragging = true;
        if (currentFurnitureCtrl != null)
            EventDispatcher.Dispatch(new EventDefine.PickUpFurniture { Furniture = currentFurnitureCtrl });
    }

    private void UpdateFurniturePosition()
    {
        if (currentFurniture == null) return;

        Vector2 mousePos = _mousePositionAction.ReadValue<Vector2>();
        Ray ray = mainCam.ScreenPointToRay(mousePos);

        if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, AllSurfacesMask, QueryTriggerInteraction.Ignore))
        {
            lastSurfaceY       = hit.point.y;
            lastTargetPosition = ComputeSnappedPosition(hit.point);

            currentFurniture.position = Vector3.Lerp(
                currentFurniture.position,
                lastTargetPosition,
                Time.deltaTime * smoothSpeed
            );
        }
        else
        {
            // Fallback: chiếu ray lên mặt phẳng ngang tại lastSurfaceY
            Plane fallbackPlane = new Plane(Vector3.up, new Vector3(0f, lastSurfaceY, 0f));
            if (fallbackPlane.Raycast(ray, out float enter))
            {
                lastTargetPosition = ComputeSnappedPosition(ray.GetPoint(enter));

                currentFurniture.position = Vector3.Lerp(
                    currentFurniture.position,
                    lastTargetPosition,
                    Time.deltaTime * smoothSpeed
                );
            }
        }

        currentFurnitureCtrl?.UpdatePlacementValidity();
    }

    /// <summary>
    /// Chiếu 4 ray xuống từ 4 góc đáy của furniture (tính theo rotation hiện tại).
    /// Tìm surface cao nhất → tránh furniture bị lơ lửng hoặc ngập vào bề mặt.
    /// </summary>
    private Vector3 ComputeSnappedPosition(Vector3 mouseHitXZ)
    {
        float highestSurface = mouseHitXZ.y;

        if (currentFurnitureCtrl != null)
        {
            Bounds b             = currentFurnitureCtrl.GetCombinedRendererBounds();
            float hx             = Mathf.Max(b.extents.x - cornerInset, 0.02f);
            float hz             = Mathf.Max(b.extents.z - cornerInset, 0.02f);
            float rayStartOffset = cachedHalfHeight + 1f;
            float rayLength      = cachedHalfHeight * 2f + 2f;

            Vector3[] localCorners =
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3( hx, 0f, -hz),
                new Vector3(-hx, 0f,  hz),
                new Vector3( hx, 0f,  hz),
            };

            foreach (var lc in localCorners)
            {
                Vector3 worldCorner = mouseHitXZ + currentFurniture.rotation * lc;
                Vector3 rayOrigin   = new Vector3(worldCorner.x, mouseHitXZ.y + rayStartOffset, worldCorner.z);

                if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit h, rayLength, AllSurfacesMask, QueryTriggerInteraction.Ignore))
                {
                    if (h.point.y > highestSurface)
                        highestSurface = h.point.y;
                }
            }
        }

        return new Vector3(mouseHitXZ.x, highestSurface + cachedHalfHeight, mouseHitXZ.z);
    }

    private void DropFurniture()
    {
        if (currentFurniture == null) return;

        // Snap về vị trí đích chính xác (Lerp có thể chưa hoàn thành)
        currentFurniture.position = lastTargetPosition;

        if (currentFurnitureCtrl != null)
        {
            // TryDrop() kiểm tra validity VÀ re-enable col.enabled = true
            bool placed = currentFurnitureCtrl.TryDrop();
            if (placed)
                EventDispatcher.Dispatch(new EventDefine.PlaceFurniture { Furniture = currentFurnitureCtrl });
        }

        ClearDragState();
    }

    /// <summary>
    /// Hủy bỏ việc cầm furniture mà không đặt xuống (ví dụ: thoát khỏi PlacingFurniture state).
    /// </summary>
    private void CancelPlacement()
    {
        if (currentFurniture == null) return;

        // Trả furniture về vị trí gốc và restore collider
        currentFurnitureCtrl?.TryDrop();
        ClearDragState();
    }

    private void ClearDragState()
    {
        isDragging           = false;
        currentFurniture     = null;
        currentFurnitureCol  = null;
        currentFurnitureCtrl = null;
        cachedHalfHeight     = 0f;
    }

    private void RotateFurniture()
    {
        currentFurniture?.Rotate(Vector3.up, rotationAmount);
    }
}