using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class FurnitureEditUI : MonoBehaviour
{
    [Header("References")]
    public FurniturePlacer  placer;
    public FurnitureMenuUI  menuUI;
    public DecorationMenuUI     decorationMenu;
    public FurnitureLightMenuUI    furnitureLightMenu;     // drag FurnitureLightMenuPanel here
    public FurnitureApplianceMenuUI furnitureApplianceMenu; // drag FurnitureApplianceMenuPanel here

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
    public Button decorateButton;
    public Button placeLightButton;     // "Place Light" — opens FurnitureLightMenuUI
    public Button placeApplianceButton;  // "Place Appliance" — opens FurnitureApplianceMenuUI
    public Button deleteButton;
    public Button closeButton;

    public FurnitureItem CurrentItem { get; private set; }

    private float _baseYRot;
    private float _floorY;

    void Awake()
    {
        if (rotateSlider) { rotateSlider.minValue = 0f;   rotateSlider.maxValue = 360f; }
        if (resizeSlider) { resizeSlider.minValue = 0.1f; resizeSlider.maxValue = 3f;   }

        if (rotateSlider) rotateSlider.onValueChanged.AddListener(OnRotateChanged);
        if (resizeSlider) resizeSlider.onValueChanged.AddListener(OnResizeChanged);

        if (changeButton)    changeButton   .onClick.AddListener(OnChangeClicked);
        if (moveButton)      moveButton     .onClick.AddListener(OnMoveClicked);
        if (decorateButton)  decorateButton .onClick.AddListener(OnDecorateClicked);
        if (placeLightButton)    placeLightButton    .onClick.AddListener(OnPlaceLightClicked);
        if (placeApplianceButton) placeApplianceButton.onClick.AddListener(OnPlaceApplianceClicked);
        if (deleteButton)    deleteButton   .onClick.AddListener(OnDeleteClicked);
        if (closeButton)     closeButton    .onClick.AddListener(OnCloseClicked);

        gameObject.SetActive(false);
    }

    // ── Show / Hide ───────────────────────────────────────────────────

    public void Show(FurnitureItem item)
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
        if (CurrentItem != null)
            CurrentItem.ClearSelectionHighlight();

        CurrentItem = null;
        gameObject.SetActive(false);

        if (!FurniturePlacer.IsPlacementMode)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }
    }

    // ── Sliders ───────────────────────────────────────────────────────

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

    // ── Buttons ───────────────────────────────────────────────────────

    void OnChangeClicked()
    {
        if (!IsValid()) return;
        FurnitureItem target = CurrentItem;
        target.ClearSelectionHighlight();

        // Hand the target to the menu — it will do an instant in-place swap
        // via PlaceDirectly when the player picks a new card. No ghost needed.
        CurrentItem = null;
        gameObject.SetActive(false);

        if (menuUI) menuUI.OpenForChange(target);
    }

    void OnMoveClicked()
    {
        if (!IsValid()) return;
        FurnitureItem target = CurrentItem;
        target.ClearSelectionHighlight();
        target.EnterMoveMode();
        CurrentItem = null;
        gameObject.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible   = false;
        if (placer) placer.BeginMoveGhost(target);
    }

    void OnDecorateClicked()
    {
        if (!IsValid()) return;
        if (decorationMenu == null) { Debug.LogWarning("[FurnitureEditUI] DecorationMenuUI not assigned."); return; }
        decorationMenu.OpenForFurniture(CurrentItem);
    }

    void OnPlaceLightClicked()
    {
        if (!IsValid()) return;
        if (furnitureLightMenu == null) { Debug.LogWarning("[FurnitureEditUI] FurnitureLightMenuUI not assigned."); return; }
        furnitureLightMenu.OpenForFurniture(CurrentItem);
    }

    void OnPlaceApplianceClicked()
    {
        if (!IsValid()) return;
        if (furnitureApplianceMenu == null) { Debug.LogWarning("[FurnitureEditUI] FurnitureApplianceMenuUI not assigned."); return; }
        furnitureApplianceMenu.OpenForFurniture(CurrentItem);
    }

    void OnDeleteClicked()
    {
        if (!IsValid()) return;
        CurrentItem.DeleteSelf();
        CurrentItem = null;
        gameObject.SetActive(false);

        if (!FurniturePlacer.IsPlacementMode)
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

    // ── Helpers ───────────────────────────────────────────────────────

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

    static void SetNoNotify(Slider s, float val)
    {
        if (s) s.SetValueWithoutNotify(val);
    }
}