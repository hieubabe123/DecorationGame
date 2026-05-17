using UnityEngine;
using DG.Tweening;
using System;

public class FurniturePlacementSystem : SingletonMonoBehaviour<FurniturePlacementSystem>
{
    [Header("Layer Setup")]
    [Tooltip("Layer gán cho sàn nhà, tường, hoặc mặt bàn")]
    public LayerMask placementSurfaceLayer;
    [Tooltip("Layer gán cho các model nội thất")]
    public LayerMask furnitureLayer;

    [Header("Drag Settings")]
    [Tooltip("Tốc độ bám theo chuột (càng nhỏ càng có cảm giác nặng/trễ)")]
    public float smoothSpeed = 15f;
    [Tooltip("Góc xoay mỗi khi nhấn chuột phải")]
    public float rotationAmount = 45f;
    [Tooltip("Độ thu nhỏ khi chiếu ray 4 góc (tránh false positive ở cạnh)")]
    [Range(0f, 0.2f)] public float cornerInset = 0.05f;

    [Header("Drop Animation")]
    [Tooltip("Khoảng cách nhấc lên khi cầm đồ vật")]
    public float liftAmount = 0.2f;
    [Tooltip("Thời gian sập xuống khi đặt đồ vật")]
    public float dropDuration = 0.15f;
    [Tooltip("Hiệu ứng khi sập xuống")]
    public Ease dropEase = Ease.OutQuad;

    private Camera mainCam;
    private Transform currentFurniture;
    private Collider currentFurnitureCol;
    private FurnitureController currentFurnitureCtrl;

    private bool isDragging = false;
    private float lastSurfaceY = 0f;
    private float cachedHalfHeight = 0f;
    private Vector3 lastTargetPosition;
    private Vector3 dragOffset = Vector3.zero;

    private LayerMask AllSurfacesMask => placementSurfaceLayer | furnitureLayer;

    public bool IsDragging => isDragging;
    public LayerMask FurnitureLayer => furnitureLayer;

    private void Start()
    {
        mainCam = Camera.main;
    }

    private void Update()
    {
        if (isDragging)
        {
            UpdateFurniturePosition();
        }
    }

    public void StartPlacement(Transform furnitureTransform)
    {
        furnitureTransform.DOKill();

        currentFurniture = furnitureTransform;
        currentFurnitureCol = currentFurniture.GetComponent<Collider>();
        currentFurnitureCtrl = currentFurniture.GetComponent<FurnitureController>();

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
        {
            cachedHalfHeight = 0f;
        }

        if (currentFurnitureCol != null) currentFurnitureCol.enabled = false;

        Vector2 mousePos = InputManager.Instance.MousePosition;
        Ray ray = mainCam.ScreenPointToRay(mousePos);
        if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, AllSurfacesMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 snappedHit = ComputeSnappedPosition(hit.point);
            dragOffset = currentFurniture.position - snappedHit;
            dragOffset.y = 0f;
        }
        else
        {
            dragOffset = Vector3.zero;
        }

        lastSurfaceY = currentFurnitureCol != null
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

        Vector2 mousePos = InputManager.Instance.MousePosition;
        Ray ray = mainCam.ScreenPointToRay(mousePos);

        if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, AllSurfacesMask, QueryTriggerInteraction.Ignore))
        {
            lastSurfaceY = hit.point.y;
            lastTargetPosition = ComputeSnappedPosition(hit.point) + dragOffset;
            lastTargetPosition.y += liftAmount;

            currentFurniture.position = Vector3.Lerp(
                currentFurniture.position,
                lastTargetPosition,
                Time.deltaTime * smoothSpeed
            );
        }
        else
        {
            Plane fallbackPlane = new Plane(Vector3.up, new Vector3(0f, lastSurfaceY, 0f));
            if (fallbackPlane.Raycast(ray, out float enter))
            {
                lastTargetPosition = ComputeSnappedPosition(ray.GetPoint(enter)) + dragOffset;
                lastTargetPosition.y += liftAmount;

                currentFurniture.position = Vector3.Lerp(
                    currentFurniture.position,
                    lastTargetPosition,
                    Time.deltaTime * smoothSpeed
                );
            }
        }

        currentFurnitureCtrl?.UpdatePlacementValidity();
    }

    private Vector3 ComputeSnappedPosition(Vector3 mouseHitXZ)
    {
        float highestSurface = mouseHitXZ.y;

        if (currentFurnitureCtrl != null)
        {
            Bounds b = currentFurnitureCtrl.GetCombinedRendererBounds();
            float hx = Mathf.Max(b.extents.x - cornerInset, 0.02f);
            float hz = Mathf.Max(b.extents.z - cornerInset, 0.02f);
            float rayStartOffset = cachedHalfHeight + 1f;
            float rayLength = cachedHalfHeight * 2f + 2f;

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
                Vector3 rayOrigin = new Vector3(worldCorner.x, mouseHitXZ.y + rayStartOffset, worldCorner.z);

                if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit h, rayLength, AllSurfacesMask, QueryTriggerInteraction.Ignore))
                {
                    if (h.point.y > highestSurface)
                        highestSurface = h.point.y;
                }
            }
        }

        return new Vector3(mouseHitXZ.x, highestSurface + cachedHalfHeight, mouseHitXZ.z);
    }

    public void DropFurniture(Action onDropSuccess)
    {
        if (currentFurniture == null) return;

        Vector3 dropTargetPosition = lastTargetPosition;
        dropTargetPosition.y -= liftAmount;

        if (currentFurnitureCtrl != null)
        {
            bool placed = currentFurnitureCtrl.TryDrop();
            if (placed)
            {
                currentFurniture.DOKill();
                currentFurniture.DOMove(dropTargetPosition, dropDuration).SetEase(dropEase);

                EventDispatcher.Dispatch(new EventDefine.PlaceFurniture { Furniture = currentFurnitureCtrl });
                ClearDragState();
                onDropSuccess?.Invoke();
            }
        }
        else
        {
            currentFurniture.DOKill();
            currentFurniture.position = dropTargetPosition;
            ClearDragState();
            onDropSuccess?.Invoke();
        }
    }

    public void RotateFurniture()
    {
        if (currentFurniture != null)
        {
            currentFurniture.Rotate(Vector3.up, rotationAmount);
        }
    }

    public void CancelPlacement()
    {
        if (currentFurniture == null) return;

        currentFurnitureCtrl?.TryDrop();
        ClearDragState();
    }

    private void ClearDragState()
    {
        isDragging = false;
        currentFurniture = null;
        currentFurnitureCol = null;
        currentFurnitureCtrl = null;
        cachedHalfHeight = 0f;
        dragOffset = Vector3.zero;
    }
}
