using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections;

[RequireComponent(typeof(RectTransform))]
public class EditableLine : MonoBehaviour
{
    public Vector2 P1       { get; private set; }
    public Vector2 P2       { get; private set; }
    public string  LineType { get; private set; }
    public bool    Selected { get; private set; }

    private Color            lineColor;
    private SceneFlowManager manager;

    private RectTransform lineRT;
    private Image         lineImg;
    private GameObject    moveHandle;
    private GameObject    ep1;           // endpoint circle P1 (inset)
    private GameObject    ep2;           // endpoint circle P2 (inset)
    private GameObject    breakHitArea;
    private GameObject    selectHitArea;
    private GameObject    roomHitArea;   // ← room-select click target
    private GameObject    segHighlightBar; // bright bar drawn over the selected sub-segment

    // Break mode — permanent circles shown when line is clicked
    private GameObject    breakDot1;
    private GameObject    breakDot2;
    private bool          breakDotsVisible = false;

    // How far inward from the actual endpoint the circle sits (px)
    private const float EP_INSET = 8f;
    // Circle size — small enough to not overlap on short lines
    private const float EP_SIZE  = 11f;

    static readonly Color SelectedTint = new Color(1f, 0.85f, 0f);

    // ─────────────────────────────────────────────────────────────────
    public void Init(Vector2 p1, Vector2 p2, Color col, string type, SceneFlowManager mgr)
    {
        P1 = p1; P2 = p2; lineColor = col; LineType = type; manager = mgr;
        Build();
        UpdateVisuals();
        RefreshHandles();
    }

    public void SetEndpoints(Vector2 p1, Vector2 p2)
    {
        P1 = p1; P2 = p2;
        UpdateVisuals();
    }

    public void SetSelected(bool on)
    {
        Selected = on;
        if (lineImg) lineImg.color = on ? SelectedTint : lineColor;
    }

    // ─────────────────────────────────────────────────────────────────
    void Build()
    {
        // Line bar
        var barGO = new GameObject("Bar");
        barGO.transform.SetParent(transform, false);
        lineRT  = barGO.AddComponent<RectTransform>();
        lineImg = barGO.AddComponent<Image>();
        lineImg.color         = lineColor;
        lineImg.raycastTarget = false;

        // Wide hit areas
        breakHitArea  = MakeHitRect("BreakHit",  28f, OnLineClick);
        selectHitArea = MakeHitRect("SelectHit", 28f, OnSelectClick);
        roomHitArea   = MakeHitRect("RoomHit",   28f, OnRoomClick);

        // Move handle — filled circle at midpoint
        moveHandle = MakeCircle("Move", 16f, lineColor, lineColor);
        AddDrag(moveHandle, OnMoveDrag);

        // Resize endpoint circles — white ring + color dot, inset from ends
        ep1 = MakeCircle("EP1", EP_SIZE, Color.white, lineColor);
        ep2 = MakeCircle("EP2", EP_SIZE, Color.white, lineColor);
        AddDrag(ep1, d => OnResizeDrag(d, true));
        AddDrag(ep2, d => OnResizeDrag(d, false));
        AddPointerUp(ep1, _ => ResetDragState());
        AddPointerUp(ep2, _ => ResetDragState());

        // Break mode permanent dots (hidden by default, same color as line)
        breakDot1 = MakeCircle("BD1", EP_SIZE, lineColor, Color.white);
        breakDot2 = MakeCircle("BD2", EP_SIZE, lineColor, Color.white);
        breakDot1.SetActive(false);
        breakDot2.SetActive(false);

        // Sub-segment highlight bar — shown in RoomSelect mode over the clicked portion only
        segHighlightBar = new GameObject("SegHighlight");
        segHighlightBar.transform.SetParent(transform, false);
        var shRT  = segHighlightBar.AddComponent<RectTransform>();
        shRT.sizeDelta = Vector2.zero;
        var shImg = segHighlightBar.AddComponent<Image>();
        shImg.color         = new Color(1f, 0.92f, 0.15f, 1f);
        shImg.raycastTarget = false;
        segHighlightBar.SetActive(false);
    }

