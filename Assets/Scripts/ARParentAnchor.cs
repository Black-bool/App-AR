using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRBaseInteractable))]
public class ARParentAnchor : MonoBehaviour
{
    private XRBaseInteractable interactable;
    private Transform spawnerParent;
    private GameObject anchorHolder;

    void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();

        // Lưu lại Object Spawner làm cha gốc ngay lúc mới spawn
        spawnerParent = transform.parent;

        // Tắt tự động trả về cha cũ của XRGrabInteractable để tránh xung đột khi xóa Anchor tạm thời
        if (interactable is XRGrabInteractable grabInteractable)
        {
            grabInteractable.retainTransformParent = false;
        }
    }

    void OnEnable()
    {
        interactable.selectEntered.AddListener(OnGrabStarted);
        interactable.selectExited.AddListener(OnGrabEnded);
    }

    void OnDisable()
    {
        interactable.selectEntered.RemoveListener(OnGrabStarted);
        interactable.selectExited.RemoveListener(OnGrabEnded);
    }

    void Start()
    {
        CreateParentAnchor();
    }

    private void OnGrabStarted(SelectEnterEventArgs args)
    {
        // Đưa model về lại Object Spawner trước khi hủy object cha chứa ARAnchor
        transform.SetParent(spawnerParent, true);

        if (anchorHolder != null)
        {
            Destroy(anchorHolder);
            anchorHolder = null;
        }
    }

    private void OnGrabEnded(SelectExitEventArgs args)
    {
        // Tạo lại ARAnchor mới ngay tại vị trí vừa thả tay
        CreateParentAnchor();
    }

    private void CreateParentAnchor()
    {
        if (anchorHolder != null) return;

        anchorHolder = new GameObject($"{gameObject.name}_Anchor");
        anchorHolder.transform.SetParent(spawnerParent, false);
        anchorHolder.transform.SetPositionAndRotation(transform.position, transform.rotation);
        anchorHolder.AddComponent<ARAnchor>();

        transform.SetParent(anchorHolder.transform, true);
    }

    void OnDestroy()
    {
        // Dọn dẹp object cha rỗng nếu model bị xóa trực tiếp
        if (anchorHolder != null)
        {
            Destroy(anchorHolder);
        }
    }
}