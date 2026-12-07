using UnityEngine;
using Unity.Collections;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[DefaultExecutionOrder(1000)]
[RequireComponent(typeof(XRBaseInteractable))]
public class ARClampToPlane : MonoBehaviour
{
    [Tooltip("Khoảng cách tối đa cho phép kéo vật thể ra xa camera (mét)")]
    public float maxDistanceFromCamera = 2.5f;

    [Tooltip("Khoảng đệm an toàn tính từ mép ngoài cùng của model vào viền lưới (mét)")]
    public float extraEdgePadding = 0.02f;

    private XRBaseInteractable interactable;
    private Rigidbody rb;
    private ARPlaneManager planeManager;

    private float unscaledHorizontalRadius = 0.15f;
    private float unscaledBottomOffset = 0f;

    void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();
        rb = GetComponent<Rigidbody>();
    }

    void OnEnable()
    {
        Application.onBeforeRender += OnBeforeRender;
        if (interactable != null)
            interactable.selectExited.AddListener(OnSelectExited);
    }

    void OnDisable()
    {
        Application.onBeforeRender -= OnBeforeRender;
        if (interactable != null)
            interactable.selectExited.RemoveListener(OnSelectExited);
    }

    void Start()
    {
        planeManager = FindFirstObjectByType<ARPlaneManager>();
        MeasureBounds();
    }

    private void MeasureBounds()
    {
        Quaternion savedRot = transform.rotation;
        Vector3 savedScale = transform.localScale;

        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        bool hasBounds = false;

        foreach (Collider col in colliders)
        {
            if (col.isTrigger) continue;
            if (!hasBounds)
            {
                bounds = col.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(col.bounds);
            }
        }

        if (!hasBounds)
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!hasBounds)
                {
                    bounds = renderers[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }
        }

        if (hasBounds)
        {
            unscaledHorizontalRadius = Mathf.Max(bounds.extents.x, bounds.extents.z);
            // Lưu khoảng cách từ tâm pivot xuống đáy thật của model
            unscaledBottomOffset = transform.position.y - bounds.min.y;
        }

        transform.rotation = savedRot;
        transform.localScale = savedScale;
    }

    void LateUpdate()
    {
        if (interactable != null && interactable.isSelected)
            ClampPosition();
    }

    private void OnBeforeRender()
    {
        if (interactable != null && interactable.isSelected)
            ClampPosition();
    }

    private void OnSelectExited(SelectExitEventArgs args)
    {
        ClampPosition();
    }

    public void ClampPosition()
    {
        Vector3 currentPos = transform.position;

        // 1. Giới hạn khoảng cách tối đa so với camera
        if (Camera.main != null)
        {
            Vector3 camPos = Camera.main.transform.position;
            Vector3 offset = currentPos - camPos;
            if (offset.magnitude > maxDistanceFromCamera)
            {
                currentPos = camPos + offset.normalized * maxDistanceFromCamera;
            }
        }

        // 2. Giữ toàn bộ phần thân model nằm gọn bên trong đa giác của mặt phẳng
        if (planeManager != null)
        {
            ARPlane targetPlane = FindBestPlaneForObject(currentPos);
            if (targetPlane != null && targetPlane.boundary.IsCreated && targetPlane.boundary.Length >= 3)
            {
                float currentScale = Mathf.Max(transform.lossyScale.x, transform.lossyScale.z);
                float requiredInset = (unscaledHorizontalRadius * currentScale) + extraEdgePadding;

                Vector3 localPos = targetPlane.transform.InverseTransformPoint(currentPos);
                Vector2 point2D = new Vector2(localPos.x, localPos.z);

                bool isInside = IsPointInPolygon(point2D, targetPlane.boundary);
                Vector2 closestEdgePoint = GetClosestPointOnPolygon(point2D, targetPlane.boundary);
                float distToEdge = Vector2.Distance(point2D, closestEdgePoint);

                if (!isInside || distToEdge < requiredInset)
                {
                    Vector2 centroid = GetPolygonCentroid(targetPlane.boundary);
                    Vector2 inwardDir;

                    if (isInside && distToEdge > 0.001f)
                        inwardDir = (point2D - closestEdgePoint).normalized;
                    else if (!isInside && distToEdge > 0.001f)
                        inwardDir = (closestEdgePoint - point2D).normalized;
                    else
                        inwardDir = (centroid - closestEdgePoint).normalized;

                    float maxAllowedPush = Vector2.Distance(closestEdgePoint, centroid);
                    float actualPush = Mathf.Min(requiredInset, maxAllowedPush);
                    Vector2 clamped2D = closestEdgePoint + inwardDir * actualPush;

                    if (!IsPointInPolygon(clamped2D, targetPlane.boundary))
                    {
                        inwardDir = (centroid - closestEdgePoint).normalized;
                        clamped2D = closestEdgePoint + inwardDir * actualPush;
                    }

                    Vector3 clampedWorld = targetPlane.transform.TransformPoint(new Vector3(clamped2D.x, localPos.y, clamped2D.y));
                    currentPos.x = clampedWorld.x;
                    currentPos.z = clampedWorld.z;
                }
            }
        }

        // Cập nhật đồng thời cả Transform và Rigidbody để không bị Physics ghi đè
        transform.position = currentPos;
        if (rb != null)
        {
            rb.position = currentPos;
        }
    }

    private ARPlane FindBestPlaneForObject(Vector3 worldPos)
    {
        ARPlane bestPlane = null;
        float bestScore = float.MaxValue;

        // Tính tọa độ Y ở đáy thật của model thay vì tâm pivot
        float objectBottomY = worldPos.y - (unscaledBottomOffset * transform.lossyScale.y);

        foreach (ARPlane plane in planeManager.trackables)
        {
            if (plane.subsumedBy != null || !plane.boundary.IsCreated || plane.boundary.Length < 3)
                continue;

            float verticalDiff = Mathf.Abs(plane.transform.position.y - objectBottomY);
            if (verticalDiff > 0.30f)
                continue;

            Vector3 localPos = plane.transform.InverseTransformPoint(worldPos);
            Vector2 p2D = new Vector2(localPos.x, localPos.z);

            float distToEdge = IsPointInPolygon(p2D, plane.boundary)
                ? 0f
                : Vector2.Distance(p2D, GetClosestPointOnPolygon(p2D, plane.boundary));

            float score = distToEdge + (verticalDiff * 2f);
            if (score < bestScore)
            {
                bestScore = score;
                bestPlane = plane;
            }
        }
        return bestPlane;
    }

    private Vector2 GetPolygonCentroid(NativeArray<Vector2> polygon)
    {
        Vector2 sum = Vector2.zero;
        for (int i = 0; i < polygon.Length; i++)
            sum += polygon[i];
        return sum / polygon.Length;
    }

    private bool IsPointInPolygon(Vector2 point, NativeArray<Vector2> polygon)
    {
        bool inside = false;
        int count = polygon.Length;
        for (int i = 0, j = count - 1; i < count; j = i++)
        {
            if (((polygon[i].y > point.y) != (polygon[j].y > point.y)) &&
                (point.x < (polygon[j].x - polygon[i].x) * (point.y - polygon[i].y) / (polygon[j].y - polygon[i].y + 0.00001f) + polygon[i].x))
            {
                inside = !inside;
            }
        }
        return inside;
    }

    private Vector2 GetClosestPointOnPolygon(Vector2 point, NativeArray<Vector2> polygon)
    {
        Vector2 bestPoint = polygon[0];
        float minDistSqr = float.MaxValue;
        int count = polygon.Length;

        for (int i = 0; i < count; i++)
        {
            Vector2 a = polygon[i];
            Vector2 b = polygon[(i + 1) % count];
            Vector2 ab = b - a;
            float lenSqr = ab.sqrMagnitude;
            float t = lenSqr > 0.00001f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / lenSqr) : 0f;
            Vector2 projection = a + t * ab;

            float distSqr = (point - projection).sqrMagnitude;
            if (distSqr < minDistSqr)
            {
                minDistSqr = distSqr;
                bestPoint = projection;
            }
        }
        return bestPoint;
    }
}