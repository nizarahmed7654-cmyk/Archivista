using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class DoorPlacerUI : MonoBehaviour
{
    [Header("UI References")]
    public Transform  modelButtonContainer;
    // modelButtonPrefab kept so the Inspector doesn't break, but it is unused — cards are built in code
    public GameObject modelButtonPrefab;

    public Slider             heightSlider;
    public Slider             widthSlider;
    public TextMeshProUGUI    heightLabel;
    public TextMeshProUGUI    widthLabel;

    public Button placeButton;
    public Button deleteButton;
    public Button closeButton;

    // ── Door model list (use DoorEntry instead of raw GameObjects) ─────
    [Header("Door Models")]
    public List<DoorEntry> doorEntries = new List<DoorEntry>();

    [Header("MeshBuilder reference")]
    public MeshBuilder meshBuilder;

    // ── Card appearance — matches FurnitureMenuUI / WindowPlacerUI dark theme ──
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
    private DoorMarker       _marker;
    private GameObject       _selectedModel;
    private float            _doorHeight = 2.1f;
    private float            _doorWidth  = 1.0f;
    private List<GameObject> _previewGos = new List<GameObject>();
    private GameObject       _activeCard;   // currently highlighted card GO

    // ── Awake ─────────────────────────────────────────────────────────
    void Awake()
    {
        gameObject.SetActive(false);

        placeButton .onClick.AddListener(OnPlace);
        deleteButton.onClick.AddListener(OnDelete);
        closeButton .onClick.AddListener(Hide);

        float wallH = meshBuilder ? meshBuilder.wallHeight : 4f;
        heightSlider.minValue = 0.5f; heightSlider.maxValue = wallH * 0.95f;
        widthSlider .minValue = 0.3f; widthSlider .maxValue = 5f;

        heightSlider.onValueChanged.AddListener(v => { _doorHeight = v;              UpdateLabels(); UpdatePreview(); });
        widthSlider .onValueChanged.AddListener(v => { _doorWidth  = ClampWidth(v);  UpdateLabels(); UpdatePreview(); });

        BuildModelCards();
    }

    float ClampWidth(float v)
    {
        if (_marker == null) return v;
        return Mathf.Clamp(v, 0.3f, Vector3.Distance(_marker.worldA, _marker.worldB));
    }

    // ── Model card grid (replaces BuildModelButtons) ──────────────────
    void BuildModelCards()
    {
        foreach (Transform t in modelButtonContainer) Destroy(t.gameObject);
        _activeCard = null;

        foreach (var entry in doorEntries)
        {
            if (entry == null || entry.prefab == null) continue;
            var cap  = entry;
            var card = BuildCard(entry.label, entry.thumbnail);
            card.transform.SetParent(modelButtonContainer, false);
            card.GetComponent<Button>().onClick.AddListener(() => OnCardPicked(cap, card));
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(modelButtonContainer as RectTransform);
    }

    // ── Card builder — identical to FurnitureMenuUI.BuildCard ─────────
    GameObject BuildCard(string label, Sprite thumbnail)
    {
        // Root
        var card   = new GameObject(label);
        var cardRT = card.AddComponent<RectTransform>();
        cardRT.sizeDelta = new Vector2(CARD_W, CARD_H);

        var cardImg = card.AddComponent<Image>();
        cardImg.color = CardBg;

        var outline = card.AddComponent<Outline>();
        outline.effectColor     = BorderNormal;
        outline.effectDistance  = new Vector2(1f, -1f);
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

            var fTmp           = fallback.AddComponent<TextMeshProUGUI>();
            fTmp.text          = label.Length > 0 ? label[0].ToString().ToUpper() : "?";
            fTmp.fontSize      = 22f;
            fTmp.color         = LabelMuted;
            fTmp.alignment     = TextAlignmentOptions.Center;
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
        int idx = doorEntries.FindIndex(e => e != null && e.prefab == prefab);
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
    void OnCardPicked(DoorEntry entry, GameObject card)
    {
        if (_activeCard != null) SetCardActive(_activeCard, false);
        _activeCard    = card;
        _selectedModel = entry.prefab;
        SetCardActive(_activeCard, true);
        UpdatePreview();
    }

    // ── Show / Hide ───────────────────────────────────────────────────
    public void Show(DoorMarker marker)
    {
        _marker = marker;
        float markerLen = Vector3.Distance(marker.worldA, marker.worldB);
        float wallH     = meshBuilder.wallHeight;

        if (marker.isPlaced && marker.placedPrefab)
        {
            Destroy(marker.placedPrefab);
            marker.placedPrefab = null;
            marker.isPlaced     = false;
            SetMarkerVisible(marker, true);

            _doorHeight = marker.savedDoorHeight > 0f ? marker.savedDoorHeight : wallH * 0.85f;
            _doorWidth  = marker.savedDoorWidth  > 0f ? marker.savedDoorWidth  : Mathf.Clamp(markerLen * 0.9f, 0.3f, markerLen);

            if (marker.savedModel != null)
            {
                _selectedModel = marker.savedModel;
                HighlightModelButton(_selectedModel);
            }
            meshBuilder.RebuildDoor(marker, _doorHeight, _doorWidth);
        }
        else
        {
            _doorHeight    = Mathf.Clamp(wallH * 0.85f, 0.5f, wallH * 0.95f);
            _doorWidth     = Mathf.Clamp(markerLen * 0.9f, 0.3f, markerLen);
            _selectedModel = null;
            ClearModelButtonHighlights();
        }

        heightSlider.maxValue = wallH * 0.95f;
        widthSlider .maxValue = markerLen;
        heightSlider.SetValueWithoutNotify(_doorHeight);
        widthSlider .SetValueWithoutNotify(_doorWidth);

        UpdateLabels();
        gameObject.SetActive(true);
        UpdatePreview();
    }

    public void Hide()
    {
        ClearPreview();
        if (_marker != null)
        {
            var r = _marker.GetComponent<Renderer>();
            if (r) r.material.color = new Color(0.1f, 0.9f, 0.2f, 0.4f);
        }
        _marker = null;
        gameObject.SetActive(false);
    }

    void UpdateLabels()
    {
        if (heightLabel) heightLabel.text = "Height: " + _doorHeight.ToString("F2") + "m";
        if (widthLabel)  widthLabel .text = "Width:  " + _doorWidth .ToString("F2") + "m";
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
        var go = SpawnDoor(isPreview: true);
        if (go) { SetPreviewAlpha(go, 0.55f); _previewGos.Add(go); }
    }

    // ── Place ─────────────────────────────────────────────────────────
    void OnPlace()
    {
        if (_marker == null || !_selectedModel)
        {
            Debug.LogWarning("[DoorPlacerUI] Select a door model first.");
            return;
        }

        if (_marker.placedPrefab) Destroy(_marker.placedPrefab);
        ClearPreview();

        var placed = SpawnDoor(isPreview: false);
        if (placed == null) return;

        _marker.placedPrefab    = placed;
        _marker.doorHeight      = _doorHeight;
        _marker.isPlaced        = true;
        _marker.savedDoorHeight = _doorHeight;
        _marker.savedDoorWidth  = _doorWidth;
        _marker.savedModel      = _selectedModel;

        Vector3 wallDir   = (_marker.worldB - _marker.worldA).normalized;
        Vector3 openCtr   = (_marker.worldA + _marker.worldB) * 0.5f;
        float   markerLen = Vector3.Distance(_marker.worldA, _marker.worldB);
        float   halfDW    = Mathf.Min(_doorWidth, markerLen) * 0.5f;
        _marker.hingePoint   = openCtr - wallDir * halfDW;
        _marker.hingePoint.y = 0f;

        meshBuilder.RebuildDoor(_marker, _doorHeight, _doorWidth);
        EnableAllColliders(placed);
        _marker.RecordBasePose();

        SetMarkerVisible(_marker, false);
        Hide();
    }

    // ── Spawn ─────────────────────────────────────────────────────────
    GameObject SpawnDoor(bool isPreview)
    {
        if (_marker == null || !_selectedModel) return null;

        Vector3 inward    = GetInwardNorm();
        float   yRot      = Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg;
        Vector3 wallDir   = (_marker.worldB - _marker.worldA).normalized;
        float   markerLen = Vector3.Distance(_marker.worldA, _marker.worldB);
        Vector3 openCtr   = (_marker.worldA + _marker.worldB) * 0.5f;
        Vector3 pos       = new Vector3(openCtr.x, 0f, openCtr.z);

        var go = Object.Instantiate(_selectedModel, pos, Quaternion.Euler(0, yRot, 0));
        if (isPreview) DisableColliders(go);

        GetModelSize(_selectedModel, yRot, wallDir, out float mW, out float mH);
        float sx = mW > 0.001f ? SafeScale(go.transform.localScale.x * (_doorWidth  / mW)) : 1f;
        float sy = mH > 0.001f ? SafeScale(go.transform.localScale.y * (_doorHeight / mH)) : 1f;
        // Z is scaled to match X so all horizontal axes are uniform.
        // This prevents the Animator's HingePivot rotation from being warped
        // by non-uniform scale, which caused the door to barely move and
        // clip into the jamb.
        go.transform.localScale = new Vector3(sx, sy, sx);

        Bounds b = GetBounds(go);
        if (b.size != Vector3.zero)
        {
            float wallAdj = Vector3.Dot(b.center - openCtr, wallDir);
            float normAdj = Vector3.Dot(b.center - openCtr, inward);
            go.transform.position -= wallDir * wallAdj + inward * normAdj;
            b.center -= wallDir * wallAdj + inward * normAdj;
            go.transform.position += Vector3.up * (-b.min.y);
        }

        return go;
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

    void GetModelSize(GameObject prefab, float yRot, Vector3 wallDir,
                      out float w, out float h)
    {
        w = 1f; h = 1f;
        var tmp = Instantiate(prefab, Vector3.zero, Quaternion.Euler(0, yRot, 0));
        Bounds b = GetBounds(tmp);
        Destroy(tmp);
        if (b.size == Vector3.zero) return;
        float projW = Mathf.Abs(wallDir.x) * b.size.x + Mathf.Abs(wallDir.z) * b.size.z;
        if (projW > 0.001f) w = projW;
        if (b.size.y > 0.001f) h = b.size.y;
    }

    static Bounds GetBounds(GameObject go)
    {
        Bounds b = new Bounds(); bool hasB = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        { if (!hasB) { b = r.bounds; hasB = true; } else b.Encapsulate(r.bounds); }
        return b;
    }

    static void DisableColliders(GameObject go)
    { foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false; }

    static void EnableAllColliders(GameObject go)
    { foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = true; }

    static float SafeScale(float v)
    { return (float.IsNaN(v) || float.IsInfinity(v)) ? 1f : Mathf.Clamp(v, 0.01f, 50f); }

    static void SetPreviewAlpha(GameObject go, float a)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            foreach (var mat in r.materials)
            { Color c = mat.color; c.a = a; mat.color = c; }
    }

    static void SetMarkerVisible(DoorMarker marker, bool visible)
    {
        foreach (var r in marker.GetComponentsInChildren<Renderer>())
            r.enabled = visible;
    }

    void OnDelete()
    {
        if (_marker) _marker.DeleteMarker();
        Hide();
    }
}