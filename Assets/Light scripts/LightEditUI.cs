using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Attach to LightEditPanel (starts unchecked).
///
/// Buttons: OnOff | Intensity | Range | Resize | Warm | Neutral | Cool | Move | Change | Delete | Close
/// </summary>
public class LightEditUI : MonoBehaviour
{
    [Header("References")]
    public LightPlacer   placer;
    public LightMenuUI   menuUI;

    [Header("Labels")]
    public TextMeshProUGUI nameLabel;
    public TextMeshProUGUI intensityLabel;
    public TextMeshProUGUI rangeLabel;
    public TextMeshProUGUI resizeLabel;

    [Header("Controls")]
    public Toggle onOffToggle;
    public Slider intensitySlider;
    public Slider rangeSlider;
    public Slider resizeSlider;      // 0.1 – 3.0

    [Header("Color Presets")]
    public Button warmButton;
    public Button neutralButton;
    public Button coolButton;

    [Header("Buttons")]
    public Button moveButton;
    public Button changeButton;
    public Button deleteButton;
    public Button closeButton;

    public LightItem CurrentItem { get; set; }

    private static readonly Color COL_WARM    = new Color(1.00f, 0.76f, 0.33f);
    private static readonly Color COL_NEUTRAL = new Color(1.00f, 0.96f, 0.90f);
    private static readonly Color COL_COOL    = new Color(0.80f, 0.90f, 1.00f);

    // ──────────────────────────────────────────────────────────────────
    void Awake()
    {
        if (intensitySlider) { intensitySlider.minValue = 0f;   intensitySlider.maxValue = 5f;  }
        if (rangeSlider)     { rangeSlider    .minValue = 1f;   rangeSlider    .maxValue = 15f; }
        if (resizeSlider)    { resizeSlider   .minValue = 0.1f; resizeSlider   .maxValue = 3f;  }

        if (onOffToggle)     onOffToggle    .onValueChanged.AddListener(OnToggleChanged);
        if (intensitySlider) intensitySlider.onValueChanged.AddListener(OnIntensityChanged);
        if (rangeSlider)     rangeSlider    .onValueChanged.AddListener(OnRangeChanged);
        if (resizeSlider)    resizeSlider   .onValueChanged.AddListener(OnResizeChanged);

        if (warmButton)    warmButton   .onClick.AddListener(() => SetPresetColor(COL_WARM,    warmButton));
        if (neutralButton) neutralButton.onClick.AddListener(() => SetPresetColor(COL_NEUTRAL, neutralButton));
        if (coolButton)    coolButton   .onClick.AddListener(() => SetPresetColor(COL_COOL,    coolButton));

        if (moveButton)   moveButton  .onClick.AddListener(OnMoveClicked);
        if (changeButton) changeButton.onClick.AddListener(OnChangeClicked);
        if (deleteButton) deleteButton.onClick.AddListener(OnDeleteClicked);
        if (closeButton)  closeButton .onClick.AddListener(OnCloseClicked);

        gameObject.SetActive(false);
    }

    // ── Show / Hide ───────────────────────────────────────────────────

    public void Show(LightItem item)
    {
        CurrentItem = item;

        if (nameLabel) nameLabel.text = item.gameObject.name;

        Light l = item.GetLight();
        if (l != null)
        {
            if (onOffToggle)     onOffToggle    .SetIsOnWithoutNotify(l.enabled);
            if (intensitySlider) intensitySlider.SetValueWithoutNotify(l.intensity);
            if (rangeSlider)     rangeSlider    .SetValueWithoutNotify(l.range);
        }

        // Resize — based on current vs original scale
        float curScale = item.transform.localScale.x /
                         Mathf.Max(0.0001f, item.originalScale.x);
        if (resizeSlider) resizeSlider.SetValueWithoutNotify(curScale);

        RefreshLabels();
        HighlightClosestPreset(l);

        gameObject.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }

