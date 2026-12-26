using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Furniture Light Menu — opened only by FurnitureEditUI "Place Light" button.
/// Mirrors DecorationMenuUI exactly, with two differences:
///   1. No category dropdown — all entries shown in one flat grid.
///   2. PlaceGhost adds LightItem (not FurnitureItem) so clicking the placed
///      light opens LightEditUI instead of FurnitureEditUI.
/// Uses its own FurnitureLightCategory/FurnitureLightEntry catalogue —
/// independent of LightPlacer's ceiling/wall/floor light lists.
/// </summary>
public class FurnitureLightMenuUI : MonoBehaviour
{
    [Header("Furniture Light Catalogue")]
    public List<FurnitureLightCategory> categories = new List<FurnitureLightCategory>();

    [Header("UI")]
    public TextMeshProUGUI titleLabel;
    public Transform       modelListContainer;   // Content inside ScrollRect — GridLayoutGroup
    public GameObject      anchorPanel;
    public Transform       anchorGrid;
    public Button          placeButton;
    public Button          closeButton;

    // ── Card appearance — identical to DecorationMenuUI / FurnitureMenuUI ──
    static readonly Color CardBg       = new Color(0.063f, 0.067f, 0.125f, 1f);
    static readonly Color CardBgActive = new Color(0.388f, 0.400f, 0.945f, 0.14f);
    static readonly Color BorderNormal = new Color(0.118f, 0.149f, 0.251f, 1f);
    static readonly Color BorderActive = new Color(0.388f, 0.400f, 0.945f, 1f);
    static readonly Color ThumbBg     = new Color(0.118f, 0.149f, 0.251f, 1f);
    static readonly Color LabelColor  = new Color(0.886f, 0.910f, 0.941f, 1f);
    static readonly Color LabelMuted  = new Color(0.392f, 0.455f, 0.545f, 1f);

    const float CARD_W        = 82f;
    const float CARD_H        = 92f;
    const float THUMB_H_RATIO = 0.65f;

    // ── Anchor definitions — identical to DecorationMenuUI ───────────────
    private const float EDGE_PAD = 0.3f;
    private static readonly (string label, float nx, float nz)[] ANCHORS =
    {
        ("↖ Back-L",  EDGE_PAD,       1f - EDGE_PAD),
        ("↑ Back",    0.5f,           1f - EDGE_PAD),
        ("↗ Back-R",  1f - EDGE_PAD,  1f - EDGE_PAD),
        ("← Left",    EDGE_PAD,       0.5f          ),
        ("● Center",  0.5f,           0.5f          ),
        ("→ Right",   1f - EDGE_PAD,  0.5f          ),
        ("↙ Front-L", EDGE_PAD,       EDGE_PAD      ),
        ("↓ Front",   0.5f,           EDGE_PAD      ),
        ("↘ Front-R", 1f - EDGE_PAD,  EDGE_PAD      ),
    };

    // ── State ─────────────────────────────────────────────────────────────
    private FurnitureItem      _targetFurniture;
    private FurnitureLightEntry _pendingEntry;
    private GameObject          _ghost;
    private GameObject          _activeCard;
    private GameObject          _activeAnchorButton;
    private int                 _currentAnchorIndex = 4;

    private float _surfTopY;
    private float _surfMinX, _surfMaxX, _surfMinZ, _surfMaxZ;

    // ──────────────────────────────────────────────────────────────────────
    void Awake()
    {
        if (closeButton) closeButton.onClick.AddListener(Close);
        if (placeButton) placeButton.onClick.AddListener(PlaceGhost);
        if (anchorPanel) anchorPanel.SetActive(false);
        gameObject.SetActive(false);
    }

    void Start()
    {
        BuildAnchorButtons();
    }

    // ── Public API ────────────────────────────────────────────────────────

    public void OpenForFurniture(FurnitureItem furniture)
    {
        _targetFurniture    = furniture;
        _activeCard         = null;
        _currentAnchorIndex = 4;
        DestroyGhost();

        if (titleLabel) titleLabel.text = $"Add Light to: {furniture.gameObject.name}";

        CacheFurnitureBounds(furniture);
        if (anchorPanel) anchorPanel.SetActive(false);

        gameObject.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;

        BuildModelList();
    }

    public void Close()
    {
        DestroyGhost();
        _targetFurniture    = null;
        _activeCard         = null;
        _activeAnchorButton = null;
        if (anchorPanel) anchorPanel.SetActive(false);
        gameObject.SetActive(false);
    }

    // ── Furniture bounds ──────────────────────────────────────────────────

