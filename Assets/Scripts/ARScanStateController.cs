using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class ARScanStateController : MonoBehaviour
{
    [Header("Tham chiếu AR")]
    public ARPlaneManager arPlaneManager;
    [Tooltip("Object chứa script ObjectSpawner hoặc UI menu chọn đồ vật")]
    public GameObject placementSystemRoot;
    [Tooltip("Panel UI nhắc người dùng di chuyển chậm để quét sàn")]
    public GameObject scanningPromptUI;

    [Header("Ngưỡng sẵn sàng")]
    [Tooltip("Diện tích sàn tối thiểu (m2) trước khi cho phép đặt đồ")]
    public float requiredFloorArea = 0.5f;

    private bool _isReadyForPlacement;
    private bool _isLocked;

    private void Start()
    {
        if (placementSystemRoot != null) placementSystemRoot.SetActive(false);
        if (scanningPromptUI != null) scanningPromptUI.SetActive(true);
    }

    private void Update()
    {
        if (_isReadyForPlacement || _isLocked || arPlaneManager == null)
            return;

        foreach (ARPlane plane in arPlaneManager.trackables)
        {
            if (plane.alignment == PlaneAlignment.HorizontalUp &&
                plane.trackingState == TrackingState.Tracking &&
                plane.subsumedBy == null)
            {
                float area = plane.size.x * plane.size.y;
                if (area >= requiredFloorArea)
                {
                    UnlockPlacement();
                    break;
                }
            }
        }
    }

    private void UnlockPlacement()
    {
        _isReadyForPlacement = true;
        if (scanningPromptUI != null) scanningPromptUI.SetActive(false);
        if (placementSystemRoot != null) placementSystemRoot.SetActive(true);
    }

    /// <summary>
    /// Gắn hàm này vào nút UI "Hoàn tất / Khóa sàn" sau khi đã đặt đồ xong.
    /// </summary>
    public void SetPlanesLocked(bool lockPlanes)
    {
        _isLocked = lockPlanes;
        if (arPlaneManager == null) return;

        // Dừng quét mặt phẳng mới để tiết kiệm pin và ngăn mặt phẳng tràn sai lệch
        arPlaneManager.enabled = !lockPlanes;

        foreach (ARPlane plane in arPlaneManager.trackables)
        {
            plane.gameObject.SetActive(!lockPlanes);
        }
    }
}