    // ─────────────────────────────────────────────────────────────────
    void UpdateVisuals()
    {
        Vector2 mid = (P1 + P2) * 0.5f;
        float   len = Vector2.Distance(P1, P2);
        float   ang = Mathf.Atan2(P2.y - P1.y, P2.x - P1.x) * Mathf.Rad2Deg;

        GetComponent<RectTransform>().anchoredPosition = mid;

        SetBarTRS(lineRT,   len, 5f,  ang);
        SetBarTRS(breakHitArea ?.GetComponent<RectTransform>(), len, 28f, ang);
        SetBarTRS(selectHitArea?.GetComponent<RectTransform>(), len, 28f, ang);
        SetBarTRS(roomHitArea  ?.GetComponent<RectTransform>(), len, 28f, ang); // ← was missing

        // Move handle at centre
        Place(moveHandle, Vector2.zero);

        // Endpoint circles — inset along the line direction
        Vector2 dir    = (P2 - P1).normalized;
        Vector2 inset1 = (P1 - mid) + dir *  EP_INSET;
        Vector2 inset2 = (P2 - mid) - dir *  EP_INSET;
        // Clamp so they don't cross centre on very short lines
        float   half   = (len * 0.5f - EP_INSET);
        if (half < 0) { inset1 = Vector2.zero; inset2 = Vector2.zero; }

        Place(ep1, inset1);
        Place(ep2, inset2);
        Place(breakDot1, inset1);
        Place(breakDot2, inset2);
    }

    void SetBarTRS(RectTransform rt, float w, float h, float ang)
    {
        if (!rt) return;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta        = new Vector2(w, h);
        rt.localEulerAngles = new Vector3(0, 0, ang);
    }

    void Place(GameObject g, Vector2 local)
    {
        if (g) g.GetComponent<RectTransform>().anchoredPosition = local;
    }

    // ─────────────────────────────────────────────────────────────────
    public void RefreshHandles()
    {
        if (manager == null) return;
        var t = manager.CurrentTool;
        SetGO(moveHandle,    t == EditTool.Move);
        SetGO(ep1,           t == EditTool.Resize);
        SetGO(ep2,           t == EditTool.Resize);
        SetGO(breakHitArea,  t == EditTool.Break);
        SetGO(selectHitArea, t == EditTool.Delete);
        SetGO(roomHitArea,   t == EditTool.RoomSelect);

        // Bring resize handles to front so they are not blocked by adjacent lines
        if (t == EditTool.Resize)
        {
            if (ep1) ep1.transform.SetAsLastSibling();
            if (ep2) ep2.transform.SetAsLastSibling();
        }

        // Hide break dots when leaving break tool
        if (t != EditTool.Break)
        {
            breakDotsVisible = false;
            SetGO(breakDot1, false);
            SetGO(breakDot2, false);
        }
    }

    void SetGO(GameObject g, bool v) { if (g) g.SetActive(v); }

    // ─────────────────────────────────────────────────────────────────
    //  Move
    void OnMoveDrag(BaseEventData data)
    {
        if (manager.CurrentTool != EditTool.Move) return;
        var d = ((PointerEventData)data).delta;
        P1 += d; P2 += d;
        UpdateVisuals();
    }

    //  Resize
    // Track drag start positions to detect when user is leaving vs arriving
    private Vector2 dragStartP1, dragStartP2;
    private bool    dragStarted1, dragStarted2;
    private const float DRAG_UNLOCK_DIST = 18f; // must move this far before snap activates

    void OnResizeDrag(BaseEventData data, bool isP1)
    {
        if (manager.CurrentTool != EditTool.Resize) return;
        var ped = (PointerEventData)data;

        // Record where drag started (first frame delta comes from PointerDown)
        if (isP1 && !dragStarted1) { dragStartP1 = P1; dragStarted1 = true; }
        if (!isP1 && !dragStarted2) { dragStartP2 = P2; dragStarted2 = true; }

        var d = ped.delta;
        if (isP1) P1 += d; else P2 += d;
        UpdateVisuals();

        // Only snap if endpoint has moved far enough from its start (not leaving)
        float moved = isP1
            ? Vector2.Distance(P1, dragStartP1)
            : Vector2.Distance(P2, dragStartP2);

        if (moved > DRAG_UNLOCK_DIST)
            SnapToNearby(isP1);
    }

