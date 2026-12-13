using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>
/// Creates a separate mesh that receives virtual shadows for a detected AR plane.
/// Add this component to the prefab assigned to ARPlaneManager.planePrefab.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ARPlane), typeof(MeshFilter))]
public class ARShadowPlaneReceiver : MonoBehaviour
{
    [Header("Shadow receiver")]
    [Tooltip("Transparent shadow-only material used by this receiver.")]
    [SerializeField] private Material shadowMaterial;

    [Tooltip("Depth-only bias toward the camera, in metres. It avoids AR depth occlusion without moving the shadow off the real surface.")]
    [SerializeField, Range(0f, 0.2f)] private float occlusionDepthBias = 0.05f;

    [Tooltip("Only create visible shadow receivers for planes at least this large, in square metres.")]
    [SerializeField, Min(0f)] private float minPlaneArea = 0.2f;

    private ARPlane arPlane;
    private MeshFilter sourceMeshFilter;
    private MeshFilter receiverMeshFilter;
    private MeshRenderer receiverRenderer;
    private MaterialPropertyBlock receiverProperties;
    private string lastReportedState;

    private static readonly int DepthBiasPropertyId = Shader.PropertyToID("_DepthBias");

    private void Awake()
    {
        arPlane = GetComponent<ARPlane>();
        sourceMeshFilter = GetComponent<MeshFilter>();
        CreateReceiver();
    }

    private void LateUpdate()
    {
        if (arPlane == null || sourceMeshFilter == null || receiverMeshFilter == null || receiverRenderer == null)
            return;

        // Reuse the ARPlane mesh so the receiver follows changes to the detected boundary.
        Mesh planeMesh = sourceMeshFilter.sharedMesh;
        if (receiverMeshFilter.sharedMesh != planeMesh)
            receiverMeshFilter.sharedMesh = planeMesh;

        if (receiverRenderer.sharedMaterial != shadowMaterial)
            receiverRenderer.sharedMaterial = shadowMaterial;

        if (arPlane.subsumedBy != null)
        {
            ARPlane replacementPlane = GetReplacementPlane(arPlane);
            if (replacementPlane != null)
                EnsureReceiverOn(replacementPlane);

            receiverRenderer.enabled = false;

            string replacementId = replacementPlane != null
                ? replacementPlane.trackableId.ToString()
                : "<missing>";
            string handoffState = $"subsumed:{replacementId}";
            if (handoffState != lastReportedState)
            {
                Debug.LogWarning(
                    $"[ARShadowPlaneReceiver] Receiver handed off: plane='{arPlane.trackableId}' -> '{replacementId}'",
                    this);
                lastReportedState = handoffState;
            }

            return;
        }

        float planeArea = arPlane.size.x * arPlane.size.y;
        bool isHorizontal = arPlane.alignment.IsHorizontal();
        bool isTracking = arPlane.trackingState == TrackingState.Tracking;
        bool hasEnoughArea = planeArea >= minPlaneArea;

        string disabledReason = null;
        if (!isHorizontal)
            disabledReason = "not horizontal";
        else if (!isTracking)
            disabledReason = "plane is not Tracking";
        else if (!hasEnoughArea)
            disabledReason = "plane area is below minPlaneArea";
        else if (planeMesh == null)
            disabledReason = "plane mesh is null";
        else if (shadowMaterial == null)
            disabledReason = "shadow material is missing";
        else if (shadowMaterial.shader == null || !shadowMaterial.shader.isSupported)
            disabledReason = "shadow shader is unsupported";

        bool shouldRender = disabledReason == null;
        receiverRenderer.enabled = shouldRender;

        string state = shouldRender ? "enabled" : disabledReason;
        if (state != lastReportedState)
        {
            string details = $"plane='{arPlane.trackableId}', alignment={arPlane.alignment}, tracking={arPlane.trackingState}, area={planeArea:F3}m², subsumed={arPlane.subsumedBy != null}, vertices={(planeMesh != null ? planeMesh.vertexCount : 0)}, material={(shadowMaterial != null ? shadowMaterial.name : "<null>")}";
            if (shouldRender)
                Debug.Log($"[ARShadowPlaneReceiver] Receiver enabled: {details}", this);
            else
                Debug.LogWarning($"[ARShadowPlaneReceiver] Receiver disabled ({disabledReason}): {details}", this);

            lastReportedState = state;
        }
    }

    private static ARPlane GetReplacementPlane(ARPlane plane)
    {
        ARPlane replacement = plane.subsumedBy;
        while (replacement != null && replacement.subsumedBy != null)
            replacement = replacement.subsumedBy;

        return replacement;
    }

    private void EnsureReceiverOn(ARPlane plane)
    {
        ARShadowPlaneReceiver replacementReceiver = plane.GetComponent<ARShadowPlaneReceiver>();
        bool addedReceiver = replacementReceiver == null;

        if (addedReceiver)
            replacementReceiver = plane.gameObject.AddComponent<ARShadowPlaneReceiver>();

        if (replacementReceiver == null)
            return;

        if (replacementReceiver.shadowMaterial == null || addedReceiver)
            replacementReceiver.shadowMaterial = shadowMaterial;

        if (addedReceiver)
        {
            replacementReceiver.occlusionDepthBias = occlusionDepthBias;
            replacementReceiver.minPlaneArea = minPlaneArea;
        }

        if (!replacementReceiver.enabled)
            replacementReceiver.enabled = true;

        if (replacementReceiver.receiverRenderer != null)
        {
            replacementReceiver.receiverRenderer.sharedMaterial = replacementReceiver.shadowMaterial;
            replacementReceiver.ApplyDepthBias();
        }
    }

    private void CreateReceiver()
    {
        var receiverObject = new GameObject("Shadow Receiver");
        receiverObject.layer = gameObject.layer;
        receiverObject.transform.SetParent(transform, false);
        receiverObject.transform.localPosition = Vector3.zero;
        receiverObject.transform.localRotation = Quaternion.identity;
        receiverObject.transform.localScale = Vector3.one;

        receiverMeshFilter = receiverObject.AddComponent<MeshFilter>();
        receiverMeshFilter.sharedMesh = sourceMeshFilter.sharedMesh;

        receiverRenderer = receiverObject.AddComponent<MeshRenderer>();
        receiverRenderer.sharedMaterial = shadowMaterial;
        receiverRenderer.shadowCastingMode = ShadowCastingMode.Off;
        receiverRenderer.receiveShadows = true;
        receiverRenderer.enabled = false;

        receiverProperties = new MaterialPropertyBlock();
        ApplyDepthBias();
    }

    private void OnValidate()
    {
        if (receiverRenderer != null)
            ApplyDepthBias();
    }

    private void ApplyDepthBias()
    {
        receiverRenderer.GetPropertyBlock(receiverProperties);
        receiverProperties.SetFloat(DepthBiasPropertyId, occlusionDepthBias);
        receiverRenderer.SetPropertyBlock(receiverProperties);
    }
}