    public void Hide()
    {
        // Clear highlight directly — do NOT call Deselect() as it calls Hide() back
        if (CurrentItem != null) CurrentItem.ClearSelectionHighlight();
        CurrentItem = null;
        gameObject.SetActive(false);

        if (!LightPlacer.IsPlacementMode && !LightPlacer.IsMoveGhostMode)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }
    }

    // ── Sliders ───────────────────────────────────────────────────────

    void OnToggleChanged(bool on)
    {
        if (!IsValid()) return;
        CurrentItem.SetOn(on);
    }

    void OnIntensityChanged(float val)
    {
        if (!IsValid()) return;
        CurrentItem.SetIntensity(val);
        if (intensityLabel) intensityLabel.text = $"Intensity: {val:0.0}";
    }

    void OnRangeChanged(float val)
    {
        if (!IsValid()) return;
        CurrentItem.SetRange(val);
        if (rangeLabel) rangeLabel.text = $"Range: {val:0.0} m";
    }

    void OnResizeChanged(float val)
    {
        if (!IsValid()) return;
        CurrentItem.transform.localScale = CurrentItem.originalScale * val;

        // Re-ground after resize so bottom stays on the surface
        RegroundItem(CurrentItem);

        if (resizeLabel) resizeLabel.text = $"Size: {val:0.00}×";
    }

    static void RegroundItem(LightItem item)
    {
        if (item == null) return;

        switch (item.surface)
        {
            case LightItem.SurfaceType.Furniture:
                RegroundFurniture(item);
                break;

            case LightItem.SurfaceType.Floor:
                RegroundFloor(item.gameObject);
                break;

            case LightItem.SurfaceType.Ceiling:
                RegroundCeiling(item.gameObject);
                break;

            case LightItem.SurfaceType.Wall:
                RegroundWall(item.gameObject, item.mountNormal);
                break;
        }
    }

    // Floor: snap bottom edge to the surface directly below
    static void RegroundFloor(GameObject go)
    {
        float minY = float.MaxValue;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r.bounds.size.magnitude > 50f) continue;
            if (r.bounds.min.y < minY) minY = r.bounds.min.y;
        }
        if (minY == float.MaxValue) return;
        if (Physics.Raycast(go.transform.position + Vector3.up * 0.5f,
                            Vector3.down, out RaycastHit hit, 10f))
            go.transform.position += new Vector3(0f, hit.point.y - minY, 0f);
    }

    // Ceiling: raycast up to find ceiling, snap top edge flush
    static void RegroundCeiling(GameObject go)
    {
        if (!Physics.Raycast(go.transform.position, Vector3.up, out RaycastHit hit, 15f)) return;
        float maxY = float.MinValue;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r.bounds.size.magnitude > 50f) continue;
            if (r.bounds.max.y > maxY) maxY = r.bounds.max.y;
        }
        if (maxY == float.MinValue) return;
        go.transform.position += new Vector3(0f, hit.point.y - maxY, 0f);
    }

    // Wall: raycast toward wall using stored mount normal, re-push back face flush
    static void RegroundWall(GameObject go, Vector3 mountNormal)
    {
        if (mountNormal == Vector3.zero) return;
        Vector3 inward = -mountNormal.normalized;

        // Cast from model center toward the wall to find surface
        if (!Physics.Raycast(go.transform.position, inward, out RaycastHit hit, 5f)) return;

        // Measure how far the model's back face extends in the wall-normal direction
        float maxDot = float.MinValue;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r.bounds.size.magnitude > 50f) continue;
            Bounds b = r.bounds;
            // Check all 8 corners, find furthest along inward direction
            Vector3 c = b.center, e = b.extents;
            foreach (var corner in new[]
            {
                c + new Vector3(-e.x,-e.y,-e.z), c + new Vector3( e.x,-e.y,-e.z),
                c + new Vector3(-e.x, e.y,-e.z), c + new Vector3( e.x, e.y,-e.z),
                c + new Vector3(-e.x,-e.y, e.z), c + new Vector3( e.x,-e.y, e.z),
                c + new Vector3(-e.x, e.y, e.z), c + new Vector3( e.x, e.y, e.z),
            })
            {
                float d = Vector3.Dot(corner - go.transform.position, inward);
                if (d > maxDot) maxDot = d;
            }
        }
        if (maxDot == float.MinValue) return;

        // Shift so back face sits exactly on the wall
        float gap = hit.distance - maxDot;
        go.transform.position -= inward * gap;
    }

    // Furniture surface: find furniture's OWN mesh top, snap item bottom flush.
    // Uses a recursive walk that stops at child nodes which are placed items
    // (LightItem or FurnitureItem) so lamps/decorations already on the furniture
    // don't inflate topY and cause the resized light to float.
    static void RegroundFurniture(LightItem item)
    {
        if (item.transform.parent == null) return;

        float topY = float.MinValue;
        CollectFurnitureMeshTopY(item.transform.parent, item.transform.parent, item.transform, ref topY);
        if (topY == float.MinValue) return;

        float minY = float.MaxValue;
        foreach (var r in item.GetComponentsInChildren<Renderer>())
        {
            if (r.bounds.size.magnitude > 50f) continue;
            if (r.bounds.min.y < minY) minY = r.bounds.min.y;
        }
        if (minY == float.MaxValue) return;

        item.transform.position += new Vector3(0f, topY - minY, 0f);
    }

    // Recursively collects the highest renderer Y from the furniture's own mesh,
    // skipping any branch that belongs to a separately placed item.
    static void CollectFurnitureMeshTopY(Transform node, Transform root,
                                          Transform self, ref float topY)
    {
        // Stop descending into placed items that aren't the furniture root itself
        if (node != root)
        {
            if (node == self) return;                              // skip the light being resized
            if (node.GetComponent<LightItem>()     != null) return; // skip other placed lights
            if (node.GetComponent<FurnitureItem>() != null) return; // skip placed decorations
        }

        var r = node.GetComponent<Renderer>();
        if (r != null && r.bounds.size.magnitude <= 50f)
            if (r.bounds.max.y > topY) topY = r.bounds.max.y;

        for (int i = 0; i < node.childCount; i++)
            CollectFurnitureMeshTopY(node.GetChild(i), root, self, ref topY);
    }

    // ── Color presets ─────────────────────────────────────────────────

    void SetPresetColor(Color col, Button activeBtn)
    {
        if (!IsValid()) return;
        CurrentItem.SetColor(col);
        Button[] presets = { warmButton, neutralButton, coolButton };
        foreach (var b in presets)
        {
            if (b == null) continue;
            var img = b.GetComponent<Image>();
            if (img) img.color = (b == activeBtn)
                                 ? new Color(0.1f, 0.6f, 0.2f)
                                 : new Color(0.25f, 0.25f, 0.25f);
        }
    }

    // ── Move ──────────────────────────────────────────────────────────

    void OnMoveClicked()
    {
        if (!IsValid()) return;
        LightItem target = CurrentItem;

        target.ClearSelectionHighlight();
        CurrentItem = null;
        gameObject.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible   = false;

        if (placer) placer.BeginMoveLight(target);
    }

    // ── Change ────────────────────────────────────────────────────────

    void OnChangeClicked()
    {
        if (!IsValid()) return;
        LightItem target = CurrentItem;

        target.ClearSelectionHighlight();
        target.gameObject.SetActive(false);   // hide fixture while picking new one
        CurrentItem = null;
        gameObject.SetActive(false);

        if (menuUI) menuUI.OpenForChange(target);
    }

    // ── Delete ────────────────────────────────────────────────────────

    void OnDeleteClicked()
    {
        if (!IsValid()) return;
        LightItem toDelete = CurrentItem;
        CurrentItem = null;          // clear BEFORE DeleteSelf so Hide() loop can't trigger
        gameObject.SetActive(false);
        toDelete.DeleteSelf();
        if (!LightPlacer.IsPlacementMode && !LightPlacer.IsMoveGhostMode)
        { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
    }

    void OnCloseClicked()
    {
        Hide();
    }

    // ── Helpers ───────────────────────────────────────────────────────

    void RefreshLabels()
    {
        if (intensitySlider && intensityLabel)
            intensityLabel.text = $"Intensity: {intensitySlider.value:0.0}";
        if (rangeSlider && rangeLabel)
            rangeLabel.text = $"Range: {rangeSlider.value:0.0} m";
        if (resizeSlider && resizeLabel)
            resizeLabel.text = $"Size: {resizeSlider.value:0.00}×";
    }

    void HighlightClosestPreset(Light l)
    {
        if (l == null) return;
        Color c = l.color;
        float dW = ColorDistance(c, COL_WARM);
        float dN = ColorDistance(c, COL_NEUTRAL);
        float dC = ColorDistance(c, COL_COOL);
        float min = Mathf.Min(dW, dN, dC);
        Button closest = (min == dW) ? warmButton : (min == dN) ? neutralButton : coolButton;
        SetPresetColor(c, closest);
    }

    static float ColorDistance(Color a, Color b)
        => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

    bool IsValid() => CurrentItem != null && CurrentItem.gameObject != null;
}