    // Reset drag tracking when tool changes or pointer released
    public void ResetDragState()
    {
        dragStarted1 = false;
        dragStarted2 = false;
    }

    void SnapToNearby(bool isP1)
    {
        Vector2 pt = isP1 ? P1 : P2;
        foreach (Transform sib in transform.parent)
        {
            if (sib == transform) continue;
            var el = sib.GetComponent<EditableLine>();
            if (!el) continue;
            if (Vector2.Distance(pt, el.P1) < 12f) { if (isP1) P1=el.P1; else P2=el.P1; UpdateVisuals(); return; }
            if (Vector2.Distance(pt, el.P2) < 12f) { if (isP1) P1=el.P2; else P2=el.P2; UpdateVisuals(); return; }
        }
    }

    //  Break — first click shows both endpoint dots + break point preview
    //          second click actually splits
    void OnLineClick(BaseEventData data)
    {
        if (manager.CurrentTool != EditTool.Break) return;
        var ped = (PointerEventData)data;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            GetComponent<RectTransform>(), ped.position, ped.pressEventCamera, out Vector2 local);

        float len = Vector2.Distance(P1, P2);
        if (len < 1f) return;

        float   t  = Mathf.Clamp01((Vector2.Dot(local, (P2-P1).normalized) + len*0.5f) / len);
        Vector2 bp = Vector2.Lerp(P1, P2, t);

        if (!breakDotsVisible)
        {
            // First click — show both endpoint dots AND a third dot at click point
            breakDotsVisible = true;
            SetGO(breakDot1, true);
            SetGO(breakDot2, true);

            // Spawn a temporary orange marker at the break point
            SpawnBreakMarker(bp);
            return;
        }

