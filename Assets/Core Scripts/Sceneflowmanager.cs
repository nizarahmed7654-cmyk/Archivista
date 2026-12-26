using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.IO;
using System.Diagnostics;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Archivista Unified SceneFlowManager v4.0
/// Fixes: Sibling Panel Overlap, Aggressive Cursor Locking, and Blank Scene Transitions.
/// </summary>
public class SceneFlowManager : MonoBehaviour
{
    // ── MAIN APP PANELS (Must be CHILDREN of the Canvas, not the Canvas itself) ──
    [Header("Main App Panels")]
    public GameObject homePanel;             // The container holding AppContainer
    public GameObject editorPanel;           // The container holding ZoomContent
    public GameObject modelPanel;            // The container holding 3D UI
    public GameObject floorplanMakerPanel;   // NEW: blank-canvas floor plan maker

    // ── 3D WORLD REFERENCES ───────────────────────────────────────────
    [Header("3D World")]
    public GameObject playerObject; // Assign your Player (so we can disable it to free the cursor)

    // ── HOME CANVAS: SUB-PANELS & NAVIGATION ─────────────────────────────
    [Header("Home Canvas: Sub-Panels (Siblings inside AppContainer)")]
    public GameObject dashboardPanel; // Assign "MainContent" (the ScrollRect/Viewport)
    public GameObject uploadPanel;    // Assign your Upload UI
    public GameObject galleryPanel;   
    public GameObject settingsPanel;  
    public GameObject floorplanLandingPanel; // NEW: "Start Designing" landing panel

    [Header("Home Canvas: Buttons")]
    public Button btnSidebarDashboard;
    public Button btnSidebarNewConversion;
    public Button btnSidebarGallery;
    public Button btnSidebarFloorPlan;        // sidebar → shows landing page
    public Button btnDashboardConvert;         // Inside the Dashboard viewport
    public Button btnDashboardRecent;          // Inside the Dashboard viewport
    public Button btnDashboardFloorPlan;       // Dashboard card → goes DIRECTLY to maker
    public Button btnLandingStartDesigning;    // Landing page → goes to maker

    [Header("Home Canvas: Sidebar Colors")]
    public Color activeColor   = new Color(0.388f, 0.400f, 0.945f, 0.14f);
    public Color inactiveColor = new Color(1f, 1f, 1f, 0.047f);
    public Color activeTextColor   = new Color(0.506f, 0.549f, 0.973f, 1f);
    public Color inactiveTextColor = new Color(0.392f, 0.455f, 0.545f, 1f);

    [Header("Home Canvas: Upload UI")]
    public GameObject dropZone;
    public GameObject processingView;
    public Image      progressBarFill;
    public TextMeshProUGUI processingStatusText;
    public Button browseFilesBtn;
    public SimpleFileBrowser fileBrowserScript; 

    // ── EDITOR PANEL ──────────────────────────────────────────────────
    [Header("Editor Panel")]
    public RawImage      floorPlanImage;
    public RectTransform lineContainer;
    public Button        confirmButton;
    public Button        toolMoveBtn;
    public Button        toolResizeBtn;
    public Button        toolBreakBtn;
    public Button        toolDeleteBtn;
    public Button        confirmDeleteBtn;

    [Header("Editor: Add / Erase")]
    public Button        toolAddBtn;
    public Button        toolEraseBtn;
    public GameObject    addSubmenu;
    public Button        addWallBtn;
    public Button        addWindowBtn;
    public Button        addDoorBtn;
    public TextMeshProUGUI editorStatusText;

    [Header("Editor: Room Select")]
    public Button        toolRoomBtn;        // new toolbar button — assign in Inspector
    public RoomDefiner   roomDefiner;        // the RoomDefiner component — assign in Inspector

    [Header("Editor: Zoom/Pan Target")]
    public RectTransform zoomPanTarget;

    // ── MODEL PANEL ───────────────────────────────────────────────────
    [Header("Model Panel")]
    public MeshBuilder   meshBuilder;
    public Slider        wallHeightSlider;

    // ── STATE & PYTHON ────────────────────────────────────────────────
    private string exePath;
    private string jsonPath;
    public FloorData loadedData;
    private List<EditableLine> lines = new List<EditableLine>();
    public EditTool CurrentTool { get; private set; } = EditTool.Move;
    private EditableLine selectedLine = null;
    private bool _isPythonRunning = false;

