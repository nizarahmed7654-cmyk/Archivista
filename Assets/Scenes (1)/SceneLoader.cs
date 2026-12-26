using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Attach to GameManager in HomeScene.
/// Receives the image path from the UI, runs Python, then loads MainScene.
/// MainScene reads the saved path from PlayerPrefs.
/// </summary>
public class SceneLoader : MonoBehaviour
{
    [Header("Scene Names (must match Build Settings exactly)")]
    public string mainSceneName = "EditorScene";

    [Header("References")]
    public SimpleFileBrowser fileBrowser;
    public TMPro.TextMeshProUGUI statusText;
    public HomePanelManager panelManager;  // optional — shows loading UI

    // Key used to pass the image path between scenes
    public const string IMAGE_PATH_KEY = "SelectedImagePath";

    // ──────────────────────────────────────────────────────────────────
    void Start()
    {
        // Unlock cursor — home screen is mouse-driven
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }

    // ── Called by DropZoneHandler when a file is drag-dropped ───────────
    public void LoadFromPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        SetStatus("Analysing image...");
        if (panelManager != null) panelManager.ShowProcessing();
        StartCoroutine(LoadMainScene(path));
    }

    // ── Called by your UI button (Browse Files / Convert to 3D) ───────
    public void OnSelectImage()
    {
        if (fileBrowser == null)
        {
            Debug.LogError("[SceneLoader] fileBrowser not assigned.");
            return;
        }

        string path = fileBrowser.OpenFile();
        if (string.IsNullOrEmpty(path)) return;

        SetStatus("Analysing image...");
        // Show processing UI in upload panel
        if (panelManager != null) panelManager.ShowProcessing();
        StartCoroutine(LoadMainScene(path));
    }

    IEnumerator LoadMainScene(string imagePath)
    {
        // Save path so MainScene can read it
        PlayerPrefs.SetString(IMAGE_PATH_KEY, imagePath);
        PlayerPrefs.Save();

        SetStatus("Loading 3D engine...");
        if (panelManager != null) panelManager.CompleteProgress();
        yield return new WaitForSeconds(5f);

        // Load main scene — async so it doesn't freeze
        AsyncOperation op = SceneManager.LoadSceneAsync(mainSceneName);
        while (!op.isDone)
        {
            SetStatus($"Loading... {Mathf.Round(op.progress * 100)}%");
            yield return null;
        }
    }

    void SetStatus(string msg)
    {
        if (statusText) statusText.text = msg;
    }
}