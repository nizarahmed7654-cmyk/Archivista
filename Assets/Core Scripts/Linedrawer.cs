using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;

/// <summary>
/// Attach to ZoomContent (same object as ZoomPanController).
/// Handles:
///   DrawWall / DrawWindow / DrawDoor — click-drag to draw a straight line (like Paint)
///   Erase — hold cursor/finger over any line to erase it
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class LineDrawer : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
                                        IDragHandler, IPointerMoveHandler
{
    [Header("References")]
    public SceneFlowManager manager;
    public RectTransform    lineContainer;   // same LineContainer used by SceneFlowManager

    [Header("Erase cursor circle")]
    public float eraseRadius = 28f;          // px radius of erase circle

    [Header("Snap Settings")]
    [Tooltip("Distance in canvas px within which a wall endpoint magnetically snaps.")]
    public float snapRadius = 15f;

    // Runtime draw state
    private bool          drawing      = false;
    private Vector2       drawStart;
    private EditableLine  previewLine;        // live preview while dragging
    private string        drawType;

    // Snap cursor visual (green ring shown when a snap target is near)
    private GameObject    snapCursor;
    private bool          snapActive = false;

    // Erase cursor visual
    private GameObject    eraseCursor;
    private bool          erasing = false;

    // Colors matching SceneFlowManager
    static readonly Color ColWall   = new Color(1f,   0.22f, 0.22f, 0.80f);
    static readonly Color ColWindow = new Color(0.22f, 0.55f, 1f,   0.80f);
    static readonly Color ColDoor   = new Color(0.22f, 0.85f, 0.22f,0.80f);

    // ─────────────────────────────────────────────────────────────────
    void Start()
    {
        BuildEraseCursor();
        BuildSnapCursor();
    }

    void Update()
    {
        var tool = manager ? manager.CurrentTool : EditTool.Move;

        // Show/hide erase cursor
        bool isErase = tool == EditTool.Erase;
        if (eraseCursor) eraseCursor.SetActive(isErase);

        if (isErase)
        {
            // Move cursor to mouse/touch position
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                lineContainer, Input.mousePosition, null, out local);
            if (eraseCursor)
                eraseCursor.GetComponent<RectTransform>().anchoredPosition = local;

            // Erase on hold (left mouse or any touch)
            if (Input.GetMouseButton(0))
                EraseAtPoint(local);
        }

        // Snap indicator — show green ring when cursor is near an endpoint while drawing
        if (IsDrawTool(tool) && !isErase)
        {
            Vector2 mouseLocal;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                lineContainer, Input.mousePosition, null, out mouseLocal);

            Vector2 snapped;
            bool    hit = TrySnapToEndpoint(mouseLocal, out snapped);

            if (snapCursor)
            {
                snapCursor.SetActive(hit);
                if (hit)
                    snapCursor.GetComponent<RectTransform>().anchoredPosition = snapped;
            }
        }
        else if (snapCursor)
        {
            snapCursor.SetActive(false);
        }
    }

    // ─────────────────────────────────────────────────────────────────
    //  Pointer events — drawing
    // ─────────────────────────────────────────────────────────────────
    public void OnPointerDown(PointerEventData ped)
    {
        var tool = manager ? manager.CurrentTool : EditTool.Move;
        if (!IsDrawTool(tool)) return;

        drawType = ToolToType(tool);
        drawing  = true;

        // Convert screen → lineContainer local
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            lineContainer, ped.position, ped.pressEventCamera, out drawStart);

        // ── Endpoint magnetic snap on draw start ──────────────────────
        Vector2 snappedStart;
        if (TrySnapToEndpoint(drawStart, out snappedStart))
            drawStart = snappedStart;

        // Create preview line
        var go = new GameObject("Preview_" + drawType);
        go.transform.SetParent(lineContainer, false);
        previewLine = go.AddComponent<EditableLine>();
        previewLine.Init(drawStart, drawStart, ColorFor(drawType), drawType, manager);
    }

    public void OnDrag(PointerEventData ped)
    {
        if (!drawing || previewLine == null) return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            lineContainer, ped.position, ped.pressEventCamera, out Vector2 cur);

        // ── Shift axis-lock (H or V) ──────────────────────────────────
        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
        {
            Vector2 delta = cur - drawStart;
            if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
                cur = new Vector2(cur.x, drawStart.y);  // lock horizontal
            else
                cur = new Vector2(drawStart.x, cur.y);  // lock vertical
        }

        previewLine.SetEndpoints(drawStart, cur);
    }

    public void OnPointerUp(PointerEventData ped)
    {
        if (!drawing || previewLine == null) return;
        drawing = false;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            lineContainer, ped.position, ped.pressEventCamera, out Vector2 end);

        // ── Shift axis-lock on release too ────────────────────────────
        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
        {
            Vector2 delta = end - drawStart;
            if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
                end = new Vector2(end.x, drawStart.y);
            else
                end = new Vector2(drawStart.x, end.y);
        }

        // ── Endpoint magnetic snap on draw end ────────────────────────
        Vector2 snappedEnd;
        if (TrySnapToEndpoint(end, out snappedEnd))
            end = snappedEnd;

        float len = Vector2.Distance(drawStart, end);
        if (len < 10f)
        {
            // Too short — discard
            Destroy(previewLine.gameObject);
        }
        else
        {
            // Finalise — register with SceneFlowManager
            previewLine.SetEndpoints(drawStart, end);
            manager.RegisterNewLine(previewLine);
        }
        previewLine = null;
    }

    public void OnPointerMove(PointerEventData ped)
    {
        // Erase on touch/stylus move
        var tool = manager ? manager.CurrentTool : EditTool.Move;
        if (tool != EditTool.Erase) return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            lineContainer, ped.position, ped.pressEventCamera, out Vector2 local);
        if (eraseCursor)
            eraseCursor.GetComponent<RectTransform>().anchoredPosition = local;
    }

    // ─────────────────────────────────────────────────────────────────
    //  Erase — splits the line at the touched region, keeps the untouched parts
    // ─────────────────────────────────────────────────────────────────
    void EraseAtPoint(Vector2 localPt)
    {
        var toProcess = new List<EditableLine>();
        foreach (Transform child in lineContainer)
        {
            var el = child.GetComponent<EditableLine>();
            if (!el) continue;
            if (DistPointToSegment(localPt, el.P1, el.P2) < eraseRadius)
                toProcess.Add(el);
        }

        foreach (var el in toProcess)
        {
            // Find the closest point on the segment to the erase circle centre
            Vector2 ab  = el.P2 - el.P1;
            float   len = ab.magnitude;
            if (len < 1f) { manager.RemoveLine(el); continue; }

            float t = Mathf.Clamp01(Vector2.Dot(localPt - el.P1, ab) / (len * len));
            Vector2 closest = el.P1 + t * ab;

            // Calculate how much of the line falls inside the erase circle
            // Find entry and exit t values along the segment
            float halfArc = eraseRadius / len;
            float tStart  = Mathf.Clamp01(t - halfArc);
            float tEnd    = Mathf.Clamp01(t + halfArc);

            Vector2 eraseStart = Vector2.Lerp(el.P1, el.P2, tStart);
            Vector2 eraseEnd   = Vector2.Lerp(el.P1, el.P2, tEnd);

            bool keepLeft  = tStart > 0.05f;  // segment from P1 to eraseStart
            bool keepRight = tEnd   < 0.95f;  // segment from eraseEnd to P2

            string type = el.LineType;
            manager.RemoveLine(el);

            // Spawn remaining left segment
            if (keepLeft)
                SpawnSegment(el.P1, eraseStart, type);

            // Spawn remaining right segment  
            if (keepRight)
                SpawnSegment(eraseEnd, el.P2, type);
        }
    }

    void SpawnSegment(Vector2 p1, Vector2 p2, string type)
    {
        if (Vector2.Distance(p1, p2) < 8f) return; // too short to keep
        var go = new GameObject("Line_" + type);
        go.transform.SetParent(lineContainer, false);
        var el = go.AddComponent<EditableLine>();

        Color col = ColorFor(type);
        el.Init(p1, p2, col, type, manager);
        manager.RegisterNewLine(el);
    }

    float DistPointToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a, ap = p - a;
        float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
        return Vector2.Distance(p, a + t * ab);
    }

    // ─────────────────────────────────────────────────────────────────
    //  Erase cursor visual — semi-transparent circle outline
    // ─────────────────────────────────────────────────────────────────
    void BuildEraseCursor()
    {
        eraseCursor = new GameObject("EraseCursor");
        eraseCursor.transform.SetParent(lineContainer, false);
        var rt = eraseCursor.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(eraseRadius * 2f, eraseRadius * 2f);

        var img = eraseCursor.AddComponent<Image>();
        img.sprite        = RingSprite(64, 4);
        img.color         = new Color(1f, 0.3f, 0.3f, 0.85f);
        img.raycastTarget = false;

        eraseCursor.SetActive(false);
    }

    // ── Snap indicator (green ring) ───────────────────────────────────────
    void BuildSnapCursor()
    {
        snapCursor = new GameObject("SnapCursor");
        snapCursor.transform.SetParent(lineContainer, false);
        var rt = snapCursor.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(snapRadius * 2.5f, snapRadius * 2.5f);

        var img = snapCursor.AddComponent<Image>();
        img.sprite        = RingSprite(64, 3);
        img.color         = new Color(0.2f, 1f, 0.4f, 0.95f); // bright green
        img.raycastTarget = false;

        snapCursor.SetActive(false);
    }

    /// <summary>
    /// Checks all wall endpoints in lineContainer. If <paramref name="raw"/> is
    /// within <see cref="snapRadius"/> of one, writes the snapped point to
    /// <paramref name="snapped"/> and returns true.
    /// </summary>
    bool TrySnapToEndpoint(Vector2 raw, out Vector2 snapped)
    {
        float   best    = snapRadius;
        snapped = raw;
        bool    found   = false;

        foreach (Transform child in lineContainer)
        {
            var el = child.GetComponent<EditableLine>();
            if (el == null || el == previewLine) continue;

            float d1 = Vector2.Distance(raw, el.P1);
            float d2 = Vector2.Distance(raw, el.P2);

            if (d1 < best) { best = d1; snapped = el.P1; found = true; }
            if (d2 < best) { best = d2; snapped = el.P2; found = true; }
        }
        return found;
    }

    Sprite RingSprite(int r, int thickness)
    {
        var tex = new Texture2D(r, r, TextureFormat.RGBA32, false);
        float c = r / 2f, outer = c, inner = c - thickness;
        for (int y=0;y<r;y++)
            for (int x=0;x<r;x++)
            {
                float dx=x-c+.5f, dy=y-c+.5f, d=Mathf.Sqrt(dx*dx+dy*dy);
                tex.SetPixel(x, y, (d<=outer && d>=inner) ? Color.white : Color.clear);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0,0,r,r), new Vector2(.5f,.5f));
    }

    // ─────────────────────────────────────────────────────────────────
    bool   IsDrawTool(EditTool t) => t==EditTool.DrawWall||t==EditTool.DrawWindow||t==EditTool.DrawDoor;
    string ToolToType(EditTool t) => t==EditTool.DrawWall?"wall":t==EditTool.DrawWindow?"window":"door";
    Color  ColorFor(string type)  => type=="wall"?ColWall:type=="window"?ColWindow:ColDoor;
}