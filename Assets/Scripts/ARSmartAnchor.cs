using UnityEngine;
using UnityEngine.XR.ARFoundation;

public class ARSmartAnchor : MonoBehaviour
{
    private ARAnchor _currentAnchor;

    private void Start()
    {
        AttachAnchor();
    }

    /// <summary>
    /// Gọi hàm này khi người dùng bắt đầu chạm/kéo vật thể.
    /// </summary>
    public void DetachAnchor()
    {
        if (_currentAnchor == null)
            _currentAnchor = GetComponent<ARAnchor>();

        if (_currentAnchor != null)
        {
            Destroy(_currentAnchor);
            _currentAnchor = null;
        }
    }

    /// <summary>
    /// Gọi hàm này khi người dùng thả tay sau khi kéo xong.
    /// </summary>
    public void AttachAnchor()
    {
        if (GetComponent<ARAnchor>() == null)
        {
            _currentAnchor = gameObject.AddComponent<ARAnchor>();
        }
    }
}