    void CacheFurnitureBounds(FurnitureItem furniture)
    {
        _surfTopY = float.MinValue;
        _surfMinX = float.MaxValue; _surfMaxX = float.MinValue;
        _surfMinZ = float.MaxValue; _surfMaxZ = float.MinValue;

        foreach (var r in furniture.GetComponentsInChildren<Renderer>())
        {
            if (r.bounds.size.magnitude > 50f) continue;
            // Skip renderers belonging to items already placed on this furniture
            Transform t = r.transform;
            if (t.GetComponentInParent<RoomDecorItem>()  != null) continue;
            if (t.GetComponentInParent<ApplianceItem>()  != null) continue;
            if (t.GetComponentInParent<LightItem>()      != null) continue;

            Bounds b = r.bounds;
            if (b.max.y > _surfTopY) _surfTopY = b.max.y;
            if (b.min.x < _surfMinX) _surfMinX = b.min.x;
            if (b.max.x > _surfMaxX) _surfMaxX = b.max.x;
            if (b.min.z < _surfMinZ) _surfMinZ = b.min.z;
            if (b.max.z > _surfMaxZ) _surfMaxZ = b.max.z;
        }
    }

    Vector3 AnchorToWorldPos(int anchorIndex)
    {
        float nx = ANCHORS[anchorIndex].nx;
        float nz = ANCHORS[anchorIndex].nz;
        float x  = Mathf.Lerp(_surfMinX, _surfMaxX, nx);
        float z  = Mathf.Lerp(_surfMinZ, _surfMaxZ, nz);
        return new Vector3(x, _surfTopY, z);
    }

    // ── Model list — flat grid, no dropdown ───────────────────────────────
    // All entries from all categories shown together.

    void BuildModelList()
    {
        // Detach before destroy so GridLayoutGroup is clean immediately
        for (int i = modelListContainer.childCount - 1; i >= 0; i--)
        {
            Transform child = modelListContainer.GetChild(i);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }

        if (categories.Count == 0) return;

        foreach (var category in categories)
        {
            foreach (var entry in category.entries)
            {
                var cap  = entry;
                var card = BuildCard(entry.label, entry.thumbnail);
                card.transform.SetParent(modelListContainer, false);
                card.GetComponent<Button>().onClick.AddListener(() => OnLightPicked(cap, card));
            }
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(modelListContainer as RectTransform);
    }

    // ── Card builder — identical to DecorationMenuUI ──────────────────────

    GameObject BuildCard(string label, Sprite thumbnail)
    {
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

        // Thumbnail area (top 65%)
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
            fRT.anchorMin = Vector2.zero; fRT.anchorMax = Vector2.one;
            fRT.offsetMin = Vector2.zero; fRT.offsetMax = Vector2.zero;
            var fTmp           = fallback.AddComponent<TextMeshProUGUI>();
            fTmp.text          = label.Length > 0 ? label[0].ToString().ToUpper() : "?";
            fTmp.fontSize      = 44f;
            fTmp.color         = LabelMuted;
            fTmp.alignment     = TextAlignmentOptions.Center;
            fTmp.raycastTarget = false;
        }
        thumbImg.raycastTarget = false;

        // Label area (bottom 35%)
        var lblGO = new GameObject("Label");
        lblGO.transform.SetParent(card.transform, false);
        var lblRT      = lblGO.AddComponent<RectTransform>();
        lblRT.anchorMin = new Vector2(0f, 0f);
        lblRT.anchorMax = new Vector2(1f, 1f - THUMB_H_RATIO);
        lblRT.offsetMin = new Vector2( 4f,  3f);
        lblRT.offsetMax = new Vector2(-4f, -2f);
        var lbl = lblGO.AddComponent<TextMeshProUGUI>();
        lbl.text               = label;
        lbl.fontSize           = 18f;
        lbl.color              = LabelColor;
        lbl.alignment          = TextAlignmentOptions.Center;
        lbl.overflowMode       = TextOverflowModes.Truncate;
        lbl.enableWordWrapping = true;
        lbl.raycastTarget      = false;

        return card;
    }

    // ── Card highlight ────────────────────────────────────────────────────

    void SetCardActive(GameObject card, bool active)
    {
        var img     = card.GetComponent<Image>();
        var outline = card.GetComponent<Outline>();
        if (img)     img.color           = active ? CardBgActive : CardBg;
        if (outline) outline.effectColor = active ? BorderActive : BorderNormal;
    }

    // ── Light picked ──────────────────────────────────────────────────────

    void OnLightPicked(FurnitureLightEntry entry, GameObject card)
    {
        if (_targetFurniture == null) return;

        if (_activeCard != null) SetCardActive(_activeCard, false);
        _activeCard = card;
        SetCardActive(_activeCard, true);

        _pendingEntry = entry;
        SpawnGhost(entry);
        if (anchorPanel) anchorPanel.SetActive(true);
    }

    // ── Anchor buttons ────────────────────────────────────────────────────