    public bool IsDrawToolActive =>
        CurrentTool == EditTool.DrawWall ||
        CurrentTool == EditTool.DrawWindow ||
        CurrentTool == EditTool.DrawDoor ||
        CurrentTool == EditTool.Erase;

    static readonly Color ColWall   = new Color(1f,   0.22f, 0.22f, 0.80f);
    static readonly Color ColWindow = new Color(0.22f, 0.55f, 1f,   0.80f);
    static readonly Color ColDoor   = new Color(0.22f, 0.85f, 0.22f,0.80f);

    // ─────────────────────────────────────────────────────────────────
    void Start()
    {
        exePath  = Path.Combine(Application.streamingAssetsPath, "FloorPlanGen.exe");
        jsonPath = Path.Combine(Application.streamingAssetsPath, "data.json");

        if (btnSidebarDashboard)     btnSidebarDashboard.onClick.AddListener(() => ShowHomeSubPanel("dashboard"));
        if (btnSidebarNewConversion) btnSidebarNewConversion.onClick.AddListener(() => ShowHomeSubPanel("upload"));
        if (btnSidebarGallery)       btnSidebarGallery.onClick.AddListener(() => ShowHomeSubPanel("gallery"));
        if (btnSidebarFloorPlan)          btnSidebarFloorPlan.onClick.AddListener(() => ShowHomeSubPanel("floorplan"));
        if (browseFilesBtn)               browseFilesBtn.onClick.AddListener(OnBrowseClicked);
        if (btnDashboardConvert)          btnDashboardConvert.onClick.AddListener(() => ShowHomeSubPanel("upload"));
        if (btnDashboardRecent)           btnDashboardRecent.onClick.AddListener(() => ShowHomeSubPanel("gallery"));
        if (btnDashboardFloorPlan)        btnDashboardFloorPlan.onClick.AddListener(GoToFloorplanMaker);       // direct
        if (btnLandingStartDesigning)     btnLandingStartDesigning.onClick.AddListener(GoToFloorplanMaker);    // from landing

        if (confirmButton)    confirmButton .onClick.AddListener(OnConfirm);
        if (toolMoveBtn)      toolMoveBtn   .onClick.AddListener(() => SetTool(EditTool.Move));
        if (toolResizeBtn)    toolResizeBtn .onClick.AddListener(() => SetTool(EditTool.Resize));
        if (toolBreakBtn)     toolBreakBtn  .onClick.AddListener(() => SetTool(EditTool.Break));
        if (toolDeleteBtn)    toolDeleteBtn .onClick.AddListener(() => SetTool(EditTool.Delete));
        if (confirmDeleteBtn) confirmDeleteBtn.onClick.AddListener(DeleteSelected);
        if (confirmDeleteBtn) confirmDeleteBtn.gameObject.SetActive(false);
        if (toolAddBtn)       toolAddBtn    .onClick.AddListener(ToggleAddSubmenu);
        if (toolEraseBtn)     toolEraseBtn  .onClick.AddListener(() => SetTool(EditTool.Erase));
        if (addWallBtn)       addWallBtn    .onClick.AddListener(() => { SetTool(EditTool.DrawWall);   HideAddSubmenu(); });
        if (addWindowBtn)     addWindowBtn  .onClick.AddListener(() => { SetTool(EditTool.DrawWindow); HideAddSubmenu(); });
        if (addDoorBtn)       addDoorBtn    .onClick.AddListener(() => { SetTool(EditTool.DrawDoor);   HideAddSubmenu(); });
        if (addSubmenu)       addSubmenu    .SetActive(false);
        if (toolRoomBtn)      toolRoomBtn   .onClick.AddListener(() => SetTool(EditTool.RoomSelect));

        ShowMainPanel(homePanel);
        ShowHomeSubPanel("dashboard");
    }

    // ─────────────────────────────────────────────────────────────────
    //  MAIN PANEL NAVIGATION (AND CURSOR/PLAYER CONTROL)
    // ─────────────────────────────────────────────────────────────────
    public void GoToHome()
    {
        ShowMainPanel(homePanel);
        ShowHomeSubPanel("dashboard");
    }

