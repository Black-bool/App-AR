using UnityEngine;

public class ARWallCollisionBlocker : MonoBehaviour
{
    [Header("Cấu hình Layer tường")]
    [Tooltip("Chỉ tích chọn Layer ARWall")]
    public LayerMask wallLayerMask;

    [Header("Thông số va chạm")]
    [Tooltip("Bán kính ước lượng của vật thể (mét)")]
    public float objectRadius = 0.25f;

    [Tooltip("Độ cao tâm quét tính từ đáy vật thể (mét) để tránh tia lọt dưới chân tường")]
    public float checkHeightOffset = 0.4f;

    [Tooltip("Khoảng cách đệm an toàn trước mặt tường (mét)")]
    public float wallBuffer = 0.05f;

    private Vector3 _lastValidPosition;
    private bool _initialized;

    private void OnEnable()
    {
        _lastValidPosition = transform.position;
        _initialized = true;
    }

    private void LateUpdate()
    {
        if (!_initialized)
        {
            _lastValidPosition = transform.position;
            _initialized = true;
            return;
        }

        Vector3 currentPos = transform.position;
        Vector3 delta = currentPos - _lastValidPosition;

        if (delta.sqrMagnitude < 0.000001f)
            return;

        Vector3 startPoint = _lastValidPosition + Vector3.up * checkHeightOffset;
        Vector3 endPoint = currentPos + Vector3.up * checkHeightOffset;
        Vector3 direction = endPoint - startPoint;
        float distance = direction.magnitude;

        // Bật tạm queriesHitBackfaces để bắt va chạm ngay cả khi pháp tuyến lưới tường bị ngược
        bool prevHitBackfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;

        try
        {
            if (Physics.SphereCast(startPoint, objectRadius, direction.normalized, out RaycastHit hit, distance, wallLayerMask, QueryTriggerInteraction.Ignore))
            {
                float safeDistance = Mathf.Max(0f, hit.distance - wallBuffer);
                Vector3 clampedPos = _lastValidPosition + direction.normalized * safeDistance;

                // Tính trượt ngang dọc theo mặt tường để thao tác kéo tự nhiên
                Vector3 wallNormal = hit.normal;
                wallNormal.y = 0f;

                if (wallNormal.sqrMagnitude > 0.001f)
                {
                    wallNormal.Normalize();
                    Vector3 remainingMove = direction - direction.normalized * safeDistance;
                    Vector3 slideMove = Vector3.ProjectOnPlane(remainingMove, wallNormal);
                    slideMove.y = 0f;

                    float slideDist = slideMove.magnitude;
                    Vector3 slideStart = clampedPos + Vector3.up * checkHeightOffset;

                    if (slideDist > 0.0001f &&
                        !Physics.SphereCast(slideStart, objectRadius, slideMove.normalized, out _, slideDist, wallLayerMask, QueryTriggerInteraction.Ignore) &&
                        !Physics.CheckSphere(slideStart + slideMove, objectRadius, wallLayerMask, QueryTriggerInteraction.Ignore))
                    {
                        clampedPos += slideMove;
                    }
                }

                clampedPos.y = currentPos.y;
                transform.position = clampedPos;
                _lastValidPosition = clampedPos;
                return;
            }

            // Dự phòng trường hợp vật thể bị ép đè sát vào collider tường
            if (Physics.CheckSphere(endPoint, objectRadius, wallLayerMask, QueryTriggerInteraction.Ignore))
            {
                transform.position = _lastValidPosition;
                return;
            }
        }
        finally
        {
            Physics.queriesHitBackfaces = prevHitBackfaces;
        }

        _lastValidPosition = currentPos;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * checkHeightOffset, objectRadius);
    }
}