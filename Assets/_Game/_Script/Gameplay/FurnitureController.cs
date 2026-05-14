using System.Collections.Generic;
using UnityEngine;

public enum FurnitureType
{
    OnFloor,
    OnWall,
    OnCeiling,
    OnOtherFurniture
}

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class FurnitureController : MonoBehaviour
{
    [Header("Visual Feedback")]
    [Tooltip("Màu hiển thị khi không thể đặt xuống (bị lấp)")]
    public Color invalidColor = new Color(1f, 0f, 0f, 0.5f);

    [Header("Placement Check")]
    [Tooltip("Layer của các vật cản cần kiểm tra (tường, furniture khác, v.v.). KHÔNG bao gồm PlacementSurface.")]
    public LayerMask obstacleLayers;
    [Tooltip("Thu nhỏ bounds khi kiểm tra overlap để tránh false positive ở viền tiếp xúc (m)")]
    [Range(0f, 0.1f)] public float overlapShrink = 0.02f;

    [SerializeField] private FurnitureType furnitureType = FurnitureType.OnFloor;

    private Rigidbody rb;
    private Collider col;
    private Renderer[] renderers;
    private bool isDragging = false;
    private bool _isValidPlacement = true;

    public bool IsValidPlacement => _isValidPlacement;

    // Buffer tái sử dụng để tránh GC alloc mỗi frame
    private readonly Collider[] _overlapBuffer = new Collider[16];

    private Dictionary<Renderer, Color[]> originalColors = new Dictionary<Renderer, Color[]>();

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
        renderers = GetComponentsInChildren<Renderer>();

        foreach (var rend in renderers)
        {
            Color[] colors = new Color[rend.materials.Length];
            for (int i = 0; i < rend.materials.Length; i++)
            {
                if (rend.materials[i].HasProperty("_Color"))
                    colors[i] = rend.materials[i].color;
            }
            originalColors.Add(rend, colors);
        }
    }

    private void OnEnable()
    {
        EventDispatcher.AddListener<EventDefine.PickUpFurniture>(OnFurniturePickedUp);
    }

    private void OnDisable()
    {
        EventDispatcher.RemoveListener<EventDefine.PickUpFurniture>(OnFurniturePickedUp);
    }

    private void OnFurniturePickedUp(EventDefine.PickUpFurniture param)
    {
        if (param.Furniture == this)
            OnPickedUp();
    }

    /// <summary>
    /// Được gọi bởi InputManager khi người chơi click để nhấc đồ lên.
    /// </summary>
    public void OnPickedUp()
    {
        isDragging = true;
        _isValidPlacement = true;

        rb.isKinematic = true;

        // Disable collider hoàn toàn thay vì isTrigger = true.
        // Lý do: Unity không hỗ trợ trigger trên concave MeshCollider
        // (sẽ log lỗi "Triggers on concave MeshColliders are not supported").
        // Việc kiểm tra overlap được thực hiện chủ động bằng OverlapBox trên Renderer bounds,
        // nên không cần collider phải active trong lúc kéo.
        col.enabled = false;

        UpdateVisualFeedback();
    }

    /// <summary>
    /// Được gọi bởi InputManager mỗi frame trong lúc kéo để kiểm tra vị trí hợp lệ.
    /// Dùng Renderer bounds thay cho collider bounds vì collider đang bị disabled.
    /// </summary>
    public void UpdatePlacementValidity()
    {
        if (!isDragging) return;

        // Renderer bounds luôn đúng theo transform, không phụ thuộc vào collider
        Bounds bounds = GetCombinedRendererBounds();
        Vector3 center = bounds.center;
        Vector3 halfExtents = bounds.extents - Vector3.one * overlapShrink;
        halfExtents = Vector3.Max(halfExtents, Vector3.one * 0.001f); // Tránh giá trị âm

        // QueryTriggerInteraction.Ignore: chỉ phát hiện solid collider (non-trigger)
        int hitCount = Physics.OverlapBoxNonAlloc(
            center,
            halfExtents,
            _overlapBuffer,
            transform.rotation,
            obstacleLayers,
            QueryTriggerInteraction.Ignore
        );

        bool newValidity = hitCount == 0;
        if (newValidity != _isValidPlacement)
        {
            _isValidPlacement = newValidity;
            UpdateVisualFeedback();
        }
    }

    /// <summary>
    /// Được gọi bởi InputManager khi người chơi click lần 2 để thả đồ xuống.
    /// </summary>
    /// <returns>true nếu thả thành công, false nếu vị trí không hợp lệ</returns>
    public bool TryDrop()
    {
        if (!_isValidPlacement)
        {
            Debug.Log("Vị trí không hợp lệ! Đang bị cấn đồ khác.");
            return false;
        }

        isDragging = false;

        // Bật lại collider và giữ kinematic (đồ không tự đổ/lăn)
        col.enabled = true;
        rb.isKinematic = true;

        RestoreOriginalColors();
        return true;
    }

    // ─── Renderer Bounds ──────────────────────────────────────────────────────

    /// <summary>
    /// Tính bounding box bao trùm toàn bộ Renderer của furniture trong world space.
    /// Luôn cập nhật đúng theo transform, hoạt động kể cả khi collider bị disabled.
    /// </summary>
    public Bounds GetCombinedRendererBounds()
    {
        if (renderers == null || renderers.Length == 0)
            return new Bounds(transform.position, Vector3.one * 0.1f);

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);
        return b;
    }

    // ─── Visual Feedback ──────────────────────────────────────────────────────

    private void UpdateVisualFeedback()
    {
        if (_isValidPlacement)
            RestoreOriginalColors();
        else
            SetInvalidColor();
    }

    private void SetInvalidColor()
    {
        foreach (var rend in renderers)
        {
            foreach (var mat in rend.materials)
            {
                if (mat.HasProperty("_Color"))
                    mat.color = invalidColor;
            }
        }
    }

    private void RestoreOriginalColors()
    {
        foreach (var rend in renderers)
        {
            if (originalColors.TryGetValue(rend, out Color[] colors))
            {
                for (int i = 0; i < rend.materials.Length; i++)
                {
                    if (rend.materials[i].HasProperty("_Color"))
                        rend.materials[i].color = colors[i];
                }
            }
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (!isDragging) return;

        Gizmos.color = _isValidPlacement
            ? new Color(0f, 1f, 0f, 0.3f)
            : new Color(1f, 0f, 0f, 0.3f);

        Bounds b = GetCombinedRendererBounds();
        Vector3 halfExtents = b.extents - Vector3.one * overlapShrink;
        Gizmos.matrix = Matrix4x4.TRS(b.center, transform.rotation, Vector3.one);
        Gizmos.DrawCube(Vector3.zero, halfExtents * 2f);
    }
#endif
}