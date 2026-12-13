using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class ARObjectDimensionUI : MonoBehaviour
{
    [Header("UI Tham chiếu")]
    [Tooltip("Panel nền chứa chữ (sẽ tự bật/tắt khi chọn hoặc bỏ chọn vật thể)")]
    public GameObject dimensionPanel;

    [Tooltip("TextMeshPro hiển thị số đo Dài x Rộng x Cao")]
    public TMP_Text dimensionText;

    [Tooltip("Panel riêng cho ô scale. Để trống để tự tạo bên dưới panel kích thước.")]
    public GameObject scalePanel;

    [Tooltip("Ô nhập hệ số scale. Để trống để tự tạo giao diện bên dưới dòng kích thước.")]
    public TMP_InputField scaleInputField;

    [Header("Định dạng hiển thị")]
    [Tooltip("Tích chọn để hiển thị theo cm; bỏ tích để hiển thị theo mét (m)")]
    public bool showInCentimeters = true;

    [Header("Giới hạn scale (hệ số so với kích thước ban đầu khi chọn)")]
    [Tooltip("Scale tối thiểu có thể áp dụng; chỉnh giá trị này trong Inspector.")]
    [Min(0.0001f)]
    public float minScale = 0.1f;

    [Tooltip("Scale tối đa có thể áp dụng; chỉnh giá trị này trong Inspector.")]
    [Min(0.0001f)]
    public float maxScale = 3f;

    private XRInteractionManager interactionManager;
    private readonly List<IXRInteractable> interactables = new List<IXRInteractable>();

    private Transform currentTarget;
    private Vector3 cachedUnscaledLocalSize;
    private Vector3 initialLocalScale;
    private Vector3 lastScale = Vector3.zero;

    void Start()
    {
        interactionManager = FindFirstObjectByType<XRInteractionManager>();
        SetupScaleControl();
        SetPanelVisible(false);
    }

    void Update()
    {
        Transform activeObject = GetCurrentActiveObject();

        if (activeObject == null)
        {
            if (currentTarget != null)
            {
                currentTarget = null;
                SetPanelVisible(false);
            }
            return;
        }

        // Lưu kích thước và scale ban đầu một lần khi đổi sang vật thể mới.
        if (activeObject != currentTarget)
        {
            currentTarget = activeObject;
            cachedUnscaledLocalSize = CalculateLocalSize(currentTarget);
            initialLocalScale = currentTarget.localScale;
            lastScale = Vector3.zero;
            SetPanelVisible(true);
            SetScaleInputValue(1f);
        }

        // Cập nhật số đo và ô scale khi người dùng phóng to/thu nhỏ bằng thao tác XR.
        Vector3 currentScale = currentTarget.lossyScale;
        if ((currentScale - lastScale).sqrMagnitude > 0.000001f)
        {
            float scaleFactor = GetScaleFactor(currentTarget.localScale);
            float limitedScaleFactor = Mathf.Clamp(scaleFactor, GetMinimumScale(), GetMaximumScale());
            if (!Mathf.Approximately(scaleFactor, limitedScaleFactor))
            {
                currentTarget.localScale = initialLocalScale * limitedScaleFactor;
                currentScale = currentTarget.lossyScale;
            }

            lastScale = currentScale;
            UpdateDimensionText(cachedUnscaledLocalSize, currentScale);

            if (scaleInputField != null && !scaleInputField.isFocused)
                SetScaleInputValue(limitedScaleFactor);
        }
    }

    private Transform GetCurrentActiveObject()
    {
        if (interactionManager == null) return null;

        interactables.Clear();
        interactionManager.GetRegisteredInteractables(interactables);

        Transform selectedFallback = null;

        for (int i = 0; i < interactables.Count; i++)
        {
            IXRInteractable interactable = interactables[i];
            if (interactable == null || interactable.transform == null)
                continue;

            // Ưu tiên vật thể đang được Focus (bấm 1 lần, đổi sang màu tím).
            if (interactable is IXRFocusInteractable focusable && focusable.isFocused)
            {
                return interactable.transform;
            }

            // Dự phòng trong lúc đang giữ tay kéo hoặc phóng to/thu nhỏ.
            if (selectedFallback == null && interactable is IXRSelectInteractable selectable && selectable.isSelected)
            {
                selectedFallback = interactable.transform;
            }
        }

        return selectedFallback;
    }

    private Vector3 CalculateLocalSize(Transform root)
    {
        Matrix4x4 rootWorldToLocal = root.worldToLocalMatrix;
        Bounds localBounds = new Bounds();
        bool hasBounds = false;

        MeshRenderer[] meshRenderers = root.GetComponentsInChildren<MeshRenderer>(false);
        foreach (MeshRenderer mr in meshRenderers)
        {
            if (!mr.enabled || IsHelperVisual(mr.gameObject.name)) continue;

            if (mr.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
            {
                Matrix4x4 toRootLocal = rootWorldToLocal * mr.transform.localToWorldMatrix;
                EncapsulateBounds(ref localBounds, ref hasBounds, mf.sharedMesh.bounds, toRootLocal);
            }
        }

        SkinnedMeshRenderer[] skinnedRenderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(false);
        foreach (SkinnedMeshRenderer smr in skinnedRenderers)
        {
            if (!smr.enabled || IsHelperVisual(smr.gameObject.name)) continue;

            Transform refTransform = smr.rootBone != null ? smr.rootBone : smr.transform;
            Matrix4x4 toRootLocal = rootWorldToLocal * refTransform.localToWorldMatrix;
            EncapsulateBounds(ref localBounds, ref hasBounds, smr.localBounds, toRootLocal);
        }

        return hasBounds ? localBounds.size : Vector3.zero;
    }

    private bool IsHelperVisual(string objName)
    {
        string lower = objName.ToLowerInvariant();
        return lower.Contains("selection") || lower.Contains("affordance") || lower.Contains("reticle");
    }

    private void EncapsulateBounds(ref Bounds targetBounds, ref bool hasBounds, Bounds childBounds, Matrix4x4 matrix)
    {
        Vector3 c = childBounds.center;
        Vector3 e = childBounds.extents;

        for (int x = -1; x <= 1; x += 2)
        {
            for (int y = -1; y <= 1; y += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 corner = matrix.MultiplyPoint3x4(new Vector3(c.x + e.x * x, c.y + e.y * y, c.z + e.z * z));
                    if (!hasBounds)
                    {
                        targetBounds = new Bounds(corner, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        targetBounds.Encapsulate(corner);
                    }
                }
            }
        }
    }

    private void UpdateDimensionText(Vector3 localSize, Vector3 worldScale)
    {
        if (dimensionText == null) return;

        float sizeX = localSize.x * Mathf.Abs(worldScale.x);
        float sizeY = localSize.y * Mathf.Abs(worldScale.y);
        float sizeZ = localSize.z * Mathf.Abs(worldScale.z);

        float length = Mathf.Max(sizeX, sizeZ);
        float width = Mathf.Min(sizeX, sizeZ);
        float height = sizeY;

        if (showInCentimeters)
        {
            dimensionText.text = $"Dài: {length * 100f:F1} cm  |  Rộng: {width * 100f:F1} cm  |  Cao: {height * 100f:F1} cm";
        }
        else
        {
            dimensionText.text = $"Dài: {length:F2} m  |  Rộng: {width:F2} m  |  Cao: {height:F2} m";
        }
    }

    private void SetupScaleControl()
    {
        if (dimensionPanel == null)
            return;

        RectTransform dimensionPanelRect = dimensionPanel.GetComponent<RectTransform>();
        if (dimensionPanelRect == null)
            return;

        if (scalePanel == null)
        {
            scalePanel = new GameObject("Scale Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            scalePanel.transform.SetParent(dimensionPanel.transform.parent, false);
        }
        else
        {
            scalePanel.transform.SetParent(dimensionPanel.transform.parent, false);
        }
        scalePanel.layer = dimensionPanel.layer;

        RectTransform scalePanelRect = scalePanel.GetComponent<RectTransform>();
        Image scalePanelImage = scalePanel.GetComponent<Image>();
        if (scalePanelImage == null)
            scalePanelImage = scalePanel.AddComponent<Image>();

        scalePanelImage.color = new Color(0f, 0f, 0f, 0.78f);
        scalePanelImage.raycastTarget = true;

        const float scalePanelWidth = 130f;
        const float scalePanelHeight = 42f;
        const float gap = 6f;
        scalePanelRect.anchorMin = dimensionPanelRect.anchorMin;
        scalePanelRect.anchorMax = dimensionPanelRect.anchorMax;
        scalePanelRect.pivot = new Vector2(0.5f, 0.5f);
        scalePanelRect.sizeDelta = new Vector2(scalePanelWidth, scalePanelHeight);
        scalePanelRect.anchoredPosition = dimensionPanelRect.anchoredPosition
            + new Vector2(0f, -(dimensionPanelRect.rect.height * 0.5f + scalePanelHeight * 0.5f + gap));

        if (scaleInputField == null)
            scaleInputField = CreateScaleInputField(scalePanelRect);
        else
            scaleInputField.transform.SetParent(scalePanelRect, false);

        RectTransform inputRect = scaleInputField.GetComponent<RectTransform>();
        inputRect.anchorMin = new Vector2(0.5f, 0.5f);
        inputRect.anchorMax = new Vector2(0.5f, 0.5f);
        inputRect.pivot = new Vector2(0.5f, 0.5f);
        inputRect.sizeDelta = new Vector2(110f, 34f);
        inputRect.anchoredPosition = Vector2.zero;

        scaleInputField.contentType = TMP_InputField.ContentType.DecimalNumber;
        scaleInputField.lineType = TMP_InputField.LineType.SingleLine;
        scaleInputField.characterLimit = 12;
        scaleInputField.onEndEdit.RemoveListener(ApplyScaleInput);
        scaleInputField.onEndEdit.AddListener(ApplyScaleInput);
        SetScaleInputValue(1f);
    }

    private TMP_InputField CreateScaleInputField(RectTransform panelRect)
    {
        GameObject inputObject = new GameObject("Scale Input Field", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        inputObject.transform.SetParent(panelRect, false);
        inputObject.layer = panelRect.gameObject.layer;

        Image background = inputObject.GetComponent<Image>();
        background.color = new Color(1f, 1f, 1f, 0.16f);
        background.raycastTarget = true;

        RectTransform inputRect = inputObject.GetComponent<RectTransform>();
        inputRect.anchorMin = new Vector2(0.5f, 0.5f);
        inputRect.anchorMax = new Vector2(0.5f, 0.5f);
        inputRect.pivot = new Vector2(0.5f, 0.5f);
        inputRect.sizeDelta = new Vector2(110f, 34f);
        inputRect.anchoredPosition = Vector2.zero;

        TMP_Text inputText = CreateInputText(inputObject.transform, "Text", "1.00", Color.white);
        inputText.alignment = TextAlignmentOptions.Midline;
        inputText.margin = new Vector4(8f, 2f, 8f, 2f);

        TMP_Text placeholder = CreateInputText(inputObject.transform, "Placeholder", "Enter scale (0.5 - 2)...", new Color(1f, 1f, 1f, 0.55f));
        placeholder.alignment = TextAlignmentOptions.Midline;
        placeholder.margin = new Vector4(8f, 2f, 8f, 2f);
        placeholder.fontStyle = FontStyles.Italic;

        TMP_InputField inputField = inputObject.AddComponent<TMP_InputField>();
        inputField.textComponent = inputText;
        inputField.textViewport = inputText.rectTransform;
        inputField.placeholder = placeholder;
        inputField.targetGraphic = background;
        inputField.caretColor = Color.white;
        inputField.selectionColor = new Color(0.25f, 0.55f, 1f, 0.45f);
        inputField.SetTextWithoutNotify("1.00");
        return inputField;
    }

    private TMP_Text CreateInputText(Transform parent, string objectName, string text, Color color)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        textObject.layer = parent.gameObject.layer;

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(4f, 2f);
        textRect.offsetMax = new Vector2(-4f, -2f);

        TMP_Text tmpText = textObject.GetComponent<TMP_Text>();
        tmpText.text = text;
        if (dimensionText != null)
        {
            tmpText.font = dimensionText.font;
            tmpText.fontSize = dimensionText.fontSize;
        }
        else
        {
            tmpText.fontSize = 18f;
        }
        tmpText.color = color;
        tmpText.raycastTarget = false;
        return tmpText;
    }

    private void ApplyScaleInput(string input)
    {
        if (currentTarget == null)
        {
            SetScaleInputValue(1f);
            return;
        }

        bool parsed = float.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out float requestedScale);
        if (!parsed)
            parsed = float.TryParse(input, NumberStyles.Float, CultureInfo.CurrentCulture, out requestedScale);

        if (!parsed || float.IsNaN(requestedScale) || float.IsInfinity(requestedScale))
        {
            SetScaleInputValue(GetScaleFactor(currentTarget.localScale));
            return;
        }

        requestedScale = Mathf.Clamp(requestedScale, GetMinimumScale(), GetMaximumScale());
        currentTarget.localScale = initialLocalScale * requestedScale;
        lastScale = currentTarget.lossyScale;
        UpdateDimensionText(cachedUnscaledLocalSize, lastScale);
        SetScaleInputValue(requestedScale);
    }

    private float GetScaleFactor(Vector3 currentLocalScale)
    {
        float total = 0f;
        int axes = 0;

        AccumulateScaleRatio(Mathf.Abs(initialLocalScale.x), Mathf.Abs(currentLocalScale.x), ref total, ref axes);
        AccumulateScaleRatio(Mathf.Abs(initialLocalScale.y), Mathf.Abs(currentLocalScale.y), ref total, ref axes);
        AccumulateScaleRatio(Mathf.Abs(initialLocalScale.z), Mathf.Abs(currentLocalScale.z), ref total, ref axes);

        return axes > 0 ? total / axes : 1f;
    }

    private void AccumulateScaleRatio(float initial, float current, ref float total, ref int axes)
    {
        if (initial <= 0.000001f)
            return;

        total += current / initial;
        axes++;
    }

    private float GetMinimumScale()
    {
        return Mathf.Max(0.0001f, minScale);
    }

    private float GetMaximumScale()
    {
        return Mathf.Max(GetMinimumScale(), maxScale);
    }

    private void SetScaleInputValue(float scale)
    {
        if (scaleInputField != null)
            scaleInputField.SetTextWithoutNotify(scale.ToString("F2", CultureInfo.CurrentCulture));
    }

    private void SetPanelVisible(bool visible)
    {
        if (dimensionPanel != null && dimensionPanel.activeSelf != visible)
            dimensionPanel.SetActive(visible);

        if (scalePanel != null && scalePanel.activeSelf != visible)
            scalePanel.SetActive(visible);

        if (!visible && scaleInputField != null && scaleInputField.isFocused)
            scaleInputField.DeactivateInputField();
    }

    private void OnValidate()
    {
        minScale = Mathf.Max(0.0001f, minScale);
        maxScale = Mathf.Max(minScale, maxScale);
    }
}
