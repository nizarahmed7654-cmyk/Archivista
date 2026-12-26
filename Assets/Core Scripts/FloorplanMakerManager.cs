// FloorplanMakerManager.cs  v3.1
// ─────────────────────────────────────────────────────────────────────────────
// CHANGES vs v3.0
//   • Delete with confirm: three new optional inspector refs (btnDeleteWall,
//     btnConfirmDeleteWall, btnCancelDeleteWall) wired to a two-step confirm
//     flow inside the wall info panel.  The "Erase" tool is now purely the
//     split-erase brush; the Delete button is the only way to remove a whole
//     wall with a safety confirmation.
//   • ResetView: now resets BOTH anchoredPosition AND localPosition so it
//     works regardless of whether a ZoomPanController tracks pan via
//     anchoredPosition or localPosition.  Also fires OnResetViewRequested so
//     ZoomPanController can reset its own internal pan/zoom state.
//
// INSPECTOR WIRING FOR DELETE CONFIRM:
//   In the WallInfoPanel, create three Buttons:
//     "Delete"         → assign to btnDeleteWall
//     "Yes, Delete"    → assign to btnConfirmDeleteWall  (hidden by default)
//     "Cancel"         → assign to btnCancelDeleteWall   (hidden by default)
//
// ZOOM-CONTROLLER INTEGRATION:
//   In your ZoomPanController.Start():
//       manager.OnResetViewRequested += ResetMyInternalState;
//   where ResetMyInternalState zeros out whatever _offset / _zoom field the
//   controller uses, so it does not fight with ResetView on the next frame.
// ─────────────────────────────────────────────────────────────────────────────

using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public enum FPMTool
{
    Select, Move, Resize, Break,
    DrawWall, AddDoor, AddWindow,
    Erase, DrawRoom
}

public class FloorplanMakerManager : MonoBehaviour
{
    // ── Navigation ────────────────────────────────────────────────────────────
    [Header("Navigation")]
    public SceneFlowManager sceneFlowManager;
    public Button           btnBack;
    public Button           btnBuild3D;

    // ── Drawing area ──────────────────────────────────────────────────────────
    [Header("Drawing Area")]
    public RectTransform lineContainer;
    public RectTransform roomFillContainer;
    public RectTransform zoomContent;

    // ── Toolbar buttons ───────────────────────────────────────────────────────
    [Header("Toolbar Buttons")]
    public Button btnSelect;
    public Button btnMove;
    public Button btnResize;
    public Button btnBreak;
    public Button btnDrawWall;
    public Button btnAddDoor;
    public Button btnAddWindow;
    public Button btnErase;
    public Button btnDrawRoom;

    // ── Wall Info Box ─────────────────────────────────────────────────────────
    [Header("Wall Info Box")]
    public RectTransform   wallInfoPanel;
    public TextMeshProUGUI wallInfoText;
    public RectTransform   wallInfoParent;

    // ── Delete confirmation (all inside / next to wallInfoPanel) ─────────────
    // Setup: add three Buttons to your WallInfoPanel.
    //   btnDeleteWall        → "Delete"      (visible by default when panel opens)
    //   btnConfirmDeleteWall → "Yes, Delete" (hidden until Delete is tapped)
    //   btnCancelDeleteWall  → "Cancel"      (hidden until Delete is tapped)
    [Header("Delete Confirmation (inside Wall Info Panel)")]
    public Button btnDeleteWall;
    public Button btnConfirmDeleteWall;
    public Button btnCancelDeleteWall;

    // ── Bottom bar ────────────────────────────────────────────────────────────
    [Header("Bottom Bar")]
    public Button btnUndo;
    public Button btnRedo;
    public Button btnGridToggle;
    public Button btnZoomIn;
    public Button btnZoomOut;
    public Button btnResetView;
    public Button btnConfirmRoom;

    // ── Grid ──────────────────────────────────────────────────────────────────
    [Header("Grid")]
    public GameObject gridOverlay;

    // ── Status text ───────────────────────────────────────────────────────────
    [Header("Status Bar")]
    public TextMeshProUGUI statusText;

    // ── Colors ────────────────────────────────────────────────────────────────
    [Header("Button Colors")]
    public Color activeToolColor   = new Color(0.388f, 0.400f, 0.945f, 0.25f);
    public Color inactiveToolColor = new Color(1f, 1f, 1f, 0.047f);

