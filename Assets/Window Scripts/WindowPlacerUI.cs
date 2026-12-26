using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class WindowPlacerUI : MonoBehaviour
{
    [Header("UI References")]
    public Transform  modelButtonContainer;
    // *** modelButtonPrefab is no longer needed — cards are built in code like FurnitureMenuUI ***
    // (keep the field so the Inspector doesn't break if something still references it, but it is unused)
    public GameObject modelButtonPrefab;

    public Slider             heightSlider;
    public Slider             widthSlider;
    public TextMeshProUGUI    heightLabel;
    public TextMeshProUGUI    widthLabel;

    public Button   placeButton;
    public Button   deleteButton;
    public Button   closeButton;
    public Button   extendButton;
    public Button   duplicateButton;

    public TMP_Dropdown duplicateCountDropdown;

    // ── Window model list (use WindowEntry instead of raw GameObjects) ─
    [Header("Window Models")]
    public List<WindowEntry> windowEntries = new List<WindowEntry>();

    [Header("MeshBuilder reference")]
    public MeshBuilder meshBuilder;

    // ── Card appearance — matches FurnitureMenuUI dark theme ──────────
    static readonly Color CardBg       = new Color(0.063f, 0.067f, 0.125f, 1f);
    static readonly Color CardBgActive = new Color(0.388f, 0.400f, 0.945f, 0.14f);
    static readonly Color BorderNormal = new Color(0.118f, 0.149f, 0.251f, 1f);
    static readonly Color BorderActive = new Color(0.388f, 0.400f, 0.945f, 1f);
    static readonly Color ThumbBg     = new Color(0.118f, 0.149f, 0.251f, 1f);
    static readonly Color LabelColor  = new Color(0.886f, 0.910f, 0.941f, 1f);
    static readonly Color LabelMuted  = new Color(0.392f, 0.455f, 0.545f, 1f);

    // Card dimensions — must match GridLayoutGroup Cell Size on modelButtonContainer
    const float CARD_W        = 82f;
    const float CARD_H        = 92f;
    const float THUMB_H_RATIO = 0.65f;

    // ── Private state ─────────────────────────────────────────────────
    private WindowMarker     _marker;
    private GameObject       _selectedModel;
    private float            _winHeight     = 1.2f;
    private float            _winWidth      = 1.0f;
    private bool             _duplicateMode = false;
    private int              _dupCount      = 2;
    private List<GameObject> _previewGos    = new List<GameObject>();
    private GameObject       _activeCard;   // currently highlighted card GO

    // ── Awake ─────────────────────────────────────────────────────────
    void Awake()
    {
        gameObject.SetActive(false);

        placeButton .onClick.AddListener(OnPlace);
        deleteButton.onClick.AddListener(OnDelete);
        closeButton .onClick.AddListener(Hide);
        if (extendButton)    extendButton   .onClick.AddListener(SetExtendMode);
        if (duplicateButton) duplicateButton.onClick.AddListener(SetDuplicateMode);

        if (duplicateCountDropdown)
        {
            duplicateCountDropdown.ClearOptions();
            var opts = new List<string>();
            for (int i = 2; i <= 10; i++) opts.Add(i.ToString());
            duplicateCountDropdown.AddOptions(opts);
            duplicateCountDropdown.value = 0;
            duplicateCountDropdown.onValueChanged.AddListener(idx =>
            {
                _dupCount = idx + 2;
                UpdatePreview();
            });
            duplicateCountDropdown.gameObject.SetActive(false);
        }

        float wallH = meshBuilder ? meshBuilder.wallHeight : 4f;
        heightSlider.minValue = 0.3f; heightSlider.maxValue = wallH;
        widthSlider .minValue = 0.3f; widthSlider .maxValue = 20f;

        heightSlider.onValueChanged.AddListener(OnHeightChanged);
        widthSlider .onValueChanged.AddListener(OnWidthChanged);

        BuildModelCards();
        RefreshModeButtons();
    }

    // ── Slider callbacks ──────────────────────────────────────────────
    void OnHeightChanged(float v)
    {
        float maxH = meshBuilder ? meshBuilder.wallHeight : 4f;
        v = Mathf.Clamp(v, 0.3f, maxH);
        _winHeight = v;
        UpdateLabels();
        UpdatePreview();
    }

    void OnWidthChanged(float v)
    {
        float markerLen = _marker != null
            ? Vector3.Distance(_marker.worldA, _marker.worldB)
            : widthSlider.maxValue;

        float maxW = _duplicateMode
            ? markerLen / Mathf.Max(1, _dupCount)
            : markerLen;

        if (v > maxW) { widthSlider.SetValueWithoutNotify(maxW); v = maxW; }
        _winWidth = v;
        UpdateLabels();
        UpdatePreview();
    }

    // ── Mode ──────────────────────────────────────────────────────────
    void SetExtendMode()
    {
        _duplicateMode = false;
        RefreshModeButtons();
        if (_marker != null)
            widthSlider.maxValue = Vector3.Distance(_marker.worldA, _marker.worldB);
        UpdatePreview();
    }

    void SetDuplicateMode()
    {
        _duplicateMode = true;
        RefreshModeButtons();
        OnWidthChanged(_winWidth);
        UpdatePreview();
    }

    void RefreshModeButtons()
    {
        SetBtnColor(extendButton,    !_duplicateMode);
        SetBtnColor(duplicateButton,  _duplicateMode);
        if (duplicateCountDropdown)
            duplicateCountDropdown.gameObject.SetActive(_duplicateMode);
    }

    void SetBtnColor(Button btn, bool active)
    {
        if (!btn) return;
        var img = btn.GetComponent<Image>();
        if (img) img.color = active
            ? new Color(0.2f, 0.6f, 1f)
            : new Color(0.85f, 0.85f, 0.85f);
    }

    // ── Model card grid (replaces BuildModelButtons) ──────────────────
    void BuildModelCards()
    {
        foreach (Transform t in modelButtonContainer) Destroy(t.gameObject);
        _activeCard = null;

        foreach (var entry in windowEntries)
        {
            if (entry == null || entry.prefab == null) continue;
            var cap  = entry;
            var card = BuildCard(entry.label, entry.thumbnail);
            card.transform.SetParent(modelButtonContainer, false);
            card.GetComponent<Button>().onClick.AddListener(() => OnCardPicked(cap, card));
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(modelButtonContainer as RectTransform);
    }

    // ── Card builder — identical logic to FurnitureMenuUI.BuildCard ───
    GameObject BuildCard(string label, Sprite thumbnail)
    {
        // Root
        var card   = new GameObject(label);
        var cardRT = card.AddComponent<RectTransform>();
        cardRT.sizeDelta = new Vector2(CARD_W, CARD_H);

        var cardImg = card.AddComponent<Image>();
        cardImg.color = CardBg;

        var outline = card.AddComponent<Outline>();
        outline.effectColor    = BorderNormal;
        outline.effectDistance = new Vector2(1f, -1f);
        outline.useGraphicAlpha = false;

        var btn = card.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;

        // Thumbnail (top 65%)
        var thumbGO = new GameObject("Thumb");
        thumbGO.transform.SetParent(card.transform, false);
        var thumbRT      = thumbGO.AddComponent<RectTransform>();
        thumbRT.anchorMin = new Vector2(0f, 1f - THUMB_H_RATIO);
        thumbRT.anchorMax = Vector2.one;
        thumbRT.offsetMin = new Vector2( 6f,  4f);
        thumbRT.offsetMax = new Vector2(-6f, -6f);

        var thumbImg = thumbGO.AddComponent<Image>();
        if (thumbnail != null)
        {
            thumbImg.sprite         = thumbnail;
            thumbImg.color          = Color.white;
            thumbImg.preserveAspect = true;
        }
        else
        {
            thumbImg.color = ThumbBg;

            var fallback = new GameObject("Fallback");
            fallback.transform.SetParent(thumbGO.transform, false);
            var fRT      = fallback.AddComponent<RectTransform>();
            fRT.anchorMin = Vector2.zero;
            fRT.anchorMax = Vector2.one;
            fRT.offsetMin = Vector2.zero;
            fRT.offsetMax = Vector2.zero;

            var fTmp       = fallback.AddComponent<TextMeshProUGUI>();
            fTmp.text      = label.Length > 0 ? label[0].ToString().ToUpper() : "?";
            fTmp.fontSize  = 22f;
            fTmp.color     = LabelMuted;
            fTmp.alignment = TextAlignmentOptions.Center;
            fTmp.raycastTarget = false;
        }
        thumbImg.raycastTarget = false;

        // Label (bottom 35%)
        var lblGO = new GameObject("Label");
        lblGO.transform.SetParent(card.transform, false);
        var lblRT      = lblGO.AddComponent<RectTransform>();
        lblRT.anchorMin = new Vector2(0f, 0f);
        lblRT.anchorMax = new Vector2(1f, 1f - THUMB_H_RATIO);
        lblRT.offsetMin = new Vector2( 4f,  3f);
        lblRT.offsetMax = new Vector2(-4f, -2f);

        var lbl = lblGO.AddComponent<TextMeshProUGUI>();
        lbl.text               = label;
        lbl.fontSize           = 9f;
        lbl.color              = LabelColor;
        lbl.alignment          = TextAlignmentOptions.Center;
        lbl.overflowMode       = TextOverflowModes.Truncate;
        lbl.enableWordWrapping = true;
        lbl.raycastTarget      = false;

        return card;
    }

    // ── Highlight helpers ─────────────────────────────────────────────
    void SetCardActive(GameObject card, bool active)
    {
        var img     = card.GetComponent<Image>();
        var outline = card.GetComponent<Outline>();
        if (img)     img.color           = active ? CardBgActive : CardBg;
        if (outline) outline.effectColor = active ? BorderActive : BorderNormal;
    }

    void ClearModelButtonHighlights()
    {
        if (_activeCard != null) { SetCardActive(_activeCard, false); _activeCard = null; }
    }

    void HighlightModelButton(GameObject prefab)
    {
        // Find the card whose name matches the entry label for this prefab
        int idx = windowEntries.FindIndex(e => e != null && e.prefab == prefab);
        if (idx < 0) return;
        int i = 0;
        foreach (Transform t in modelButtonContainer)
        {
            bool active = (i == idx);
            SetCardActive(t.gameObject, active);
            if (active) _activeCard = t.gameObject;
            i++;
        }
    }

    // ── Card picked ───────────────────────────────────────────────────
    void OnCardPicked(WindowEntry entry, GameObject card)
    {
        if (_activeCard != null) SetCardActive(_activeCard, false);
        _activeCard    = card;
        _selectedModel = entry.prefab;
        SetCardActive(_activeCard, true);
        UpdatePreview();
    }

    // ── Show ──────────────────────────────────────────────────────────
    public void Show(WindowMarker marker)
    {
        _marker = marker;
        float wallH     = meshBuilder.wallHeight;
        float markerLen = Vector3.Distance(marker.worldA, marker.worldB);

        if (marker.isPlaced && marker.placedPrefab)
        {
            Destroy(marker.placedPrefab);
            marker.placedPrefab = null;
            marker.isPlaced     = false;
            SetMarkerVisible(marker, true);
            meshBuilder.RebuildWindow(marker, wallH * 0.30f, wallH * 0.78f);

            _winHeight     = marker.savedWinHeight  > 0f ? marker.savedWinHeight : Mathf.Clamp(wallH * 0.48f, 0.3f, wallH);
            _winWidth      = marker.savedWinWidth   > 0f ? marker.savedWinWidth  : Mathf.Clamp(markerLen * 0.8f, 0.3f, markerLen);
            _duplicateMode = marker.savedIsDuplicate;
            _dupCount      = marker.savedDupCount > 1   ? marker.savedDupCount   : 2;

            if (marker.savedModel != null)
            {
                _selectedModel = marker.savedModel;
                HighlightModelButton(_selectedModel);
            }
        }
        else
        {
            _winHeight     = Mathf.Clamp(wallH * 0.48f, 0.3f, wallH);
            _winWidth      = Mathf.Clamp(markerLen * 0.8f, 0.3f, markerLen);
            _duplicateMode = false;
            _dupCount      = 2;
            _selectedModel = null;
            ClearModelButtonHighlights();
        }

        heightSlider.maxValue = wallH;
        widthSlider .maxValue = markerLen;
        heightSlider.SetValueWithoutNotify(_winHeight);
        widthSlider .SetValueWithoutNotify(_winWidth);

        if (duplicateCountDropdown)
            duplicateCountDropdown.SetValueWithoutNotify(Mathf.Clamp(_dupCount - 2, 0, 8));

        RefreshModeButtons();
        UpdateLabels();
        gameObject.SetActive(true);
        UpdatePreview();
    }

    // ── Hide ──────────────────────────────────────────────────────────
    public void Hide()
    {
        ClearPreview();
        if (_marker != null)
        {
            var r = _marker.GetComponent<Renderer>();
            if (r) r.material.color = new Color(0.2f, 0.5f, 1f, 0.4f);
        }
        _marker = null;
        gameObject.SetActive(false);
    }

    void UpdateLabels()
    {
        if (heightLabel) heightLabel.text = "Height: " + _winHeight.ToString("F2") + "m";
        if (widthLabel)
        {
            widthLabel.text = _duplicateMode
                ? "Width each: " + _winWidth.ToString("F2") + "m  ×" + _dupCount
                : "Width: "      + _winWidth.ToString("F2") + "m";
        }
    }

    // ── Preview ───────────────────────────────────────────────────────
    void ClearPreview()
    {
        foreach (var g in _previewGos) if (g) Destroy(g);
        _previewGos.Clear();
    }

    void UpdatePreview()
    {
        ClearPreview();
        if (_marker == null || !_selectedModel) return;

        float wallH   = meshBuilder.wallHeight;
        float sill    = ComputeSill(wallH, _winHeight);
        float centreY = sill + _winHeight * 0.5f;
        Vector3 inward = GetInwardNorm();
        float   yRot   = Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg;

        GetModelSize(_selectedModel, out float mW, out float mH);

        List<GameObject> list = _duplicateMode
            ? SpawnDuplicate(centreY, yRot, inward, mW, mH)
            : SpawnExtend   (centreY, yRot, inward, mW, mH);

        foreach (var g in list) { SetPreviewAlpha(g, 0.55f); _previewGos.Add(g); }
    }

    // ── Place ─────────────────────────────────────────────────────────
    public void OnPlace()
    {
        if (_marker == null || !_selectedModel)
        {
            Debug.LogWarning("[WindowPlacerUI] Select a window model first.");
            return;
        }

        if (_marker.placedPrefab) Destroy(_marker.placedPrefab);
        ClearPreview();

        float wallH   = meshBuilder.wallHeight;
        float sill    = ComputeSill(wallH, _winHeight);
        float top     = sill + _winHeight;
        float centreY = sill + _winHeight * 0.5f;
        Vector3 inward = GetInwardNorm();
        float   yRot   = Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg;

        GetModelSize(_selectedModel, out float mW, out float mH);

        List<GameObject> spawned = _duplicateMode
            ? SpawnDuplicate(centreY, yRot, inward, mW, mH)
            : SpawnExtend   (centreY, yRot, inward, mW, mH);

        var group = new GameObject("PlacedWindow_" + _marker.name);
        group.transform.position = Vector3.zero;
        foreach (var g in spawned) g.transform.SetParent(group.transform, true);

        _marker.placedPrefab     = group;
        _marker.currentSill      = sill;
        _marker.currentTop       = top;
        _marker.isPlaced         = true;
        _marker.savedWinHeight   = _winHeight;
        _marker.savedWinWidth    = _winWidth;
        _marker.savedIsDuplicate = _duplicateMode;
        _marker.savedDupCount    = _dupCount;
        _marker.savedModel       = _selectedModel;

        float openingW = _duplicateMode ? _winWidth * _dupCount : _winWidth;
        meshBuilder.RebuildWindow(_marker, sill, top, openingW);

        SetMarkerVisible(_marker, false);
        Hide();
    }

    // ── Spawn helpers ─────────────────────────────────────────────────
    List<GameObject> SpawnExtend(float centreY, float yRot, Vector3 inward, float mW, float mH)
    {
        var list = new List<GameObject>();
        var go   = Instantiate(_selectedModel, WallCentre(centreY, inward), Quaternion.Euler(0, yRot, 0));
        DisableColliders(go);
        float sx = mW > 0.001f ? SafeScale(go.transform.localScale.x * (_winWidth  / mW)) : 1f;
        float sy = mH > 0.001f ? SafeScale(go.transform.localScale.y * (_winHeight / mH)) : 1f;
        go.transform.localScale = new Vector3(sx, sy, go.transform.localScale.z);
        list.Add(go);
        return list;
    }

    List<GameObject> SpawnDuplicate(float centreY, float yRot, Vector3 inward, float mW, float mH)
    {
        var list = new List<GameObject>();
        if (mW <= 0.001f || mH <= 0.001f) return list;

        int   count  = Mathf.Max(2, _dupCount);
        float totalW = _winWidth * count;

        var tmp = Instantiate(_selectedModel, Vector3.zero, Quaternion.identity);
        float baseScaleX = tmp.transform.localScale.x;
        float baseScaleY = tmp.transform.localScale.y;
        float baseScaleZ = tmp.transform.localScale.z;
        Destroy(tmp);

        Vector3 dir      = (_marker.worldB - _marker.worldA).normalized;
        Vector3 centre   = WallCentre(centreY, inward);
        Vector3 startPos = centre - dir * (totalW * 0.5f) + dir * (_winWidth * 0.5f);

        float sx = mW > 0.001f ? SafeScale(baseScaleX * (_winWidth  / mW)) : baseScaleX;
        float sy = mH > 0.001f ? SafeScale(baseScaleY * (_winHeight / mH)) : baseScaleY;

        for (int i = 0; i < count; i++)
        {
            var go = Instantiate(_selectedModel,
                                 startPos + dir * (_winWidth * i),
                                 Quaternion.Euler(0, yRot, 0));
            DisableColliders(go);
            go.transform.localScale = new Vector3(sx, sy, baseScaleZ);
            list.Add(go);
        }
        return list;
    }

    // ── Utilities ─────────────────────────────────────────────────────
    Vector3 GetInwardNorm()
    {
        Vector3 wallMid  = (_marker.worldA + _marker.worldB) * 0.5f;
        Vector3 toCamera = Camera.main.transform.position - wallMid;
        toCamera.y = 0f;
        Vector3 inward = _marker.wallNorm;
        if (Vector3.Dot(toCamera, inward) < 0f) inward = -inward;
        return inward.normalized;
    }

    float ComputeSill(float wallH, float winH)
        => Mathf.Clamp((wallH - winH) * 0.35f, 0f, Mathf.Max(0f, wallH - winH));

    Vector3 WallCentre(float centreY, Vector3 inward)
        => (_marker.worldA + _marker.worldB) * 0.5f
         + Vector3.up * centreY
         + inward * (meshBuilder.wallThickness * 0.52f);

    void GetModelSize(GameObject prefab, out float w, out float h)
    {
        w = 1f; h = 1f;
        var tmp2 = Instantiate(prefab, Vector3.zero, Quaternion.identity);
        Bounds b = new Bounds(); bool hasB = false;
        foreach (var r in tmp2.GetComponentsInChildren<Renderer>())
        { if (!hasB) { b = r.bounds; hasB = true; } else b.Encapsulate(r.bounds); }
        Destroy(tmp2);
        if (!hasB || float.IsInfinity(b.size.x) || float.IsNaN(b.size.x)) return;
        if (b.size.x > 0.001f) w = b.size.x;
        if (b.size.y > 0.001f) h = b.size.y;
    }

    static void DisableColliders(GameObject go)
    { foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false; }

    static float SafeScale(float v)
    { return (float.IsNaN(v) || float.IsInfinity(v)) ? 1f : Mathf.Clamp(v, 0.01f, 50f); }

    static void SetPreviewAlpha(GameObject go, float a)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            foreach (var mat in r.materials)
            { Color c = mat.color; c.a = a; mat.color = c; }
    }

    static void SetMarkerVisible(WindowMarker marker, bool visible)
    {
        foreach (var r in marker.GetComponentsInChildren<Renderer>())
            r.enabled = visible;
    }

    public void OnDelete()
    {
        if (_marker)
        {
            meshBuilder.RebuildWindow(_marker, meshBuilder.wallHeight, meshBuilder.wallHeight, -1f);
            _marker.DeleteMarker();
        }
        Hide();
    }
}