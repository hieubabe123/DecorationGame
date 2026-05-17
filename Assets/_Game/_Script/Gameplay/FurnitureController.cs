using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class FurnitureController : MonoBehaviour
{
    [Header("Placement Check")]
    public LayerMask obstacleLayers;
    [Range(0f, 0.1f)] public float overlapShrink = 0.02f;
    [SerializeField] private PlacementType furnitureType;
    public PlacementType FurnitureType => furnitureType;
    
    public void SetFurnitureType(PlacementType type)
    {
        this.furnitureType = type;
    }

    private Rigidbody rb;
    private Collider col;
    private Renderer[] renderers;
    private FurnitureVisuals visuals;

    private bool isDragging = false;
    private bool _isValidPlacement = true;
    public bool IsValidPlacement => _isValidPlacement;

    private readonly Collider[] _overlapBuffer = new Collider[16];

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
        renderers = GetComponentsInChildren<Renderer>();
        visuals = GetComponent<FurnitureVisuals>();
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

    public void OnPickedUp()
    {
        isDragging = true;
        _isValidPlacement = true;
        rb.isKinematic = true;
        col.enabled = false;
        UpdateVisualFeedback();
    }

    public void UpdatePlacementValidity()
    {
        if (!isDragging) return;

        Bounds bounds = GetCombinedRendererBounds();
        Vector3 center = bounds.center;
        Vector3 halfExtents = bounds.extents - Vector3.one * overlapShrink;
        halfExtents = Vector3.Max(halfExtents, Vector3.one * 0.001f);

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

    public bool TryDrop()
    {
        if (!_isValidPlacement)
        {
            Debug.Log("Vị trí không hợp lệ! Đang bị cấn đồ khác.");
            return false;
        }

        isDragging = false;
        col.enabled = true;
        rb.isKinematic = true;
        visuals?.RestoreOriginalColors();
        return true;
    }

    public Bounds GetCombinedRendererBounds()
    {
        if (renderers == null || renderers.Length == 0)
            return new Bounds(transform.position, Vector3.one * 0.1f);

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);
        return b;
    }

    private void UpdateVisualFeedback()
    {
        if (visuals == null) return;
        if (_isValidPlacement)
            visuals.RestoreOriginalColors();
        else
            visuals.SetInvalidColor();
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