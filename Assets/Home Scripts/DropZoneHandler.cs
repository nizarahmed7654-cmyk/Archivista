using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Attach to DropZone Image in the Unified Scene.
/// Handles drag and drop of image files from Windows Explorer.
/// </summary>
public class DropZoneHandler : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("References")]
    public SceneFlowManager sceneFlowManager;

    [Header("Highlight Colors")]
    public Color normalBorderColor = new Color(0.388f, 0.400f, 0.945f, 0.47f);
    public Color hoverBorderColor  = new Color(0.388f, 0.400f, 0.945f, 1.00f);

    private Outline _outline;

    void Awake()
    {
        _outline = GetComponent<Outline>();
        if (_outline) _outline.effectColor = normalBorderColor;
    }

    // ── Unity 6 drag drop path ─────────────────────────────────────────
    public void OnFilesDropped(string[] paths)
    {
        if (paths == null || paths.Length == 0) return;

        string path = paths[0];
        string lower = path.ToLower();

        // Check it's an image
        if (!lower.EndsWith(".png") && !lower.EndsWith(".jpg") && !lower.EndsWith(".jpeg"))
        {
            Debug.LogWarning("[DropZone] Dropped file is not a PNG or JPG: " + path);
            return;
        }

        Debug.Log("[DropZone] File dropped: " + path);

        // Send the file path directly to our unified SceneFlowManager
        if (sceneFlowManager != null)
        {
            // THIS LINE IS FIXED: Matches the method name in SceneFlowManager v3.0
            sceneFlowManager.InitializeProcessingFlow(path);
        }
        else
        {
            Debug.LogError("[DropZone] SceneFlowManager is not assigned in the Inspector!");
        }
    }

    // ── Pointer hover highlight ────────────────────────────────────────
    public void OnPointerEnter(PointerEventData e)
    {
        if (_outline) _outline.effectColor = hoverBorderColor;
    }

    public void OnPointerExit(PointerEventData e)
    {
        if (_outline) _outline.effectColor = normalBorderColor;
    }
}