        // Second click — break at new click position
        breakDotsVisible = false;
        SetGO(breakDot1, false);
        SetGO(breakDot2, false);
        manager.BreakLine(this, bp);
    }

    void SpawnBreakMarker(Vector2 localPos)
    {
        var go  = new GameObject("BreakMarker");
        go.transform.SetParent(transform, false);
        var rt  = go.AddComponent<RectTransform>();
        rt.sizeDelta        = new Vector2(EP_SIZE * 1.4f, EP_SIZE * 1.4f);
        rt.anchoredPosition = localPos - (P1 + P2) * 0.5f + (P1 + P2) * 0.5f;
        // localPos is relative to line centre already
        rt.anchoredPosition = localPos;

        var img = go.AddComponent<Image>();
        img.sprite        = CircleSprite(32);
        img.color         = new Color(1f, 0.45f, 0f, 1f); // orange
        img.raycastTarget = false;

        // Remove when break dots hide
        StartCoroutine(DestroyWhenBreakEnds(go));
    }

    System.Collections.IEnumerator DestroyWhenBreakEnds(GameObject go)
    {
        while (breakDotsVisible) yield return null;
        if (go) Destroy(go);
    }

    //  Delete select
    void OnSelectClick(BaseEventData data)
    {
        if (manager.CurrentTool != EditTool.Delete) return;
        manager.SelectLine(this);
    }

    //  Room select — forwards to RoomDefiner with the click position in
    //  lineContainer (parent) local space so RoomDefiner can trim the segment.
    void OnRoomClick(BaseEventData data)
    {
        if (manager.CurrentTool != EditTool.RoomSelect) return;
        var ped = (PointerEventData)data;

        // Convert screen point → lineContainer local space (same coordinate
        // system that P1 / P2 live in — origin at container centre).
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            transform.parent as RectTransform,
            ped.position, ped.pressEventCamera,
            out Vector2 clickPt);

        manager.GetRoomDefiner()?.OnLineClicked(this, clickPt);
    }

    /// <summary>
    /// Tints this line green while it is part of the room being traced.
    /// Called by RoomDefiner; reversed when the loop resets.
    /// </summary>
    public void SetRoomHighlight(bool on)
    {
        if (lineImg) lineImg.color = on ? new Color(1f, 0.92f, 0.15f) : lineColor;
        // Always hide the sub-segment bar when reverting to a plain state
        if (segHighlightBar) segHighlightBar.SetActive(false);
    }

    /// <summary>
    /// Highlights only the sub-segment [segP1, segP2] of this line that was
    /// actually selected for room tracing. The rest of the line is dimmed so
    /// the user can see which portion will be used for the room boundary.
    /// segP1 / segP2 must be in the lineContainer's local coordinate space
    /// (the same space that P1 / P2 live in).
    /// </summary>
    public void SetRoomHighlight(bool on, Vector2 segP1, Vector2 segP2)
    {
        if (!on) { SetRoomHighlight(false); return; }

        // Dim the full line so the bright segment bar stands out
        if (lineImg)
            lineImg.color = new Color(lineColor.r * 0.45f + 0.35f,
                                      lineColor.g * 0.45f + 0.35f,
                                      lineColor.b * 0.25f,
                                      0.55f);

        if (!segHighlightBar) return;

        // The line's RectTransform pivot sits at the midpoint of P1..P2.
        // All local positions on this transform are therefore relative to that mid.
        Vector2 lineMid = (P1 + P2) * 0.5f;
        Vector2 segMid  = (segP1 + segP2) * 0.5f;
        float   len     = Vector2.Distance(segP1, segP2);
        float   ang     = Mathf.Atan2(P2.y - P1.y, P2.x - P1.x) * Mathf.Rad2Deg;

        var rt = segHighlightBar.GetComponent<RectTransform>();
        rt.anchoredPosition = segMid - lineMid;   // offset from line pivot
        rt.sizeDelta        = new Vector2(len, 7f);
        rt.localEulerAngles = new Vector3(0f, 0f, ang);

        segHighlightBar.SetActive(true);
    }

    // ─────────────────────────────────────────────────────────────────
    //  Circle factory — outer ring color + inner dot color
    // ─────────────────────────────────────────────────────────────────
    GameObject MakeCircle(string name, float size, Color ring, Color dot)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(size, size);

        var outer = go.AddComponent<Image>();
        outer.sprite = CircleSprite(48);
        outer.color  = ring;

        var dotGO = new GameObject("Dot");
        dotGO.transform.SetParent(go.transform, false);
        var drt = dotGO.AddComponent<RectTransform>();
        drt.sizeDelta        = new Vector2(size * 0.4f, size * 0.4f);
        drt.anchoredPosition = Vector2.zero;
        var dImg = dotGO.AddComponent<Image>();
        dImg.sprite       = CircleSprite(24);
        dImg.color        = dot;
        dImg.raycastTarget = false;

        go.AddComponent<EventTrigger>();
        return go;
    }

    // ─────────────────────────────────────────────────────────────────
    GameObject MakeHitRect(string name, float h, System.Action<BaseEventData> cb)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<RectTransform>().sizeDelta = new Vector2(100f, h);
        var img = go.AddComponent<Image>();
        img.color = new Color(0,0,0,0);
        var ev = go.AddComponent<EventTrigger>();
        var e  = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        e.callback.AddListener(d => cb(d));
        ev.triggers.Add(e);
        return go;
    }

    void AddDrag(GameObject go, System.Action<BaseEventData> cb)
    {
        var ev = go.GetComponent<EventTrigger>() ?? go.AddComponent<EventTrigger>();
        var e  = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
        e.callback.AddListener(d => cb(d));
        ev.triggers.Add(e);
    }

    void AddPointerUp(GameObject go, System.Action<BaseEventData> cb)
    {
        var ev = go.GetComponent<EventTrigger>() ?? go.AddComponent<EventTrigger>();
        var e  = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        e.callback.AddListener(d => cb(d));
        ev.triggers.Add(e);
    }

    Sprite CircleSprite(int r)
    {
        var tex = new Texture2D(r, r, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        float c = r / 2f;
        for (int y=0; y<r; y++)
            for (int x=0; x<r; x++)
            { float dx=x-c+.5f,dy=y-c+.5f; tex.SetPixel(x,y, dx*dx+dy*dy<=c*c ? Color.white : Color.clear); }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0,0,r,r), new Vector2(.5f,.5f));
    }
}