    // ── Measurement ───────────────────────────────────────────────────────────
    [Header("Measurement")]
    public float pixelsPerMetre = 80f;

    // ── Wall colours ──────────────────────────────────────────────────────────
    public static readonly Color ColWall   = new Color(0.20f, 0.25f, 0.45f, 1.00f);
    public static readonly Color ColDoor   = new Color(0.22f, 0.85f, 0.22f, 0.90f);
    public static readonly Color ColWindow = new Color(0.22f, 0.55f, 1.00f, 0.90f);

    // ── Runtime ───────────────────────────────────────────────────────────────
    public FPMTool CurrentTool { get; private set; } = FPMTool.DrawWall;

    private readonly List<FPMWallElement> _walls     = new List<FPMWallElement>();
    private readonly List<FPMWallElement> _roomWalls = new List<FPMWallElement>();
    private readonly FPMCommandHistory    _history   = new FPMCommandHistory();
    private bool           _gridOn = true;
    private FPMWallElement _selectedWall; // wall currently shown in the info panel

    /// <summary>
    /// ZoomPanController should subscribe:
    ///   manager.OnResetViewRequested += MyResetMethod;
    /// so it can zero its internal pan/zoom state when Reset View is pressed.
    /// </summary>
    public System.Action OnResetViewRequested;

    // ─────────────────────────────────────────────────────────────────────────
    void Start()
    {
        if (btnBack)    btnBack.onClick.AddListener(OnBackClicked);
        if (btnBuild3D) btnBuild3D.onClick.AddListener(OnBuild3DClicked);

        if (btnSelect)    btnSelect   .onClick.AddListener(() => SetTool(FPMTool.Select));
        if (btnMove)      btnMove     .onClick.AddListener(() => SetTool(FPMTool.Move));
        if (btnResize)    btnResize   .onClick.AddListener(() => SetTool(FPMTool.Resize));
        if (btnBreak)     btnBreak    .onClick.AddListener(() => SetTool(FPMTool.Break));
        if (btnDrawWall)  btnDrawWall .onClick.AddListener(() => SetTool(FPMTool.DrawWall));
        if (btnAddDoor)   btnAddDoor  .onClick.AddListener(() => SetTool(FPMTool.AddDoor));
        if (btnAddWindow) btnAddWindow.onClick.AddListener(() => SetTool(FPMTool.AddWindow));
        if (btnErase)     btnErase    .onClick.AddListener(() => SetTool(FPMTool.Erase));
        if (btnDrawRoom)  btnDrawRoom .onClick.AddListener(() => SetTool(FPMTool.DrawRoom));

        if (btnUndo)        btnUndo       .onClick.AddListener(Undo);
        if (btnRedo)        btnRedo       .onClick.AddListener(Redo);
        if (btnGridToggle)  btnGridToggle .onClick.AddListener(ToggleGrid);
        if (btnZoomIn)      btnZoomIn     .onClick.AddListener(ZoomIn);
        if (btnZoomOut)     btnZoomOut    .onClick.AddListener(ZoomOut);
        if (btnResetView)   btnResetView  .onClick.AddListener(ResetView);
        if (btnConfirmRoom) btnConfirmRoom.onClick.AddListener(ConfirmRoom);

        // Delete-confirm buttons
        if (btnDeleteWall)        btnDeleteWall       .onClick.AddListener(OnDeleteWallClicked);
        if (btnConfirmDeleteWall) btnConfirmDeleteWall.onClick.AddListener(OnConfirmDeleteWall);
        if (btnCancelDeleteWall)  btnCancelDeleteWall .onClick.AddListener(HideWallInfo);

        if (btnConfirmRoom) btnConfirmRoom.gameObject.SetActive(false);
        if (wallInfoPanel)  wallInfoPanel .gameObject.SetActive(false);

        // Confirm / Cancel hidden by default
        if (btnConfirmDeleteWall) btnConfirmDeleteWall.gameObject.SetActive(false);
        if (btnCancelDeleteWall)  btnCancelDeleteWall .gameObject.SetActive(false);

        SetTool(FPMTool.DrawWall);
        SetStatus("Click and drag to draw a wall. Hold Shift to lock H/V.");
    }

