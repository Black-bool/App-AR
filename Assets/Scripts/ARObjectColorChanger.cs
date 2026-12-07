using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using System.Collections.Generic;

public class ARObjectColorChanger : MonoBehaviour
{
    [Header("Tham chiếu AR & UI")]
    [Tooltip("Kéo XR Interaction Group từ XR Origin vào đây")]
    public XRInteractionGroup interactionGroup;

    [Tooltip("Kéo Canvas chính vào đây (để trống script sẽ tự tìm Canvas trong Scene)")]
    public Transform targetCanvas;

    [Header("Cấu hình Bảng màu tự động")]
    [Tooltip("Danh sách màu sẽ tự động tạo thành nút bấm")]
    public Color[] paletteColors = new Color[]
    {
        Color.red,
        new Color(1f, 0.5f, 0f), // Cam
        Color.yellow,
        Color.green,
        Color.cyan,
        Color.blue,
        Color.magenta,
        Color.white,
        Color.black
    };

    [Tooltip("Vị trí bảng màu tính từ cạnh dưới giữa màn hình")]
    public Vector2 panelPosition = new Vector2(0f, 320f);

    [Tooltip("Kích thước mỗi ô màu (pixel)")]
    public float buttonSize = 80f;

    [Tooltip("Khoảng cách giữa các ô màu")]
    public float spacing = 16f;

    [Tooltip("Tự động đóng bảng màu sau khi chọn xong 1 màu")]
    public bool closeAfterSelectingColor = false;

    [Tooltip("Tên biến màu trong Shader (mặc định URP là _BaseColor, Standard là _Color)")]
    public string customColorProperty = "_BaseColor";

    [Tooltip("Màu hiển thị khi vật thể đang được chọn (mặc định là màu tím)")]
    public Color selectedHighlightColor = new Color(0.55f, 0.35f, 1f, 1f);

    // Lưu màu đã đổi của từng vật thể riêng biệt
    private Dictionary<GameObject, Color> objectBaseColors = new Dictionary<GameObject, Color>();

    private GameObject currentSelectedObject;
    private GameObject colorPalettePanel;

    void Start()
    {
        BuildColorPaletteUI();
    }

    void Update()
    {
        GameObject newSelected = (interactionGroup != null && interactionGroup.focusInteractable != null)
            ? interactionGroup.focusInteractable.transform.gameObject
            : null;

        // Chỉ xử lý khi người dùng đổi đối tượng chọn hoặc bỏ chọn
        if (newSelected != currentSelectedObject)
        {
            // Trả lại màu đã lưu cho vật thể vừa bỏ chọn
            if (currentSelectedObject != null && objectBaseColors.TryGetValue(currentSelectedObject, out Color savedColor))
            {
                ApplyColorToObject(currentSelectedObject, savedColor);
            }

            currentSelectedObject = newSelected;

            // Tô màu chọn (tím) cho vật thể mới được chọn nếu nó đã từng đổi màu
            if (currentSelectedObject != null && objectBaseColors.ContainsKey(currentSelectedObject))
            {
                ApplyColorToObject(currentSelectedObject, selectedHighlightColor);
            }
        }

        // Tự ẩn bảng màu khi không còn chọn vật thể nào
        if (currentSelectedObject == null && colorPalettePanel != null && colorPalettePanel.activeSelf)
        {
            colorPalettePanel.SetActive(false);
        }
    }

    // Tự động dựng Panel và các nút màu bằng code
    private void BuildColorPaletteUI()
    {
        if (targetCanvas == null)
        {
            Canvas foundCanvas = FindFirstObjectByType<Canvas>();
            if (foundCanvas != null)
                targetCanvas = foundCanvas.transform;
            else
            {
                Debug.LogError("ARObjectColorChanger: Không tìm thấy Canvas trong Scene!");
                return;
            }
        }

        // 1. Tạo Panel nền chứa bảng màu
        colorPalettePanel = new GameObject("AutoColorPalettePanel", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        colorPalettePanel.transform.SetParent(targetCanvas, false);

        RectTransform panelRect = colorPalettePanel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0f);
        panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.anchoredPosition = panelPosition;

        Image panelBg = colorPalettePanel.GetComponent<Image>();
        panelBg.color = new Color(0f, 0f, 0f, 0.65f); // Nền đen mờ

        // Căn lề tự động xếp ngang
        HorizontalLayoutGroup layout = colorPalettePanel.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(20, 20, 20, 20);
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        // Tự co giãn Panel ôm vừa khít các nút màu
        ContentSizeFitter fitter = colorPalettePanel.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 2. Tạo từng nút màu con theo danh sách paletteColors
        for (int i = 0; i < paletteColors.Length; i++)
        {
            Color targetColor = paletteColors[i];

            GameObject btnObj = new GameObject($"ColorBtn_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(colorPalettePanel.transform, false);

            RectTransform btnRect = btnObj.GetComponent<RectTransform>();
            btnRect.sizeDelta = new Vector2(buttonSize, buttonSize);

            Image btnImg = btnObj.GetComponent<Image>();
            btnImg.color = targetColor;

            Button btn = btnObj.GetComponent<Button>();
            btn.targetGraphic = btnImg;
            btn.onClick.AddListener(() => ChangeColor(targetColor));
        }

        // Ẩn bảng màu khi mới khởi động
        colorPalettePanel.SetActive(false);
    }

    // Gán hàm này vào sự kiện OnClick() của nút Đổi màu chính
    public void ToggleColorPalette()
    {
        if (colorPalettePanel != null && currentSelectedObject != null)
        {
            colorPalettePanel.SetActive(!colorPalettePanel.activeSelf);
        }
    }

    // Đổi màu cho toàn bộ MeshRenderer của vật thể đang chọn (hỗ trợ cả URP và Standard Shader)
    public void ChangeColor(Color newColor)
    {
        if (currentSelectedObject == null) return;

        // Chỉ cần tắt Affordance ở lần đầu tiên vật thể này được đổi màu
        if (!objectBaseColors.ContainsKey(currentSelectedObject))
        {
            foreach (MonoBehaviour comp in currentSelectedObject.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (comp == null) continue;
                string typeName = comp.GetType().Name;
                if (typeName.Contains("Affordance") || typeName.Contains("MaterialPropertyBlock") || typeName.Contains("MaterialHelper"))
                {
                    comp.enabled = false;
                }
            }
        }

        // Lưu màu mới làm màu gốc và hiển thị ngay để xem trước
        objectBaseColors[currentSelectedObject] = newColor;
        ApplyColorToObject(currentSelectedObject, newColor);

        if (closeAfterSelectingColor && colorPalettePanel != null)
        {
            colorPalettePanel.SetActive(false);
        }
    }

    private void ApplyColorToObject(GameObject target, Color color)
    {
        if (target == null) return;

        MeshRenderer[] renderers = target.GetComponentsInChildren<MeshRenderer>(true);
        foreach (MeshRenderer renderer in renderers)
        {
            renderer.SetPropertyBlock(null);
            Material[] mats = renderer.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                renderer.SetPropertyBlock(null, i);

                Material mat = mats[i];
                if (!string.IsNullOrEmpty(customColorProperty) && mat.HasProperty(customColorProperty))
                    mat.SetColor(customColorProperty, color);

                if (mat.HasProperty("_BaseColor"))
                    mat.SetColor("_BaseColor", color);

                if (mat.HasProperty("_Color"))
                    mat.SetColor("_Color", color);
            }
        }
    }
}