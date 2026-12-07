using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

[RequireComponent(typeof(ARPlane))]
public class ARPlaneQualityFilter : MonoBehaviour
{
    [Header("Bộ lọc chất lượng mặt phẳng")]
    [Tooltip("Diện tích tối thiểu (m2) để mặt phẳng được phép đặt đồ. Mặc định 0.25m2 (khoảng 50x50cm)")]
    public float minPlaneArea = 0.25f;

    [Tooltip("Bỏ tích nếu bạn đang dùng ARWallPlaneClassifier để tránh đè trạng thái hiển thị của tường đứng")]
    public bool filterVerticalPlanes = false;

    private ARPlane _arPlane;
    private MeshCollider _meshCollider;
    private MeshRenderer _meshRenderer;
    private LineRenderer _lineRenderer;

    private void Awake()
    {
        _arPlane = GetComponent<ARPlane>();
        _meshCollider = GetComponent<MeshCollider>();
        _meshRenderer = GetComponent<MeshRenderer>();
        _lineRenderer = GetComponent<LineRenderer>();
    }

    private void OnEnable()
    {
        _arPlane.boundaryChanged += OnBoundaryChanged;
        EvaluatePlane();
    }

    private void OnDisable()
    {
        _arPlane.boundaryChanged -= OnBoundaryChanged;
    }

    private void OnBoundaryChanged(ARPlaneBoundaryChangedEventArgs args)
    {
        EvaluatePlane();
    }

    private void LateUpdate()
    {
        // Theo dõi liên tục trạng thái subsumedBy và trackingState
        EvaluatePlane();
    }

    private void EvaluatePlane()
    {
        if (!filterVerticalPlanes && _arPlane.alignment == PlaneAlignment.Vertical)
            return;

        float area = _arPlane.size.x * _arPlane.size.y;
        bool isTracking = _arPlane.trackingState == TrackingState.Tracking;
        bool isSubsumed = _arPlane.subsumedBy != null;

        bool isValid = isTracking && !isSubsumed && area >= minPlaneArea;

        if (_meshCollider != null) _meshCollider.enabled = isValid;
        if (_meshRenderer != null) _meshRenderer.forceRenderingOff = !isValid;
        if (_lineRenderer != null) _lineRenderer.forceRenderingOff = !isValid;
    }
}