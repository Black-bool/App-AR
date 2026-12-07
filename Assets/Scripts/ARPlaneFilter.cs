using UnityEngine;
using UnityEngine.XR.ARFoundation;

[RequireComponent(typeof(ARPlaneManager))]
public class ARPlaneFilter : MonoBehaviour
{
    [Tooltip("Diện tích tối thiểu (m2) để công nhận là mặt bàn/sàn. Nhỏ hơn mức này (sách, hộp, ly...) sẽ bị ẩn.")]
    [Range(0.02f, 2f)]
    public float minPlaneArea = 0.2f;

    [Tooltip("Độ thẳng đứng tối thiểu (0.95 tương đương sai số tối đa ~18 độ so với mặt ngang chuẩn).")]
    [Range(0.8f, 1f)]
    public float minUpAlignment = 0.96f;

    private ARPlaneManager m_PlaneManager;

    void Awake()
    {
        m_PlaneManager = GetComponent<ARPlaneManager>();
    }

    // Chạy ở LateUpdate để đồng bộ sau khi ARTemplateMenuManager cập nhật hiệu ứng mờ viền
    void LateUpdate()
    {
        if (m_PlaneManager == null) return;

        foreach (ARPlane plane in m_PlaneManager.trackables)
        {
            bool isValidPlane = IsPlaneValid(plane);

            if (plane.TryGetComponent<MeshRenderer>(out var meshRenderer))
                meshRenderer.enabled = isValidPlane;

            if (plane.TryGetComponent<MeshCollider>(out var meshCollider))
                meshCollider.enabled = isValidPlane;
        }
    }

    private bool IsPlaneValid(ARPlane plane)
    {
        // Bỏ qua nếu mặt phẳng đã bị gộp vào một mặt phẳng lớn hơn
        if (plane.subsumedBy != null)
            return false;

        // 1. Lọc bỏ tường dọc hoặc mặt phẳng nghiêng do lệch cảm biến
        float upDot = Vector3.Dot(plane.normal, Vector3.up);
        if (upDot < minUpAlignment)
            return false;

        // 2. Lọc bỏ các đồ vật nhỏ nằm trên bàn/sàn dựa theo diện tích (rộng x dài)
        float area = plane.size.x * plane.size.y;
        if (area < minPlaneArea)
            return false;

        return true;
    }
}