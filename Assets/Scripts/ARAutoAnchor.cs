using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRBaseInteractable))]
public class ARAutoAnchor : MonoBehaviour
{
    private XRBaseInteractable interactable;
    private ARAnchor currentAnchor;

    void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();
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
        LockAnchor();
    }

    private void OnGrabStarted(SelectEnterEventArgs args)
    {
        // Gỡ Anchor tạm thời để kéo, xoay, phóng to mượt mà
        if (currentAnchor != null)
        {
            Destroy(currentAnchor);
            currentAnchor = null;
        }
    }

    private void OnGrabEnded(SelectExitEventArgs args)
    {
        // Khóa lại tọa độ thực ngay tại vị trí mới sau khi thả tay
        LockAnchor();
    }

    private void LockAnchor()
    {
        if (GetComponent<ARAnchor>() == null)
        {
            currentAnchor = gameObject.AddComponent<ARAnchor>();
        }
    }
}