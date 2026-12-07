using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class DepthRaycastPlacer : MonoBehaviour
{
    [SerializeField] private ARRaycastManager raycastManager;
    [SerializeField] private AROcclusionManager occlusionManager;
    [SerializeField] private GameObject prefabToPlace;

    private readonly List<ARRaycastHit> _hits = new List<ARRaycastHit>();

    // Kiểm tra động để tránh lỗi descriptor bị null ở frame đầu tiên khi ARSession chưa khởi tạo xong
    private bool IsDepthSupported()
    {
        return occlusionManager != null
            && occlusionManager.descriptor != null
            && occlusionManager.descriptor.environmentDepthImageSupported == Supported.Supported;
    }

    // Gọi hàm này khi người dùng chạm màn hình (truyền vào vị trí touch screenPosition)
    public void TryPlaceAtScreenPoint(Vector2 screenPosition)
    {
        // 1. Ưu tiên Raycast vào Depth Map (bám nhanh cả bề mặt ít họa tiết hoặc góc nghiêng)
        if (IsDepthSupported() && raycastManager.Raycast(screenPosition, _hits, TrackableType.Depth))
        {
            PlaceObject(_hits[0].pose);
            return;
        }

        // 2. Fallback về PlaneWithinPolygon nếu máy không hỗ trợ hoặc Depth Map chưa sẵn sàng
        if (raycastManager.Raycast(screenPosition, _hits, TrackableType.PlaneWithinPolygon))
        {
            PlaceObject(_hits[0].pose);
        }
    }

    private void PlaceObject(Pose hitPose)
    {
        Instantiate(prefabToPlace, hitPose.position, hitPose.rotation);
    }
}