    void Update()
    {
        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        if (ctrl && Input.GetKeyDown(KeyCode.Z)) Undo();
        if (ctrl && Input.GetKeyDown(KeyCode.Y)) Redo();
        if (Input.GetKeyDown(KeyCode.Escape))    SetTool(FPMTool.Select);
        if (Input.GetKeyDown(KeyCode.G))         ToggleGrid();

        if (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace))
        {
            if (CurrentTool == FPMTool.Select && _selectedWall != null)
            {
                PushCommand(new FPMEraseWallCommand(this, _selectedWall));
                HideWallInfo();
            }
        }
    }

    // ── Tool switching ────────────────────────────────────────────────────────
    public void SetTool(FPMTool tool)
    {
        if (CurrentTool == FPMTool.DrawRoom && tool != FPMTool.DrawRoom)
            ClearRoomSelection();

        HideWallInfo();
        CurrentTool = tool;
        RefreshToolButtons();

        foreach (var wall in _walls) if (wall) wall.RefreshHandleVisibility();

        if (btnConfirmRoom)
            btnConfirmRoom.gameObject.SetActive(tool == FPMTool.DrawRoom && _roomWalls.Count >= 2);

        string hint = tool switch
        {
            FPMTool.Select    => "Click a wall to see its info. Use the Delete button to remove it.",
            FPMTool.Move      => "Drag the circle on any wall to move it.",
            FPMTool.Resize    => "Drag the endpoint handles to reshape a wall.",
            FPMTool.Break     => "Click on any wall to split it at that point.",
            FPMTool.DrawWall  => "Click-drag to draw a wall. Shift = H/V lock. Green ring = snap.",
            FPMTool.AddDoor   => "Click-drag to draw a door.",
            FPMTool.AddWindow => "Click-drag to draw a window.",
            FPMTool.Erase     => "Hold left mouse over a wall to erase a section of it.",
            FPMTool.DrawRoom  => "Click walls (yellow) to define room. Press Confirm when done.",
            _                 => ""
        };
        SetStatus(hint);
    }

    void RefreshToolButtons()
    {
        TintBtn(btnSelect,    CurrentTool == FPMTool.Select);
        TintBtn(btnMove,      CurrentTool == FPMTool.Move);
        TintBtn(btnResize,    CurrentTool == FPMTool.Resize);
        TintBtn(btnBreak,     CurrentTool == FPMTool.Break);
        TintBtn(btnDrawWall,  CurrentTool == FPMTool.DrawWall);
        TintBtn(btnAddDoor,   CurrentTool == FPMTool.AddDoor);
        TintBtn(btnAddWindow, CurrentTool == FPMTool.AddWindow);
        TintBtn(btnErase,     CurrentTool == FPMTool.Erase);
        TintBtn(btnDrawRoom,  CurrentTool == FPMTool.DrawRoom);
    }

    void TintBtn(Button b, bool active)
    {
        if (b == null) return;
        var img = b.GetComponent<Image>();
        if (img) img.color = active ? activeToolColor : inactiveToolColor;
    }

    // ── Wall registry ─────────────────────────────────────────────────────────
    public void RegisterWall(FPMWallElement wall)
    {
        if (!_walls.Contains(wall)) _walls.Add(wall);
        SetStatus($"{_walls.Count} wall(s)  |  {CurrentTool}");
    }

    public void RemoveWall(FPMWallElement wall)
    {
        _walls.Remove(wall);
        _roomWalls.Remove(wall);
        if (wall == _selectedWall) _selectedWall = null;
        if (wall != null) Destroy(wall.gameObject);
        SetStatus($"{_walls.Count} wall(s)  |  {CurrentTool}");
    }

    public List<FPMWallElement> GetAllWalls() => _walls;

    // ── Wall info popup ───────────────────────────────────────────────────────
    public void ShowWallInfo(FPMWallElement wall)
    {
        if (!wallInfoPanel || !wallInfoText) return;
        _selectedWall = wall;

        string typeName = wall.WallType switch { "door" => "Door", "window" => "Window", _ => "Wall" };
        float  len      = Vector2.Distance(wall.P1, wall.P2);
        wallInfoText.text = $"{typeName}\n{FormatLength(len)}";

        RectTransform parent = wallInfoParent ? wallInfoParent
            : wallInfoPanel.parent as RectTransform;
        if (parent)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parent, Input.mousePosition, null, out Vector2 local);
            wallInfoPanel.anchoredPosition = local + new Vector2(12f, -12f);
        }

        // Reset to the initial "Delete" state every time the panel opens
        if (btnDeleteWall)        btnDeleteWall       .gameObject.SetActive(true);
        if (btnConfirmDeleteWall) btnConfirmDeleteWall.gameObject.SetActive(false);
        if (btnCancelDeleteWall)  btnCancelDeleteWall .gameObject.SetActive(false);

        wallInfoPanel.gameObject.SetActive(true);
    }

    public void HideWallInfo()
    {
        if (wallInfoPanel) wallInfoPanel.gameObject.SetActive(false);

        // Also reset confirm buttons so they start fresh next time
        if (btnConfirmDeleteWall) btnConfirmDeleteWall.gameObject.SetActive(false);
        if (btnCancelDeleteWall)  btnCancelDeleteWall .gameObject.SetActive(false);
        if (btnDeleteWall)        btnDeleteWall       .gameObject.SetActive(true);

        _selectedWall = null;
    }

    // ── Delete with confirm ───────────────────────────────────────────────────
    // Step 1: user taps "Delete" → show Confirm + Cancel, hide Delete
    void OnDeleteWallClicked()
    {
        if (_selectedWall == null) { HideWallInfo(); return; }

        if (btnConfirmDeleteWall == null)
        {
            // If the confirm button wasn't assigned in the inspector, skip the confirm step
            PushCommand(new FPMEraseWallCommand(this, _selectedWall));
            HideWallInfo();
            return;
        }

        if (btnDeleteWall)        btnDeleteWall       .gameObject.SetActive(false);
        if (btnConfirmDeleteWall) btnConfirmDeleteWall.gameObject.SetActive(true);
        if (btnCancelDeleteWall)  btnCancelDeleteWall .gameObject.SetActive(true);
    }

    // Step 2a: user taps "Yes, Delete" → push command and close
    void OnConfirmDeleteWall()
    {
        if (_selectedWall != null)
            PushCommand(new FPMEraseWallCommand(this, _selectedWall));
        HideWallInfo();
    }
    // Step 2b: user taps "Cancel" → close panel (HideWallInfo already wired)

    // ── Undo / Redo ───────────────────────────────────────────────────────────
    public void PushCommand(IFPMCommand cmd) => _history.Execute(cmd);

    void Undo()
    {
        _history.Undo();
        SetStatus($"Undo  |  {_walls.Count} wall(s)");
    }

    void Redo()
    {
        _history.Redo();
        SetStatus($"Redo  |  {_walls.Count} wall(s)");
    }

    // ── Room definition ───────────────────────────────────────────────────────
    public void OnWallClickedForRoom(FPMWallElement wall)
    {
        if (_roomWalls.Contains(wall))
        {
            _roomWalls.Remove(wall);
            wall.SetRoomSelected(false);
        }
        else
        {
            _roomWalls.Add(wall);
            wall.SetRoomSelected(true);
        }

        bool canConfirm = _roomWalls.Count >= 2;
        if (btnConfirmRoom) btnConfirmRoom.gameObject.SetActive(canConfirm);
        SetStatus($"Room: {_roomWalls.Count} wall(s) selected.{(canConfirm ? " Press Confirm to fill." : " Select more walls.")}");
    }

    void ConfirmRoom()
    {
        if (_roomWalls.Count < 2 || roomFillContainer == null)
        {
            SetStatus("Need at least 2 walls to fill a room.");
            return;
        }

        var pts = new List<Vector2>();
        foreach (var wall in _roomWalls)
        {
            if (!pts.Contains(wall.P1)) pts.Add(wall.P1);
            if (!pts.Contains(wall.P2)) pts.Add(wall.P2);
        }

        Vector2 centroid = Vector2.zero;
        foreach (var p in pts) centroid += p;
        centroid /= pts.Count;
        pts.Sort((a, b) =>
            Mathf.Atan2(a.y - centroid.y, a.x - centroid.x)
                .CompareTo(Mathf.Atan2(b.y - centroid.y, b.x - centroid.x)));

        var go  = new GameObject("FPMRoomFill");
        go.transform.SetParent(roomFillContainer, false);
        var rpg = go.AddComponent<RoomPolygonGraphic>();
        rpg.polygon = pts;
        rpg.color   = new Color(0.55f, 0.72f, 1.00f, 0.18f);
        rpg.SetVerticesDirty();

        ClearRoomSelection();
        SetTool(FPMTool.Select);
        SetStatus("Room filled!");
    }

    void ClearRoomSelection()
    {
        foreach (var wall in _roomWalls)
            if (wall) wall.SetRoomSelected(false);
        _roomWalls.Clear();
        if (btnConfirmRoom) btnConfirmRoom.gameObject.SetActive(false);
    }

    // ── Grid ──────────────────────────────────────────────────────────────────
    void ToggleGrid()
    {
        _gridOn = !_gridOn;
        if (gridOverlay) gridOverlay.SetActive(_gridOn);
        SetStatus(_gridOn ? "Grid ON" : "Grid OFF");
    }

    // ── View controls ─────────────────────────────────────────────────────────
    void ZoomIn()
    {
        if (!zoomContent) return;
        float s = Mathf.Min(zoomContent.localScale.x * 1.25f, 6f);
        zoomContent.localScale = new Vector3(s, s, 1f);
    }

    void ZoomOut()
    {
        if (!zoomContent) return;
        float s = Mathf.Max(zoomContent.localScale.x / 1.25f, 0.3f);
        zoomContent.localScale = new Vector3(s, s, 1f);
    }

    /// <summary>
    /// Resets zoom and pan.
    /// FIX: resets BOTH anchoredPosition and localPosition because different
    /// ZoomPanController implementations use different properties for pan.
    /// Also fires OnResetViewRequested so the controller can zero its own state.
    /// </summary>
    void ResetView()
    {
        if (!zoomContent)
        {
            Debug.LogWarning("[FPMMgr] ResetView: zoomContent is not assigned.");
            return;
        }

        zoomContent.localScale        = Vector3.one;
        zoomContent.localEulerAngles  = Vector3.zero;
        // Reset position via BOTH properties so it works with any ZoomPanController
        zoomContent.anchoredPosition  = Vector2.zero;
        zoomContent.localPosition     = Vector3.zero;

        // Tell ZoomPanController to reset its internal pan/zoom state.
        // In ZoomPanController.Start() subscribe:  manager.OnResetViewRequested += MyReset;
        OnResetViewRequested?.Invoke();

        SetStatus("View reset.");
    }

    // ── Measurement ───────────────────────────────────────────────────────────
    public string FormatLength(float px) => $"{px / pixelsPerMetre:0.00} m";

    // ── Navigation ────────────────────────────────────────────────────────────
    void OnBackClicked()
    {
        if (sceneFlowManager) sceneFlowManager.GoToHome();
    }

    void OnBuild3DClicked()
    {
        if (!sceneFlowManager || sceneFlowManager.meshBuilder == null)
        {
            Debug.LogError("[FPMMgr] SceneFlowManager or MeshBuilder not assigned.");
            return;
        }

        const float W = 1000f, H = 1000f;
        float scale = pixelsPerMetre * 10f;

        var lineData = new List<LineData>();
        foreach (var wall in _walls)
        {
            if (wall == null) continue;
            lineData.Add(new LineData
            {
                x1   = (wall.P1.x / scale + 0.5f) * W,
                y1   = (0.5f - wall.P1.y / scale) * H,
                x2   = (wall.P2.x / scale + 0.5f) * W,
                y2   = (0.5f - wall.P2.y / scale) * H,
                type = wall.WallType
            });
        }

        var data = new FloorData
        {
            image_width  = (int)W,
            image_height = (int)H,
            lines        = lineData.ToArray(),
            rooms        = null
        };

        sceneFlowManager.loadedData = data;
        sceneFlowManager.meshBuilder.Build(data);
        sceneFlowManager.ShowMainPanel(sceneFlowManager.modelPanel);
    }

    // ── Status ────────────────────────────────────────────────────────────────
    public void SetStatus(string msg) { if (statusText) statusText.text = msg; }
}