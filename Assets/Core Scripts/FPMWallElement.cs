// FPMWallElement.cs  v5.1
// FIX: RefreshHandleVisibility now disables hitArea.raycastTarget during draw / erase
//      tools so pointer-down events fall through to FPMLineDrawer (fixes snap-ring draw bug).
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

[RequireComponent(typeof(RectTransform))]
public class FPMWallElement : MonoBehaviour
{
    public float wallThickness = 12f;
    public float innerGap      = 5f;

    public Vector2 P1       { get; private set; }
    public Vector2 P2       { get; private set; }
    public string  WallType { get; private set; } = "wall";
    public bool    RoomSelected { get; private set; }

    private FloorplanMakerManager _mgr;

    private Image      _edge1, _edge2, _fill;
    private GameObject _hitArea;
    private GameObject _moveHandle, _ep1Handle, _ep2Handle;

    private Color _base, _hover, _roomSel;
    private bool  _hovered;

    public void Init(Vector2 p1, Vector2 p2, string wallType, FloorplanMakerManager mgr)
    {
        _mgr     = mgr;
        WallType = wallType;
        _base    = wallType switch
        {
            "door"   => FloorplanMakerManager.ColDoor,
            "window" => FloorplanMakerManager.ColWindow,
            _        => FloorplanMakerManager.ColWall
        };
        _hover   = new Color(_base.r, _base.g, _base.b, 1f);
        _roomSel = new Color(1f, 0.85f, 0.10f, 1f);
        BuildVisuals();
        SetEndpoints(p1, p2);
    }

    public void SetEndpoints(Vector2 p1, Vector2 p2) { P1 = p1; P2 = p2; Refresh(); }
    public void SetRoomSelected(bool on)  { RoomSelected = on;  ApplyColors(); }

    // ── FIX: hitArea raycast is ONLY on when the tool actually uses wall clicks ──
    public void RefreshHandleVisibility()
    {
        if (!_mgr) return;
        FPMTool t = _mgr.CurrentTool;

        // Tools that need the wall's hit-area to receive pointer events:
        //   Select  → shows info panel
        //   Break   → splits wall at click point
        //   DrawRoom→ toggles room-wall selection
        // Everything else (draw, erase, move, resize) must NOT consume the click
        // so that FPMLineDrawer (background) can receive OnPointerDown.
        bool hitAreaNeedsRaycast = t == FPMTool.Select  ||
                                   t == FPMTool.Break   ||
                                   t == FPMTool.DrawRoom;

        if (_hitArea)
        {
            var img = _hitArea.GetComponent<Image>();
            if (img) img.raycastTarget = hitAreaNeedsRaycast;
        }

        if (_moveHandle) _moveHandle.SetActive(t == FPMTool.Move);
        if (_ep1Handle)  _ep1Handle .SetActive(t == FPMTool.Resize);
        if (_ep2Handle)  _ep2Handle .SetActive(t == FPMTool.Resize);
    }

    void BuildVisuals()
    {
        _edge1 = MakeLine("Edge1");
        _edge2 = MakeLine("Edge2");
        _fill  = MakeLine("Fill");

        // Transparent hit area — receives pointer events only when hitAreaNeedsRaycast
        _hitArea = new GameObject("HitArea");
        _hitArea.transform.SetParent(transform, false);
        var haImg = _hitArea.AddComponent<Image>();
        haImg.color = Color.clear;
        haImg.raycastTarget = true; // will be overridden by RefreshHandleVisibility
        var ev = _hitArea.AddComponent<EventTrigger>();
        AddEvt(ev, EventTriggerType.PointerClick, OnHitClick);
        AddEvt(ev, EventTriggerType.PointerEnter, _ => { _hovered = true;  ApplyColors(); });
        AddEvt(ev, EventTriggerType.PointerExit,  _ => { _hovered = false; ApplyColors(); });

        _moveHandle = MakeHandle("MoveHandle", 18f, _base);
        AddDrag(_moveHandle, OnMoveDrag);
        _ep1Handle  = MakeHandle("EP1", 12f, Color.white);
        _ep2Handle  = MakeHandle("EP2", 12f, Color.white);
        AddDrag(_ep1Handle, d => OnResizeDrag(d, true));
        AddDrag(_ep2Handle, d => OnResizeDrag(d, false));
        ApplyColors();
    }

    void Refresh()
    {
        if (_edge1 == null) return;
        float   len  = Vector2.Distance(P1, P2);
        float   ang  = Mathf.Atan2(P2.y - P1.y, P2.x - P1.x) * Mathf.Rad2Deg;
        Vector2 dir  = len > 0.001f ? (P2 - P1) / len : Vector2.right;
        Vector2 perp = new Vector2(-dir.y, dir.x);
        Vector2 mid  = (P1 + P2) * 0.5f;

        transform.localPosition = new Vector3(mid.x, mid.y, 0);

        float edgeThick  = wallThickness * 0.5f - innerGap * 0.5f;
        float halfOffset = (innerGap + edgeThick) * 0.5f;
        Vector2 origin   = -dir * (len * 0.5f);

        SetLine(_edge1, origin + perp * halfOffset, len, ang, edgeThick);
        SetLine(_edge2, origin - perp * halfOffset, len, ang, edgeThick);
        SetLine(_fill,  origin,                     len, ang, innerGap);

        var haRT = _hitArea.GetComponent<RectTransform>();
        haRT.localPosition    = Vector3.zero;
        haRT.sizeDelta        = new Vector2(len + 10f, 28f);
        haRT.localEulerAngles = new Vector3(0, 0, ang);

        SetLP(_moveHandle, Vector3.zero);
        float inset = Mathf.Min(10f, len * 0.5f - 2f);
        SetLP(_ep1Handle, new Vector3(-dir.x * (len * 0.5f - inset), -dir.y * (len * 0.5f - inset), 0));
        SetLP(_ep2Handle, new Vector3( dir.x * (len * 0.5f - inset),  dir.y * (len * 0.5f - inset), 0));

        RefreshHandleVisibility();
    }

