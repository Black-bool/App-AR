using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

[RequireComponent(typeof(ARPlane))]
public class ARWallPlaneClassifier : MonoBehaviour
{
    [Tooltip("Tên Layer đã tạo ở Bước 1")]
    public string wallLayerName = "ARWall";

    [Tooltip("Bật nếu muốn ẩn lưới hiển thị trên tường nhưng vẫn giữ tường chặn va chạm")]
    public bool hideWallVisuals = false;

    private ARPlane _arPlane;
    private MeshRenderer _meshRenderer;
    private LineRenderer _lineRenderer;
    private int _wallLayer;
    private int _defaultLayer;

    private void Awake()
    {
        _arPlane = GetComponent<ARPlane>();
        _meshRenderer = GetComponent<MeshRenderer>();
        _lineRenderer = GetComponent<LineRenderer>();

        _defaultLayer = gameObject.layer;
        _wallLayer = LayerMask.NameToLayer(wallLayerName);
    }

    private void OnEnable()
    {
        _arPlane.boundaryChanged += OnBoundaryChanged;
        UpdateWallState();
    }

    private void OnDisable()
    {
        _arPlane.boundaryChanged -= OnBoundaryChanged;
    }

    private void OnBoundaryChanged(ARPlaneBoundaryChangedEventArgs args)
    {
        UpdateWallState();
    }

    private void UpdateWallState()
    {
        if (_wallLayer == -1) return;

        bool isVertical = _arPlane.alignment == PlaneAlignment.Vertical;
        SetLayerRecursively(gameObject, isVertical ? _wallLayer : _defaultLayer);

        // Dùng forceRenderingOff để ẩn lưới mà không xung đột với ARPlaneMeshVisualizer
        // và vẫn giữ MeshCollider hoạt động bình thường
        bool shouldHide = isVertical && hideWallVisuals;
        if (_meshRenderer != null) _meshRenderer.forceRenderingOff = shouldHide;
        if (_lineRenderer != null) _lineRenderer.forceRenderingOff = shouldHide;
    }

    private void SetLayerRecursively(GameObject obj, int layer)
    {
        obj.layer = layer;
        foreach (Transform child in obj.transform)
        {
            SetLayerRecursively(child.gameObject, layer);
        }
    }
}