    void BuildAnchorButtons()
    {
        if (anchorGrid == null) return;
        foreach (Transform child in anchorGrid) Destroy(child.gameObject);

        for (int i = 0; i < ANCHORS.Length; i++)
        {
            int    idx = i;
            string lbl = ANCHORS[i].label;

            var btnGO = new GameObject(lbl);
            btnGO.transform.SetParent(anchorGrid, false);

            var rt = btnGO.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(80f, 40f);

            var img = btnGO.AddComponent<Image>();
            img.color = (i == 4)
                ? new Color(0.388f, 0.400f, 0.945f, 0.4f)
                : new Color(0.063f, 0.067f, 0.125f, 1f);

            if (i == 4) _activeAnchorButton = btnGO;

            var btn = btnGO.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => OnAnchorClicked(idx, btnGO));

            var lblGO = new GameObject("Label");
            lblGO.transform.SetParent(btnGO.transform, false);
            var lblRT = lblGO.AddComponent<RectTransform>();
            lblRT.anchorMin = Vector2.zero; lblRT.anchorMax = Vector2.one;
            lblRT.offsetMin = Vector2.zero; lblRT.offsetMax = Vector2.zero;

            var tmp = lblGO.AddComponent<TextMeshProUGUI>();
            tmp.text          = lbl;
            tmp.fontSize      = 11f;
            tmp.alignment     = TextAlignmentOptions.Center;
            tmp.color         = Color.white;
            tmp.raycastTarget = false;
        }
    }

    void OnAnchorClicked(int anchorIndex, GameObject btnGO)
    {
        if (_activeAnchorButton != null)
        {
            var prev = _activeAnchorButton.GetComponent<Image>();
            if (prev) prev.color = new Color(0.063f, 0.067f, 0.125f, 1f);
        }
        _activeAnchorButton = btnGO;
        var cur = btnGO.GetComponent<Image>();
        if (cur) cur.color = new Color(0.388f, 0.400f, 0.945f, 0.4f);

        _currentAnchorIndex = anchorIndex;
        if (_ghost != null) MoveGhostToAnchor(anchorIndex);
    }

    // ── Ghost ─────────────────────────────────────────────────────────────

    void SpawnGhost(FurnitureLightEntry entry)
    {
        DestroyGhost();
        _ghost = Instantiate(entry.prefab);
        _ghost.name = "__FurnitureLightGhost__";
        foreach (var col in _ghost.GetComponentsInChildren<Collider>()) col.enabled = false;
        foreach (var l   in _ghost.GetComponentsInChildren<Light>())    l.enabled   = false;
        MakeTransparent(_ghost, 0.45f);
        MoveGhostToAnchor(_currentAnchorIndex);
    }

    void MoveGhostToAnchor(int anchorIndex)
    {
        if (_ghost == null) return;
        Vector3 anchorPos = AnchorToWorldPos(anchorIndex);
        _ghost.transform.position = anchorPos;
        _ghost.transform.rotation = _pendingEntry.prefab.transform.rotation;

        float minY = float.MaxValue;
        foreach (var r in _ghost.GetComponentsInChildren<Renderer>())
        {
            if (r.bounds.size.magnitude > 50f) continue;
            if (r.bounds.min.y < minY) minY = r.bounds.min.y;
        }
        if (minY < float.MaxValue)
            _ghost.transform.position += new Vector3(0f, anchorPos.y - minY, 0f);
    }

    void DestroyGhost()
    {
        if (_ghost != null) { Destroy(_ghost); _ghost = null; }
    }

    // ── Place ─────────────────────────────────────────────────────────────
    // Key difference from DecorationMenuUI: adds LightItem instead of FurnitureItem
    // so clicking the placed model opens LightEditUI.

    void PlaceGhost()
    {
        if (_ghost == null || _pendingEntry == null || _targetFurniture == null) return;

        Vector3    finalPos = _ghost.transform.position;
        Quaternion finalRot = _ghost.transform.rotation;
        DestroyGhost();
        if (anchorPanel) anchorPanel.SetActive(false);

        // Spawn the real model
        GameObject go = Instantiate(_pendingEntry.prefab, finalPos, finalRot);
        go.name = _pendingEntry.label;
        go.transform.SetParent(_targetFurniture.transform, worldPositionStays: true);

        // Add selection collider
        AddSelectionCollider(go);

        // Add LightItem — makes click → LightEditUI
        // FIX: set instanceId and furnitureLightEntry so SaveManager can save/load this object
        LightItem item = go.AddComponent<LightItem>();
        item.originalScale         = go.transform.localScale;
        item.attachedToFurniture   = true;
        item.surface               = LightItem.SurfaceType.Furniture;
        item.instanceId            = System.Guid.NewGuid().ToString();
        item.furnitureLightEntry   = _pendingEntry;   // SaveManager reads this to identify the prefab

        _activeCard   = null;
        _pendingEntry = null;
        BuildModelList();
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    static void AddSelectionCollider(GameObject go)
    {
        var existing = go.GetComponent<Collider>();
        if (existing != null) Destroy(existing);
        Bounds b = new Bounds(); bool has = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        if (!has) return;
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = go.transform.InverseTransformPoint(b.center);
        box.size   = new Vector3(
            b.size.x / go.transform.lossyScale.x,
            b.size.y / go.transform.lossyScale.y,
            b.size.z / go.transform.lossyScale.z);
    }

    static void MakeTransparent(GameObject root, float alpha)
    {
        foreach (var rend in root.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = rend.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = new Material(mats[i]);
                m.SetFloat("_Mode", 3);
                m.SetInt("_SrcBlend",  (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend",  (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON");
                m.EnableKeyword("_ALPHABLEND_ON");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = 3000;
                Color c = m.color; c.a = alpha; m.color = c;
                mats[i] = m;
            }
            rend.materials = mats;
        }
    }
}