    void SetLine(Image img, Vector2 pos, float len, float ang, float h)
    {
        var rt = img.GetComponent<RectTransform>();
        rt.pivot            = new Vector2(0f, 0.5f);
        rt.localPosition    = new Vector3(pos.x, pos.y, 0);
        rt.sizeDelta        = new Vector2(len, h);
        rt.localEulerAngles = new Vector3(0, 0, ang);
    }

    void SetLP(GameObject go, Vector3 lp)
    {
        if (go) go.GetComponent<RectTransform>().localPosition = lp;
    }

    void OnHitClick(BaseEventData data)
    {
        if (!_mgr) return;
        switch (_mgr.CurrentTool)
        {
            case FPMTool.Select:   _mgr.ShowWallInfo(this); break;
            case FPMTool.Break:    BreakAtClick((PointerEventData)data); break;
            case FPMTool.DrawRoom: _mgr.OnWallClickedForRoom(this); break;
        }
    }

    void BreakAtClick(PointerEventData ped)
    {
        if (_mgr.lineContainer == null) return;
        float len = Vector2.Distance(P1, P2);
        if (len < 20f) return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _mgr.lineContainer, ped.position, ped.pressEventCamera, out Vector2 clickLocal);
        float t = Mathf.Clamp(Vector2.Dot(clickLocal - P1, (P2-P1).normalized) / len, 0.05f, 0.95f);
        Vector2 bp = Vector2.Lerp(P1, P2, t);
        Vector2 p1 = P1, p2 = P2; string type = WallType;
        _mgr.RemoveWall(this);
        Spawn(p1, bp, type); Spawn(bp, p2, type);
    }

    void Spawn(Vector2 a, Vector2 b, string type)
    {
        var go = new GameObject("FPMWall_" + type);
        go.transform.SetParent(_mgr.lineContainer, false);
        var w = go.AddComponent<FPMWallElement>();
        w.Init(a, b, type, _mgr); _mgr.RegisterWall(w);
    }

    void OnMoveDrag(BaseEventData data)
    {
        if (_mgr.CurrentTool != FPMTool.Move) return;
        Vector2 d = LocalDelta((PointerEventData)data);
        P1 += d; P2 += d; Refresh();
    }

    void OnResizeDrag(BaseEventData data, bool isP1)
    {
        if (_mgr.CurrentTool != FPMTool.Resize) return;
        Vector2 d = LocalDelta((PointerEventData)data);
        if (isP1) P1 += d; else P2 += d; Refresh();
    }

    Vector2 LocalDelta(PointerEventData ped)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _mgr.lineContainer, ped.position - ped.delta, ped.pressEventCamera, out Vector2 prev);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _mgr.lineContainer, ped.position, ped.pressEventCamera, out Vector2 curr);
        return curr - prev;
    }

    void ApplyColors()
    {
        Color c = RoomSelected ? _roomSel : _hovered ? _hover : _base;
        if (_edge1) _edge1.color = c;
        if (_edge2) _edge2.color = c;
        if (_fill)  _fill .color = new Color(c.r, c.g, c.b, 0.15f);
        if (_moveHandle) _moveHandle.GetComponent<Image>().color = c;
    }

    Image MakeLine(string n)
    {
        var go = new GameObject(n); go.transform.SetParent(transform, false);
        go.AddComponent<RectTransform>();
        var img = go.AddComponent<Image>(); img.raycastTarget = false; return img;
    }

    GameObject MakeHandle(string n, float size, Color color)
    {
        var go = new GameObject(n); go.transform.SetParent(transform, false);
        var rt = go.AddComponent<RectTransform>();
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.one * size;
        var img = go.AddComponent<Image>();
        img.sprite = CircleSprite(32); img.color = color; img.raycastTarget = true;
        go.AddComponent<EventTrigger>(); return go;
    }

    void AddEvt(EventTrigger ev, EventTriggerType type, System.Action<BaseEventData> cb)
    { var e = new EventTrigger.Entry { eventID = type }; e.callback.AddListener(d => cb(d)); ev.triggers.Add(e); }

    void AddDrag(GameObject go, System.Action<BaseEventData> cb)
    {
        var ev = go.GetComponent<EventTrigger>() ?? go.AddComponent<EventTrigger>();
        var e  = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
        e.callback.AddListener(d => cb(d)); ev.triggers.Add(e);
    }

    Sprite CircleSprite(int s)
    {
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false); float c = s/2f;
        for (int y=0;y<s;y++) for (int x=0;x<s;x++)
        { float dx=x-c+.5f,dy=y-c+.5f; tex.SetPixel(x,y,dx*dx+dy*dy<=c*c?Color.white:Color.clear); }
        tex.Apply(); return Sprite.Create(tex,new Rect(0,0,s,s),new Vector2(.5f,.5f));
    }
}