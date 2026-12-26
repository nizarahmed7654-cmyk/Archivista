using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// Attach to BottomToolbar.
/// Creates a toggle tab above the toolbar that hides/shows it.
public class ToolbarToggle : MonoBehaviour
{
    [Header("Auto-created if left empty")]
    [Tooltip("Assign an existing toggle tab button, or leave null to auto-create one.")]
    public Button toggleTabButton;

    [Header("Appearance")]
    public Color tabColor = new Color(0.055f, 0.067f, 0.125f, 0.95f);
    public Color tabBorderColor = new Color(0.118f, 0.149f, 0.251f, 1f);
    public float tabWidth = 80f;
    public float tabHeight = 30f;
    public float xOffset = 0f;   // 0 is perfect middle. 

    private RectTransform _toolbarRT;
    private bool _visible = true;
    private TextMeshProUGUI _tabLabel;
    private float _originalHeight;

    void Awake()
    {
        _toolbarRT = GetComponent<RectTransform>();

        _originalHeight = _toolbarRT.rect.height;
        if (_originalHeight < 10f) _originalHeight = 100f;

        if (toggleTabButton == null)
            CreateTab();
        else
            _tabLabel = toggleTabButton.GetComponentInChildren<TextMeshProUGUI>();

        if (toggleTabButton)
            toggleTabButton.onClick.AddListener(ToggleToolbar);

        SetVisible(_visible);
    }

    void CreateTab()
    {
        var tabGO = new GameObject("ToolbarTab");
        tabGO.transform.SetParent(transform.parent, false);

        var rt = tabGO.AddComponent<RectTransform>();

        // CHANGED: Anchor and Pivot to Bottom-Middle (0.5, 0)
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(tabWidth, tabHeight);
        rt.anchoredPosition = new Vector2(xOffset, _originalHeight);

        var img = tabGO.AddComponent<Image>();
        img.color = tabColor;

        var outline = tabGO.AddComponent<Outline>();
        outline.effectColor = tabBorderColor;
        outline.effectDistance = new Vector2(1f, -1f);
        outline.useGraphicAlpha = false;

        var btn = tabGO.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        toggleTabButton = btn;

        var lblGO = new GameObject("Label");
        lblGO.transform.SetParent(tabGO.transform, false);
        var lblRT = lblGO.AddComponent<RectTransform>();
        lblRT.anchorMin = Vector2.zero;
        lblRT.anchorMax = Vector2.one;
        lblRT.offsetMin = Vector2.zero;
        lblRT.offsetMax = Vector2.zero;

        _tabLabel = lblGO.AddComponent<TextMeshProUGUI>();
        _tabLabel.text = "▼";
        _tabLabel.fontSize = 16f;
        _tabLabel.color = new Color(0.392f, 0.455f, 0.545f, 1f);
        _tabLabel.alignment = TextAlignmentOptions.Center;
        _tabLabel.raycastTarget = false;

        var canvas = tabGO.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 10;
        tabGO.AddComponent<GraphicRaycaster>();
    }

    public void ToggleToolbar()
    {
        _visible = !_visible;
        SetVisible(_visible);
    }

    public void SetVisible(bool show)
    {
        _visible = show;

        foreach (Transform child in transform)
            child.gameObject.SetActive(show);

        _toolbarRT.sizeDelta = new Vector2(
            _toolbarRT.sizeDelta.x,
            show ? _originalHeight : 4f);

        if (toggleTabButton != null)
        {
            var tabRT = toggleTabButton.GetComponent<RectTransform>();
            if (tabRT != null)
                tabRT.anchoredPosition = new Vector2(xOffset, show ? _originalHeight : 4f);
        }

        if (_tabLabel != null)
            _tabLabel.text = show ? "▼" : "▲";
    }
}