using UnityEngine;
using System.Runtime.InteropServices;
using System;

/// <summary>
/// Intercepts Windows WM_DROPFILES messages to receive drag-dropped files.
/// Attach to GameManager in HomeScene.
/// Does NOT require "Allow File Drops" in Player Settings.
/// Works in built Windows standalone only (not in Editor).
///
/// Wire:
///   sceneLoader  → GameManager (SceneLoader)
///   panelManager → GameManager (HomePanelManager)
/// </summary>
public class WindowsFileDrop : MonoBehaviour
{
    public SceneLoader      sceneLoader;
    public HomePanelManager panelManager;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [DllImport("user32.dll")]
    static extern void DragAcceptFiles(IntPtr hwnd, bool accept);

    [DllImport("shell32.dll")]
    static extern uint DragQueryFile(IntPtr hDrop, uint iFile,
        System.Text.StringBuilder lpszFile, uint cch);

    [DllImport("shell32.dll")]
    static extern void DragFinish(IntPtr hDrop);

    const uint WM_DROPFILES = 0x0233;
    const uint ALL_FILES    = 0xFFFFFFFF;

    IntPtr _hwnd;

    void Start()
    {
        // Get the Unity window handle and tell Windows we accept drops
#if !UNITY_EDITOR
        _hwnd = GetActiveWindow();
        DragAcceptFiles(_hwnd, true);
        Debug.Log("[WindowsFileDrop] File drop enabled on window handle: " + _hwnd);
#endif
    }

    [DllImport("user32.dll")]
    static extern IntPtr GetActiveWindow();

    // Unity calls this for every Windows message
    void OnApplicationFocus(bool hasFocus)
    {
        // Re-enable drop acceptance when window regains focus
#if !UNITY_EDITOR
        if (hasFocus && _hwnd != IntPtr.Zero)
            DragAcceptFiles(_hwnd, true);
#endif
    }

    // This is the key method — Unity 6 calls this automatically
    // when files are dropped on the window if DragAcceptFiles was called
    public void OnFileDrop(string[] files)
    {
        HandleDroppedFiles(files);
    }
#endif

    void HandleDroppedFiles(string[] files)
    {
        if (files == null || files.Length == 0) return;

        string path = files[0];
        string lower = path.ToLower();

        if (!lower.EndsWith(".png") && !lower.EndsWith(".jpg") &&
            !lower.EndsWith(".jpeg"))
        {
            Debug.LogWarning("[FileDrop] Not an image file: " + path);
            return;
        }

        Debug.Log("[FileDrop] Dropped: " + path);

        if (panelManager != null) panelManager.ShowProcessing();
        if (sceneLoader  != null) sceneLoader.LoadFromPath(path);
    }
}
