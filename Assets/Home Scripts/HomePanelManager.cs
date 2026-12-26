using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Manages all panels inside HomeCanvas.
/// Handles:
///   - Panel switching (Dashboard, Upload, Gallery, Settings)
///   - Sidebar button active color changes
///   - Upload flow with loading spinner and progress bar
///   - Connecting Browse Files to SimpleFileBrowser
///
/// Attach to GameManager in HomeScene.
/// </summary>
public class HomePanelManager : MonoBehaviour
{
    [Header("Panels — drag each panel root here")]
    public GameObject dashboardPanel;
    public GameObject uploadPanel;
    public GameObject galleryPanel;
    public GameObject settingsPanel;
    public GameObject floorplanPanel; // NEW: "Start Designing" landing sub-panel

    [Header("Sidebar Buttons")]
    public Button btnDashboard;
    public Button btnNewConversion;
    public Button btnGallery;
    public Button btnFloorPlan; // NEW: floor plan sidebar button

    [Header("Sidebar Button Colors")]
    public Color activeColor   = new Color(0.388f, 0.400f, 0.945f, 0.14f);
    public Color inactiveColor = new Color(1f, 1f, 1f, 0.047f);
    public Color activeTextColor   = new Color(0.506f, 0.549f, 0.973f, 1f);
    public Color inactiveTextColor = new Color(0.392f, 0.455f, 0.545f, 1f);

    [Header("Upload Panel References")]
    public GameObject dropZone;          // the dashed border upload area
    public GameObject processingView;    // the loading spinner panel
    public Image      progressBarFill;   // the progress bar fill image
    public TextMeshProUGUI processingStatusText;

    [Header("Browse Files Button")]
    public Button browseFilesBtn;

    [Header("Scene Loader")]
    public SceneLoader sceneLoader;

    // ── State ──────────────────────────────────────────────────────────
    GameObject _currentPanel;

    // ──────────────────────────────────────────────────────────────────
    void Start()
    {
        // Wire sidebar buttons
        if (btnDashboard)    btnDashboard   .onClick.AddListener(() => ShowPanel("dashboard"));
        if (btnNewConversion)btnNewConversion.onClick.AddListener(() => ShowPanel("upload"));
        if (btnGallery)      btnGallery     .onClick.AddListener(() => ShowPanel("gallery"));
        if (btnFloorPlan)    btnFloorPlan   .onClick.AddListener(() => ShowPanel("floorplan"));

        // Wire browse files button
        

        // Start on dashboard
        ShowPanel("dashboard");
    }

    // ── Panel switching ────────────────────────────────────────────────

    public void ShowPanel(string panelName)
    {
        // Hide all
        if (dashboardPanel) dashboardPanel.SetActive(false);
        if (uploadPanel)    uploadPanel   .SetActive(false);
        if (galleryPanel)   galleryPanel  .SetActive(false);
        if (settingsPanel)  settingsPanel .SetActive(false);
        if (floorplanPanel) floorplanPanel.SetActive(false);

        // Show target
        switch (panelName)
        {
            case "dashboard": 
                if (dashboardPanel) dashboardPanel.SetActive(true);
                break;
            case "upload":    
                if (uploadPanel) uploadPanel.SetActive(true);
                ResetUploadPanel();
                break;
            case "gallery":   
                if (galleryPanel) galleryPanel.SetActive(true);
                break;
            case "settings":  
                if (settingsPanel) settingsPanel.SetActive(true);
                break;
            case "floorplan":
                if (floorplanPanel) floorplanPanel.SetActive(true);
                break;
        }

        UpdateSidebarColors(panelName);
    }

    void ResetUploadPanel()
    {
        if (dropZone)        dropZone       .SetActive(true);
        if (processingView)  processingView .SetActive(false);
        if (progressBarFill) progressBarFill.fillAmount = 0f;
    }

    // ── Sidebar button color updates ───────────────────────────────────

    void UpdateSidebarColors(string activePanel)
    {
        SetBtnState(btnDashboard,    activePanel == "dashboard");
        SetBtnState(btnNewConversion,activePanel == "upload");
        SetBtnState(btnGallery,      activePanel == "gallery");
        SetBtnState(btnFloorPlan,    activePanel == "floorplan");
    }

    void SetBtnState(Button btn, bool active)
    {
        if (btn == null) return;

        // Change background image color
        var img = btn.GetComponent<Image>();
        if (img) img.color = active ? activeColor : inactiveColor;

        // Change text color — find all TMP children
        foreach (var tmp in btn.GetComponentsInChildren<TextMeshProUGUI>())
            tmp.color = active ? activeTextColor : inactiveTextColor;

        // Show/hide accent bar (child named AccentBar)
        var accent = btn.transform.Find("AccentBar");
        if (accent) accent.gameObject.SetActive(active);
    }

    // ── Browse Files → file dialog ─────────────────────────────────────

    void OnBrowseClicked()
    {
        if (sceneLoader == null)
        {
            Debug.LogError("[HomePanelManager] sceneLoader not assigned.");
            return;
        }

        // Use SceneLoader which opens SimpleFileBrowser and loads MainScene
        sceneLoader.OnSelectImage();
    }

    // ── Show processing UI (called by SceneLoader) ─────────────────────

    public void ShowProcessing()
    {
        if (dropZone)       dropZone      .SetActive(false);
        if (processingView) processingView.SetActive(true);
        StartCoroutine(AnimateProgressBar());
    }

    public void SetProcessingStatus(string msg)
    {
        if (processingStatusText) processingStatusText.text = msg;
    }

    IEnumerator AnimateProgressBar()
    {
        if (progressBarFill == null) yield break;

        float progress = 0f;
        while (progress < 0.92f)
        {
            progress += Random.Range(0.03f, 0.08f);
            progress  = Mathf.Clamp01(progress);
            progressBarFill.fillAmount = progress;

            if      (progress < 0.3f) SetProcessingStatus("Detecting walls...");
            else if (progress < 0.6f) SetProcessingStatus("Extracting contours via OpenCV...");
            else if (progress < 0.8f) SetProcessingStatus("Classifying doors and windows...");
            else                      SetProcessingStatus("Preparing 3D data...");

            yield return new WaitForSeconds(0.2f);
        }
    }

    public void CompleteProgress()
    {
        if (progressBarFill) progressBarFill.fillAmount = 1f;
        SetProcessingStatus("Loading 3D scene...");
    }
}
