using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class RoomDecorEditUI : MonoBehaviour
{
    [Header("References")]
    public RoomDecorationPlacer placer;
    public RoomDecorationMenuUI menuUI;

    [Header("Labels")]
    public TextMeshProUGUI nameLabel;
    public TextMeshProUGUI rotLabel;
    public TextMeshProUGUI sizeLabel;

    [Header("Sliders")]
    public Slider rotateSlider;
    public Slider resizeSlider;

    [Header("Buttons")]
    public Button changeButton;
    public Button moveButton;
    public Button deleteButton;
    public Button closeButton;

    public RoomDecorItem CurrentItem { get; set; }

    private float _baseYRot;
    private float _floorY;

    void Awake()
    {
        if (rotateSlider) { rotateSlider.minValue = 0f;   rotateSlider.maxValue = 360f; }
        if (resizeSlider) { resizeSlider.minValue = 0.1f; resizeSlider.maxValue = 3f;   }

        if (rotateSlider) rotateSlider.onValueChanged.AddListener(OnRotateChanged);
        if (resizeSlider) resizeSlider.onValueChanged.AddListener(OnResizeChanged);

        if (changeButton) changeButton.onClick.AddListener(OnChangeClicked);
        if (moveButton)   moveButton  .onClick.AddListener(OnMoveClicked);
        if (deleteButton) deleteButton.onClick.AddListener(OnDeleteClicked);
        if (closeButton)  closeButton .onClick.AddListener(OnCloseClicked);

        gameObject.SetActive(false);
    }

    public void Show(RoomDecorItem item)
    {
        CurrentItem = item;
        _baseYRot   = item.transform.eulerAngles.y;
        _floorY     = GetModelBottomY(item.gameObject);

        if (nameLabel) nameLabel.text = item.gameObject.name;

        float curScale = item.transform.localScale.x /
                         Mathf.Max(0.0001f, item.originalScale.x);

        SetNoNotify(rotateSlider, _baseYRot % 360f);
        SetNoNotify(resizeSlider, curScale);

        RefreshLabels();
        gameObject.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }

    public void Hide()
    {
        if (CurrentItem != null) CurrentItem.ClearSelectionHighlight();
        CurrentItem = null;
        gameObject.SetActive(false);

        if (!RoomDecorationPlacer.IsPlacementMode)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }
    }

    void OnRotateChanged(float val)
    {
        if (!IsValid()) return;
        Vector3 e = CurrentItem.transform.eulerAngles;
        e.y = val;
        CurrentItem.transform.eulerAngles = e;
        if (rotLabel) rotLabel.text = $"Rotate: {val:0}°";
    }

    void OnResizeChanged(float val)
    {
        if (!IsValid()) return;
        CurrentItem.transform.localScale = CurrentItem.originalScale * val;
        RegroundCurrentItem();
        if (sizeLabel) sizeLabel.text = $"Size: {val:0.00}×";
    }

    void OnChangeClicked()
    {
        if (!IsValid()) return;
        RoomDecorItem target = CurrentItem;
        target.ClearSelectionHighlight();
        CurrentItem = null;
        gameObject.SetActive(false);
        if (menuUI) menuUI.OpenForChange(target);
    }

    void OnMoveClicked()
    {
        if (!IsValid()) return;
        RoomDecorItem target = CurrentItem;
        target.ClearSelectionHighlight();
        CurrentItem = null;
        gameObject.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible   = false;
        if (placer) placer.BeginMoveRoomDecor(target);
    }

    void OnDeleteClicked()
    {
        if (!IsValid()) return;
        CurrentItem.DeleteSelf();
        CurrentItem = null;
        gameObject.SetActive(false);
        if (!RoomDecorationPlacer.IsPlacementMode)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }
    }

    void OnCloseClicked()
    {
        if (CurrentItem != null) CurrentItem.Deselect();
        else Hide();
    }

    void RegroundCurrentItem()
    {
        if (!IsValid()) return;
        float minY = float.MaxValue;
        foreach (var r in CurrentItem.GetComponentsInChildren<Renderer>())
        {
            if (r.bounds.size.magnitude > 50f) continue;
            if (r.bounds.min.y < minY) minY = r.bounds.min.y;
        }
        if (minY == float.MaxValue) return;
        CurrentItem.transform.position += new Vector3(0f, _floorY - minY, 0f);
    }

    static float GetModelBottomY(GameObject go)
    {
        float minY = float.MaxValue;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r.bounds.size.magnitude > 50f) continue;
            if (r.bounds.min.y < minY) minY = r.bounds.min.y;
        }
        return minY == float.MaxValue ? 0f : minY;
    }

    bool IsValid() => CurrentItem != null && CurrentItem.gameObject != null;

    void RefreshLabels()
    {
        if (rotLabel  && rotateSlider) rotLabel .text = $"Rotate: {rotateSlider.value:0}°";
        if (sizeLabel && resizeSlider) sizeLabel.text = $"Size: {resizeSlider.value:0.00}×";
    }

    static void SetNoNotify(Slider s, float val) { if (s) s.SetValueWithoutNotify(val); }
}