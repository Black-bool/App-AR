using System;
using System.Collections;
using UnityEngine;

public class ARPhotoCapture : MonoBehaviour
{
    [SerializeField] private GameObject uiToHide; // Kéo Canvas hoặc Panel chứa nút bấm vào đây
    [SerializeField] private string albumName = "AR Photos";

    private bool _isCapturing;

    // Gọi hàm này từ sự kiện OnClick() của nút Chụp ảnh
    public void CapturePhoto()
    {
        if (!_isCapturing)
        {
            StartCoroutine(CaptureAndSaveRoutine());
        }
    }

    private IEnumerator CaptureAndSaveRoutine()
    {
        _isCapturing = true;

        // 1. Tạm ẩn UI để không dính nút bấm vào ảnh
        if (uiToHide != null)
            uiToHide.SetActive(false);

        // Chờ render xong khung hình hiện tại (bắt buộc trước khi gọi ReadPixels)
        yield return new WaitForEndOfFrame();

        // 2. Chụp toàn bộ khung hình đang hiển thị (Camera AR + vật thể 3D)
        Texture2D screenshot = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
        screenshot.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
        screenshot.Apply();

        // 3. Hiện lại UI ngay sau khi chụp xong
        if (uiToHide != null)
            uiToHide.SetActive(true);

        // 4. Lưu vào Thư viện ảnh của máy
        string fileName = $"AR_{DateTime.Now:yyyyMMdd_HHmmss}.png";
        NativeGallery.SaveImageToGallery(
            screenshot,
            albumName,
            fileName,
            (success, path) =>
            {
                Debug.Log(success ? $"Đã lưu ảnh tại: {path}" : "Lưu ảnh thất bại hoặc bị từ chối quyền.");
            }
        );

        // 5. Giải phóng bộ nhớ Texture để tránh rò rỉ RAM
        Destroy(screenshot);

        _isCapturing = false;
    }
}