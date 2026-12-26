// FPMLineDrawer.cs  v2.1
// ─────────────────────────────────────────────────────────────────────────────
// FIX 1: EraseAtPoint now SPLITS the wall around the erase circle (keeping the
//         parts outside the circle) — matching LineDrawer.cs behaviour.
//         Uses FPMSplitEraseCommand for full undo/redo support.
//
// FIX 2: Double-click on the canvas is swallowed so a ZoomPanController that
//         listens to IPointerDownHandler cannot zoom on a quick second tap.
//
// NOTE:  The green snap-ring draw fix lives in FPMWallElement.RefreshHandleVisibility
//        (hitArea.raycastTarget = false during draw tools) not here.
// ─────────────────────────────────────────────────────────────────────────────

using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using System.Collections.Generic;

[RequireComponent(typeof(RectTransform))]
public class FPMLineDrawer : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    [Header("References")]
    public FloorplanMakerManager manager;
    public RectTransform         lineContainer;

    [Header("Snap")]
    public float snapRadius  = 15f;

    [Header("Erase")]
    public float eraseRadius = 28f;

    [Header("Measurement Tooltip (optional)")]
    public TextMeshProUGUI lengthTooltip;

    // ── Runtime state ─────────────────────────────────────────────────────────
    private bool           _drawing;
    private Vector2        _drawStart;
    private FPMWallElement _preview;

    // ── Cursor visuals ────────────────────────────────────────────────────────
    private GameObject _snapRing;
    private GameObject _eraseRing;

    // ── Double-click guard (FIX 2) ────────────────────────────────────────────
    // Swallowing the second click of a double-tap prevents ZoomPanController
    // from acting on a quick second pointer-down during drawing.
    private float _lastPointerDownTime = -10f;
    private const float DOUBLE_CLICK_WINDOW = 0.30f;

    // ─────────────────────────────────────────────────────────────────────────
    void Start()
    {
        var img = GetComponent<Image>();
        if (!img) img = gameObject.AddComponent<Image>();
        img.color = Color.clear;
        img.raycastTarget = true;

        BuildSnapRing();
        BuildEraseRing();

        if (lengthTooltip) lengthTooltip.gameObject.SetActive(false);
    }

    // ─────────────────────────────────────────────────────────────────────────
    void Update()
    {
        if (!manager) return;
        FPMTool tool = manager.CurrentTool;

        bool isErase = tool == FPMTool.Erase;

        // ── Erase ring follows mouse ──────────────────────────────────────────
        if (_eraseRing) _eraseRing.SetActive(isErase);
        if (isErase)
        {
            Vector2 local = MouseToLocal();
            _eraseRing.GetComponent<RectTransform>().localPosition = new Vector3(local.x, local.y, 0);
            if (Input.GetMouseButton(0)) EraseAtPoint(local);
        }

        // ── Snap ring: show near any endpoint when NOT erasing ────────────────
        if (!isErase)
        {
            Vector2 local = MouseToLocal();
            bool hit = TrySnapAny(local, out Vector2 snapped);
            if (_snapRing)
            {
                _snapRing.SetActive(hit);
                if (hit) _snapRing.GetComponent<RectTransform>().localPosition = new Vector3(snapped.x, snapped.y, 0);
            }
        }
        else if (_snapRing) _snapRing.SetActive(false);

        // ── Length tooltip while drawing ──────────────────────────────────────
        if (_drawing && lengthTooltip)
        {
            lengthTooltip.gameObject.SetActive(true);
            Vector2 ml = MouseToLocal();
            lengthTooltip.rectTransform.localPosition = new Vector3(ml.x, ml.y + 30f, 0);
            float dist = Vector2.Distance(_drawStart, ml);
            lengthTooltip.text = manager ? manager.FormatLength(dist) : $"{dist:0}px";
        }
        else if (lengthTooltip) lengthTooltip.gameObject.SetActive(false);
    }

    // ── Pointer Down: begin drawing ───────────────────────────────────────────
    public void OnPointerDown(PointerEventData ped)
    {
        if (!manager) return;
        FPMTool tool = manager.CurrentTool;

        // ── FIX 2: swallow double-clicks so zoom controller can't act on them ─
        float now = Time.unscaledTime;
        bool isDoubleClick = (now - _lastPointerDownTime) < DOUBLE_CLICK_WINDOW;
        _lastPointerDownTime = now;

        if (isDoubleClick && IsDrawTool(tool))
        {
            // Discard the tiny line from the first click (already handled in OnPointerUp)
            // and eat this second event so the zoom controller never sees it.
            ped.Use();
            return;
        }

        if (tool == FPMTool.Select)
        {
            manager.HideWallInfo();
            return;
        }

        if (!IsDrawTool(tool)) return;

        ToLocal(ped, out _drawStart);
        if (TrySnap(_drawStart, out Vector2 s)) _drawStart = s;

        _drawing = true;
        string type = ToolToType(tool);

        var go = new GameObject("FPM_Preview");
        go.transform.SetParent(lineContainer, false);
        _preview = go.AddComponent<FPMWallElement>();
        _preview.Init(_drawStart, _drawStart, type, manager);
    }

    // ── Drag: update preview ──────────────────────────────────────────────────
    public void OnDrag(PointerEventData ped)
    {
        if (!_drawing || _preview == null) return;
        ToLocal(ped, out Vector2 cur);

        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
        {
            Vector2 d = cur - _drawStart;
            cur = Mathf.Abs(d.x) >= Mathf.Abs(d.y)
                ? new Vector2(cur.x, _drawStart.y)
                : new Vector2(_drawStart.x, cur.y);
        }

        _preview.SetEndpoints(_drawStart, cur);
    }

    // ── Pointer Up: finalise or discard ──────────────────────────────────────
    public void OnPointerUp(PointerEventData ped)
    {
        if (!_drawing || _preview == null) return;
        _drawing = false;

        ToLocal(ped, out Vector2 end);

        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
        {
            Vector2 d = end - _drawStart;
            end = Mathf.Abs(d.x) >= Mathf.Abs(d.y)
                ? new Vector2(end.x, _drawStart.y)
                : new Vector2(_drawStart.x, end.y);
        }

        if (TrySnap(end, out Vector2 snapped)) end = snapped;

        float len = Vector2.Distance(_drawStart, end);
        if (len < 10f)
        {
            Destroy(_preview.gameObject);
        }
        else
        {
            _preview.SetEndpoints(_drawStart, end);
            manager.RegisterWall(_preview);
            manager.PushCommand(
                new FPMDrawWallCommand(manager, _preview, _drawStart, end, _preview.WallType));
        }

        _preview = null;
    }

    // ── FIX 1: Split-erase (mirrors LineDrawer.EraseAtPoint) ─────────────────
    // Instead of destroying the whole wall, it removes only the portion of each
    // wall that falls inside the erase circle and keeps the surviving pieces.
    void EraseAtPoint(Vector2 pt)
    {
        var toProcess = new List<FPMWallElement>();
        foreach (var wall in manager.GetAllWalls())
        {
            if (wall == null) continue;
            if (PointToSegmentDist(pt, wall.P1, wall.P2) < eraseRadius)
                toProcess.Add(wall);
        }

        foreach (var wall in toProcess)
        {
            Vector2 ab  = wall.P2 - wall.P1;
            float   len = ab.magnitude;

            if (len < 1f)
            {
                // Degenerate wall — just delete entirely
                manager.PushCommand(new FPMEraseWallCommand(manager, wall));
                continue;
            }

            // t = closest point on the segment to the erase-circle centre (0..1)
            float t       = Mathf.Clamp01(Vector2.Dot(pt - wall.P1, ab) / (len * len));
            // halfArc = how much of the segment's t-range falls inside the circle radius
            float halfArc = eraseRadius / len;
            float tStart  = Mathf.Clamp01(t - halfArc);
            float tEnd    = Mathf.Clamp01(t + halfArc);

            bool keepLeft  = tStart > 0.05f;   // segment from P1 → erase entry
            bool keepRight = tEnd   < 0.95f;   // segment from erase exit → P2

            var segs = new List<(Vector2, Vector2)>();
            if (keepLeft)  segs.Add((wall.P1, Vector2.Lerp(wall.P1, wall.P2, tStart)));
            if (keepRight) segs.Add((Vector2.Lerp(wall.P1, wall.P2, tEnd), wall.P2));

            // FPMSplitEraseCommand removes the original and spawns the survivors;
            // fully undo/redo-able.
            manager.PushCommand(new FPMSplitEraseCommand(manager, wall, segs));
        }
    }

    // ── Snap helpers ─────────────────────────────────────────────────────────
    bool TrySnapAny(Vector2 raw, out Vector2 snapped)
    {
        float best = snapRadius;
        snapped = raw;
        bool found = false;

        foreach (var wall in manager.GetAllWalls())
        {
            if (wall == null || wall == _preview) continue;
            float d1 = Vector2.Distance(raw, wall.P1);
            float d2 = Vector2.Distance(raw, wall.P2);
            if (d1 < best) { best = d1; snapped = wall.P1; found = true; }
            if (d2 < best) { best = d2; snapped = wall.P2; found = true; }
        }
        return found;
    }

    bool TrySnap(Vector2 raw, out Vector2 snapped) => TrySnapAny(raw, out snapped);

    // ── Cursor builders ───────────────────────────────────────────────────────
    void BuildSnapRing()
    {
        _snapRing = MakeRingGO("FPM_SnapRing", snapRadius * 2.5f, new Color(0.2f, 1f, 0.4f, 0.95f), 3);
        _snapRing.SetActive(false);
    }

    void BuildEraseRing()
    {
        _eraseRing = MakeRingGO("FPM_EraseRing", eraseRadius * 2f, new Color(1f, 0.3f, 0.3f, 0.85f), 4);
        _eraseRing.SetActive(false);
    }

    GameObject MakeRingGO(string goName, float size, Color color, int thickness)
    {
        var go = new GameObject(goName);
        go.transform.SetParent(lineContainer, false);
        var rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(size, size);
        var img = go.AddComponent<Image>();
        img.sprite = RingSprite(64, thickness);
        img.color  = color;
        img.raycastTarget = false;
        return go;
    }

    Sprite RingSprite(int r, int thick)
    {
        var tex = new Texture2D(r, r, TextureFormat.RGBA32, false);
        float c = r / 2f, outer = c, inner = c - thick;
        for (int y = 0; y < r; y++)
            for (int x = 0; x < r; x++)
            {
                float dx = x - c + .5f, dy = y - c + .5f, d = Mathf.Sqrt(dx*dx + dy*dy);
                tex.SetPixel(x, y, (d <= outer && d >= inner) ? Color.white : Color.clear);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, r, r), new Vector2(.5f, .5f));
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    void ToLocal(PointerEventData ped, out Vector2 local) =>
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            lineContainer, ped.position, ped.pressEventCamera, out local);

    Vector2 MouseToLocal()
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            lineContainer, Input.mousePosition, null, out Vector2 v);
        return v;
    }

    float PointToSegmentDist(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a, ap = p - a;
        float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
        return Vector2.Distance(p, a + t * ab);
    }

    bool   IsDrawTool(FPMTool t) => t == FPMTool.DrawWall || t == FPMTool.AddDoor || t == FPMTool.AddWindow;
    string ToolToType(FPMTool t) => t == FPMTool.AddDoor ? "door" : t == FPMTool.AddWindow ? "window" : "wall";
}