    public void ShowMainPanel(GameObject targetPanel)
    {
        if (homePanel)           homePanel          .SetActive(targetPanel == homePanel);
        if (editorPanel)         editorPanel        .SetActive(targetPanel == editorPanel);
        if (modelPanel)          modelPanel         .SetActive(targetPanel == modelPanel);
        if (floorplanMakerPanel) floorplanMakerPanel.SetActive(targetPanel == floorplanMakerPanel);

        // Control the Player and the Cursor
        bool in3DModel = (targetPanel == modelPanel);
        
        if (playerObject) playerObject.SetActive(in3DModel);

        // Always free the cursor when switching panels.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }

    // ─────────────────────────────────────────────────────────────────
    //  Go directly to the Floorplan Maker (called by landing panel CTA)
    // ─────────────────────────────────────────────────────────────────
    public void GoToFloorplanMaker()
    {
        ShowMainPanel(floorplanMakerPanel);
    }

    // ─────────────────────────────────────────────────────────────────
    //  HOME: SUB-PANEL NAVIGATION & SIDEBAR FIX
    // ─────────────────────────────────────────────────────────────────
    public void ShowHomeSubPanel(string panelName)
    {
        // Explicitly toggle ONLY the siblings. Sidebar is untouched.
        if (dashboardPanel)       dashboardPanel      .SetActive(panelName == "dashboard");
        if (uploadPanel)          uploadPanel         .SetActive(panelName == "upload");
        if (galleryPanel)         galleryPanel        .SetActive(panelName == "gallery");
        if (settingsPanel)        settingsPanel       .SetActive(panelName == "settings");
        if (floorplanLandingPanel)floorplanLandingPanel.SetActive(panelName == "floorplan");

        if (panelName == "upload") ResetUploadPanel();

        UpdateSidebarColors(panelName);
    }

    void UpdateSidebarColors(string activePanel)
    {
        SetBtnState(btnSidebarDashboard,     activePanel == "dashboard");
        SetBtnState(btnSidebarNewConversion, activePanel == "upload");
        SetBtnState(btnSidebarGallery,       activePanel == "gallery");
        SetBtnState(btnSidebarFloorPlan,     activePanel == "floorplan");
    }

    void SetBtnState(Button btn, bool active)
    {
        if (btn == null) return;
        var img = btn.GetComponent<Image>();
        if (img) img.color = active ? activeColor : inactiveColor;

        foreach (var tmp in btn.GetComponentsInChildren<TextMeshProUGUI>())
            tmp.color = active ? activeTextColor : inactiveTextColor;

        var accent = btn.transform.Find("AccentBar");
        if (accent) accent.gameObject.SetActive(active);
    }

    void ResetUploadPanel()
    {
        if (dropZone)        dropZone.SetActive(true);
        if (processingView)  processingView.SetActive(false);
        if (progressBarFill) progressBarFill.fillAmount = 0f;
        SetProcessingStatus("");
    }

    // ─────────────────────────────────────────────────────────────────
    //  UPLOAD & PYTHON EXECUTION
    // ─────────────────────────────────────────────────────────────────
    void OnBrowseClicked()
    {
        if (fileBrowserScript == null) return;
        string path = fileBrowserScript.OpenFile();
        InitializeProcessingFlow(path);
    }

    public void InitializeProcessingFlow(string path)
    {
        if (string.IsNullOrEmpty(path)) return;

        if (dropZone)       dropZone.SetActive(false);
        if (processingView) processingView.SetActive(true);
        
        StartCoroutine(AnimateProgressBar());
        StartCoroutine(RunPythonThenEditor(path));
    }

    public void SetProcessingStatus(string msg) { if (processingStatusText) processingStatusText.text = msg; }

    IEnumerator AnimateProgressBar()
    {
        if (progressBarFill == null) yield break;
        _isPythonRunning = true;
        float progress = 0f;

        while (_isPythonRunning && progress < 0.92f)
        {
            progress += Random.Range(0.02f, 0.06f);
            progress = Mathf.Clamp01(progress);
            progressBarFill.fillAmount = progress;

            if      (progress < 0.3f) SetProcessingStatus("Detecting walls...");
            else if (progress < 0.6f) SetProcessingStatus("Extracting contours via OpenCV...");
            else if (progress < 0.8f) SetProcessingStatus("Classifying doors and windows...");
            else                      SetProcessingStatus("Preparing 3D data...");

            yield return new WaitForSeconds(0.2f);
        }
    }

    IEnumerator RunPythonThenEditor(string imgPath)
    {
        bool finished = false;
        string error  = "";

        var thread = new System.Threading.Thread(() =>
        {
            try
            {
                var si = new ProcessStartInfo
                {
                    FileName               = exePath,
                    Arguments              = $"\"{imgPath}\"",
                    UseShellExecute        = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError  = true,
                    CreateNoWindow         = true
                };
                var proc = new Process { StartInfo = si };
                proc.Start();
                if (!proc.WaitForExit(30000)) { proc.Kill(); error = "Timed out."; }
            }
            catch (System.Exception e) { error = e.Message; }
            finished = true;
        });
        thread.Start();

        while (!finished) yield return null;

        _isPythonRunning = false; 

        if (!string.IsNullOrEmpty(error))
        {
            SetProcessingStatus("Error: " + error);
            yield break;
        }
        if (!File.Exists(jsonPath))
        {
            SetProcessingStatus("Error: data.json not created.");
            yield break;
        }

        if (progressBarFill) progressBarFill.fillAmount = 1f;
        SetProcessingStatus("Loading Editor...");
        yield return new WaitForSeconds(0.4f); 

        OpenEditor(imgPath, true);
    }

    // ─────────────────────────────────────────────────────────────────
    //  EDITOR & MODEL NAVIGATION
    // ─────────────────────────────────────────────────────────────────
    void OpenEditor(string imgPath, bool isNewConversion = false) { ShowMainPanel(editorPanel); StartCoroutine(OpenEditorAfterLayout(imgPath, isNewConversion)); }
    
    IEnumerator OpenEditorAfterLayout(string imgPath, bool isNewConversion) { 
        yield return null; yield return null; Canvas.ForceUpdateCanvases(); 
        if (floorPlanImage != null) { 
            byte[] bytes = File.ReadAllBytes(imgPath); 
            Texture2D tex = new Texture2D(2, 2); tex.LoadImage(bytes); floorPlanImage.texture = tex; 
            var rt = floorPlanImage.rectTransform; float panelW = rt.rect.width; float panelH = rt.rect.height; 
            if (panelW < 10) panelW = Screen.width; if (panelH < 10) panelH = Screen.height; 
            float imgAspect = (float)tex.width / tex.height; float panelAspect = panelW / panelH; 
            if (imgAspect > panelAspect) { rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, panelW); rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, panelW / imgAspect); } 
            else { rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, panelH); rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, panelH * imgAspect); } 
            yield return null; Canvas.ForceUpdateCanvases(); 
        } 
        string json = File.ReadAllText(jsonPath); loadedData = JsonUtility.FromJson<FloorData>(json); 
        
        if (isNewConversion && loadedData != null) loadedData.rooms = null;
        if (roomDefiner != null && roomDefiner.roomFillContainer != null) {
            foreach (Transform child in roomDefiner.roomFillContainer) Destroy(child.gameObject);
        }

        foreach (var l in lines) if (l) Destroy(l.gameObject); lines.Clear(); 
        if (loadedData != null && loadedData.lines != null) foreach (var ld in loadedData.lines) SpawnLine(ld); 
        TrimLinesAtIntersections(); 
        SetTool(EditTool.Move); if (editorStatusText) editorStatusText.text = $"{lines.Count} lines detected | Tool: Move"; 
        
        ClearPlacedItems();
    }
    
    void ClearPlacedItems()
    {
        var fp = Object.FindObjectOfType<FurniturePlacer>();
        if (fp != null) fp.ClearAll();

        var ap = Object.FindObjectOfType<AppliancePlacer>();
        if (ap != null) ap.ClearAll();

        var dp = Object.FindObjectOfType<RoomDecorationPlacer>();
        if (dp != null) dp.ClearAll();

        var lp = Object.FindObjectOfType<LightPlacer>();
        if (lp != null) lp.ClearAll();
    }
    
    void SpawnLine(LineData ld) { 
        if (lineContainer == null) return; var go = new GameObject("Line_" + ld.type); go.transform.SetParent(lineContainer, false); 
        var el = go.AddComponent<EditableLine>(); float imgW = loadedData.image_width > 0 ? loadedData.image_width : 1f; float imgH = loadedData.image_height > 0 ? loadedData.image_height : 1f; float uiW, uiH; 
        if (floorPlanImage != null) { uiW = floorPlanImage.rectTransform.rect.width; uiH = floorPlanImage.rectTransform.rect.height; } else { uiW = 700f; uiH = 700f; } 
        Vector2 p1 = new Vector2((ld.x1/imgW - 0.5f)*uiW, (0.5f - ld.y1/imgH)*uiH); Vector2 p2 = new Vector2((ld.x2/imgW - 0.5f)*uiW, (0.5f - ld.y2/imgH)*uiH); 
        Color col = ld.type == "wall" ? ColWall : ld.type == "window" ? ColWindow : ColDoor; el.Init(p1, p2, col, ld.type, this); lines.Add(el); 
    }
    
    public void SetTool(EditTool tool) { CurrentTool = tool; foreach (var l in lines) if (l != null) l.RefreshHandles(); if (editorStatusText) editorStatusText.text = $"{lines.Count} lines | Tool: {tool}"; HighlightToolButton(tool); if (roomDefiner) roomDefiner.OnToolChanged(tool); }
    void HighlightToolButton(EditTool tool) {  TintBtn(toolMoveBtn,   tool == EditTool.Move);
    TintBtn(toolResizeBtn, tool == EditTool.Resize);
    TintBtn(toolBreakBtn,  tool == EditTool.Break);
    TintBtn(toolDeleteBtn, tool == EditTool.Delete);
    TintBtn(toolEraseBtn,  tool == EditTool.Erase);
    TintBtn(toolRoomBtn,   tool == EditTool.RoomSelect);

    bool isAdd = tool == EditTool.DrawWall || 
                 tool == EditTool.DrawWindow || 
                 tool == EditTool.DrawDoor;
    TintBtn(toolAddBtn, isAdd);

    if (confirmDeleteBtn) 
        confirmDeleteBtn.gameObject.SetActive(tool == EditTool.Delete); }
    void TintBtn(Button b, bool active){ if (b == null) return;

    var img = b.GetComponent<Image>();
    if (img == null) return;

    if (active)
    {
        // Read the button's own text color and use it at low alpha as background
        var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
        Color textCol = tmp != null ? tmp.color : new Color(0.506f, 0.549f, 0.973f, 1f);
        img.color = new Color(textCol.r, textCol.g, textCol.b, 0.18f);
    }
    else
    {
        img.color = inactiveColor;
    } }
    public void BreakLine(EditableLine original, Vector2 breakPt) { var ld1 = new LineData{ type=original.LineType }; var ld2 = new LineData{ type=original.LineType }; SpawnLine(ld1); SpawnLine(ld2); var el1 = lines[lines.Count-2]; var el2 = lines[lines.Count-1]; el1.SetEndpoints(original.P1, breakPt); el2.SetEndpoints(breakPt, original.P2); lines.Remove(original); Destroy(original.gameObject); if (editorStatusText) editorStatusText.text = $"{lines.Count} lines | Tool: {CurrentTool}"; }
    public void SelectLine(EditableLine el) { if (selectedLine != null) selectedLine.SetSelected(false); selectedLine = el; if (selectedLine != null) selectedLine.SetSelected(true); }
    public void DeleteSelected() { if (selectedLine == null) return; lines.Remove(selectedLine); Destroy(selectedLine.gameObject); selectedLine = null; if (confirmDeleteBtn) confirmDeleteBtn.gameObject.SetActive(false); if (editorStatusText) editorStatusText.text = $"{lines.Count} lines | Tool: Delete"; }
    public void ToggleAddSubmenu() { if (addSubmenu) addSubmenu.SetActive(!addSubmenu.activeSelf); }
    public void HideAddSubmenu() { if (addSubmenu) addSubmenu.SetActive(false); }
    public void RegisterNewLine(EditableLine el) { lines.Add(el); el.RefreshHandles(); if (editorStatusText) editorStatusText.text = $"{lines.Count} lines | Tool: {CurrentTool}"; }
    public void RemoveLine(EditableLine el) { lines.Remove(el); Destroy(el.gameObject); if (editorStatusText) editorStatusText.text = $"{lines.Count} lines | Tool: {CurrentTool}"; }
    
    public void OnConfirm() { 
        if (meshBuilder == null) { UnityEngine.Debug.LogError("MeshBuilder not assigned!"); return; } 
        float imgW = loadedData.image_width; float imgH = loadedData.image_height; float uiW = floorPlanImage != null ? floorPlanImage.rectTransform.rect.width : 700f; float uiH = floorPlanImage != null ? floorPlanImage.rectTransform.rect.height : 700f; 
        var corrected = new List<LineData>(); 
        foreach (var el in lines) { corrected.Add(new LineData { x1 = (el.P1.x/uiW + 0.5f) * imgW, y1 = (0.5f - el.P1.y/uiH) * imgH, x2 = (el.P2.x/uiW + 0.5f) * imgW, y2 = (0.5f - el.P2.y/uiH) * imgH, type = el.LineType }); } 
        loadedData.lines = corrected.ToArray(); 
        meshBuilder.Build(loadedData); 
        ShowMainPanel(modelPanel); 
    }
    // ── Line intersection trimming ─────────────────────────────────────────────

    /// <summary>
    /// After the Python AI spawns lines they sometimes overshoot at corners
    /// (two walls cross slightly past their meeting point). This pass finds
    /// every pair of intersecting segments and snaps any endpoint that is
    /// within 18px of the intersection to that exact point,
    /// so all corners meet cleanly — which also makes RoomSelect snapping work.
    /// </summary>
    void TrimLinesAtIntersections()
    {
        const float TRIM_THRESH = 35f;

        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i] == null) continue;
            for (int j = i + 1; j < lines.Count; j++)
            {
                if (lines[j] == null) continue;
                if (!SegmentsIntersectExtended(
                        lines[i].P1, lines[i].P2,
                        lines[j].P1, lines[j].P2,
                        out Vector2 pt)) continue;

                Vector2 p1i = lines[i].P1, p2i = lines[i].P2;
                Vector2 p1j = lines[j].P1, p2j = lines[j].P2;
                bool changedI = false, changedJ = false;

                if (Vector2.Distance(p1i, pt) < TRIM_THRESH) { p1i = pt; changedI = true; }
                if (Vector2.Distance(p2i, pt) < TRIM_THRESH) { p2i = pt; changedI = true; }
                if (Vector2.Distance(p1j, pt) < TRIM_THRESH) { p1j = pt; changedJ = true; }
                if (Vector2.Distance(p2j, pt) < TRIM_THRESH) { p2j = pt; changedJ = true; }

                if (changedI) lines[i].SetEndpoints(p1i, p2i);
                if (changedJ) lines[j].SetEndpoints(p1j, p2j);
            }
        }
        foreach (var l in lines) if (l) l.RefreshHandles();
    }

    /// <summary>
    /// Returns true if segments (a1–a2) and (b1–b2) intersect or nearly
    /// intersect (up to 5% overshoot beyond each endpoint).
    /// </summary>
    static bool SegmentsIntersectExtended(
        Vector2 a1, Vector2 a2, Vector2 b1, Vector2 b2, out Vector2 pt)
    {
        pt = Vector2.zero;
        Vector2 d1    = a2 - a1;
        Vector2 d2    = b2 - b1;
        float   cross = d1.x * d2.y - d1.y * d2.x;
        if (Mathf.Abs(cross) < 0.001f) return false; // parallel

        Vector2 diff = b1 - a1;
        float   t    = (diff.x * d2.y - diff.y * d2.x) / cross;
        float   u    = (diff.x * d1.y - diff.y * d1.x) / cross;

        const float EXT = 0.05f;
        if (t >= -EXT && t <= 1f + EXT && u >= -EXT && u <= 1f + EXT)
        {
            pt = a1 + t * d1;
            return true;
        }
        return false;
    }

    // ── Room system helpers ───────────────────────────────────────────────────

    /// <summary>Returns the RoomDefiner component (assigned in Inspector).</summary>
    public RoomDefiner GetRoomDefiner() => roomDefiner;

    /// <summary>Returns the live list of EditableLines so RoomDefiner can resolve indices.</summary>
    public List<EditableLine> GetAllLines() => lines;

    /// <summary>How many rooms have been registered so far this session.</summary>
    public int GetRoomCount() => loadedData?.rooms?.Length ?? 0;

    /// <summary>Updates the editor status bar with a custom message.</summary>
    public void SetEditorStatus(string msg)
    {
        if (editorStatusText) editorStatusText.text = msg;
    }

    /// <summary>
    /// Saves a confirmed RoomData into loadedData.rooms[].
    /// Called by RoomDefiner after the user names the room.
    /// </summary>
    public void RegisterRoom(RoomData room)
    {
        var list = loadedData.rooms != null
            ? new List<RoomData>(loadedData.rooms)
            : new List<RoomData>();
        list.Add(room);
        loadedData.rooms = list.ToArray();
        SetEditorStatus($"{lines.Count} lines | {list.Count} room(s) defined | Tool: {CurrentTool}");
    }
}