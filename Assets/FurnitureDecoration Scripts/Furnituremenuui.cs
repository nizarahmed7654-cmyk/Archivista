using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class FurnitureMenuUI : MonoBehaviour
{
    [Header("References")]
    public FurniturePlacer     placer;
    public GameObject          menuPanel;
    public Button              openMenuButton;

    [Header("Pinpoint")]
    public Button              pinpointButton;
    public TextMeshProUGUI     pinpointStatusText;

    [Header("Dropdown + Scroll List")]
    public TMP_Dropdown        categoryDropdown;
    public Transform           modelListContainer;   // Content inside ScrollRect — GridLayoutGroup lives here
    public Button              closeMenuButton;

    [Header("Placement Hint (optional)")]
    public TextMeshProUGUI     hintText;

    // ── Card appearance ───────────────────────────────────────────────
    // These match your dark theme colors
    static readonly Color CardBg         = new Color(0.063f, 0.067f, 0.125f, 1f); // R16 G17 B32
    static readonly Color CardBgActive   = new Color(0.388f, 0.400f, 0.945f, 0.14f); // indigo dim
    static readonly Color BorderNormal   = new Color(0.118f, 0.149f, 0.251f, 1f); // R30 G38 B64
    static readonly Color BorderActive   = new Color(0.388f, 0.400f, 0.945f, 1f); // indigo
    static readonly Color ThumbBg        = new Color(0.118f, 0.149f, 0.251f, 1f); // same as border
    static readonly Color LabelColor     = new Color(0.886f, 0.910f, 0.941f, 1f); // R226 G232 B240
    static readonly Color LabelMuted     = new Color(0.392f, 0.455f, 0.545f, 1f); // muted

    // Card dimensions — must match GridLayoutGroup Cell Size in Inspector
    const float CARD_W = 82f;
    const float CARD_H = 92f;
    const float THUMB_H_RATIO = 0.65f; // top 65% = image, bottom 35% = label

    private FurnitureItem _changeTarget;        // the item being swapped (set while menu is open for change)
    private FurnitureItem _lastSwapped;          // most recently placed swap (so we can swap AGAIN if another card is clicked)
    private int           _currentCategoryIndex = 0;
    private GameObject    _activeCard;

    // ─────────────────────────────────────────────────────────────────
    void Awake()
    {
        if (openMenuButton)   openMenuButton .onClick.AddListener(ToggleMenu);
        if (closeMenuButton)  closeMenuButton.onClick.AddListener(CloseMenu);
        if (pinpointButton)   pinpointButton .onClick.AddListener(OnPinpointClicked);
        if (categoryDropdown) categoryDropdown.onValueChanged.AddListener(OnCategoryChanged);

        FurniturePlacer.OnPlacementStarted   += HandlePlacementStarted;
        FurniturePlacer.OnPlacementCancelled += HandlePlacementCancelled;
        FurniturePlacer.OnFurniturePlaced    += HandleFurniturePlaced;
        FurniturePlacer.OnPinpointChanged    += HandlePinpointChanged;

        UpdatePinpointStatus(false);
        menuPanel.SetActive(false);
        if (hintText) hintText.gameObject.SetActive(false);
    }

    void Start() { BuildDropdown(); }

    void OnDestroy()
    {
        FurniturePlacer.OnPlacementStarted   -= HandlePlacementStarted;
        FurniturePlacer.OnPlacementCancelled -= HandlePlacementCancelled;
        FurniturePlacer.OnFurniturePlaced    -= HandleFurniturePlaced;
        FurniturePlacer.OnPinpointChanged    -= HandlePinpointChanged;
    }

    // ── Pinpoint ──────────────────────────────────────────────────────

    void OnPinpointClicked()
    {
        menuPanel.SetActive(false);
        placer.EnterPinpointMode();
        if (hintText)
        {
            hintText.gameObject.SetActive(true);
            hintText.text = "📍 Click the floor to mark spawn spot  |  Right-click to cancel";
        }
    }

    void HandlePinpointChanged(bool isSet)
    {
        UpdatePinpointStatus(isSet);
        if (hintText) hintText.gameObject.SetActive(false);
        if (isSet) OpenMenu();
    }

    void UpdatePinpointStatus(bool isSet)
    {
        if (pinpointStatusText == null) return;
        pinpointStatusText.text  = isSet ? "✔ Spot marked — pick a model below" : "No spot set";
        pinpointStatusText.color = isSet ? new Color(0.3f, 1f, 0.4f) : new Color(0.7f, 0.7f, 0.7f);
    }

    // ── Menu ──────────────────────────────────────────────────────────

    void ToggleMenu()
    {
        if (menuPanel.activeSelf) CloseMenu();
        else                      OpenMenu();
    }

    void OpenMenu()
    {
        _activeCard = null;
        menuPanel.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
        RefreshModelList(_currentCategoryIndex);
    }

    public void CloseMenu()
    {
        _changeTarget = null;
        _lastSwapped  = null;
        _activeCard   = null;
        menuPanel.SetActive(false);
    }

    public void OpenForChange(FurnitureItem target)
    {
        _changeTarget = target;
        _lastSwapped  = null;
        _activeCard   = null;
        menuPanel.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
        RefreshModelList(_currentCategoryIndex);
    }

    // ── Dropdown ──────────────────────────────────────────────────────

    void BuildDropdown()
    {
        if (categoryDropdown == null || placer == null) return;
        categoryDropdown.ClearOptions();
        var options = new List<string>();
        foreach (var cat in placer.categories) options.Add(cat.categoryName);
        categoryDropdown.AddOptions(options);
        categoryDropdown.value = 0;
        categoryDropdown.RefreshShownValue();
        _currentCategoryIndex = 0;
    }

    void OnCategoryChanged(int index)
    {
        _currentCategoryIndex = index;
        _activeCard = null;
        RefreshModelList(index);
    }

    // ── Model list — card grid ────────────────────────────────────────

    void RefreshModelList(int categoryIndex)
    {
        // Destroy old cards
        foreach (Transform child in modelListContainer)
            Destroy(child.gameObject);

        if (placer == null || placer.categories.Count == 0) return;
        if (categoryIndex < 0 || categoryIndex >= placer.categories.Count) return;

        foreach (var entry in placer.categories[categoryIndex].entries)
        {
            var cap  = entry;
            var card = BuildCard(entry.label, entry.thumbnail);
            card.transform.SetParent(modelListContainer, false);

            card.GetComponent<Button>().onClick.AddListener(() => OnModelPicked(cap, card));
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(modelListContainer as RectTransform);
    }

    // ── Card builder ──────────────────────────────────────────────────

    GameObject BuildCard(string label, Sprite thumbnail)
    {
        // ── Root card ──────────────────────────────────────────────────
        var card = new GameObject(label);
        var cardRT = card.AddComponent<RectTransform>();
        cardRT.sizeDelta = new Vector2(CARD_W, CARD_H);

        // Background image (dark, rounded via sprite if assigned)
        var cardImg = card.AddComponent<Image>();
        cardImg.color = CardBg;

        // Outline for border
        var outline = card.AddComponent<Outline>();
        outline.effectColor    = BorderNormal;
        outline.effectDistance = new Vector2(1f, -1f);
        outline.useGraphicAlpha = false;

        // Button
        var btn = card.AddComponent<Button>();
        btn.transition = Selectable.Transition.None; // script handles highlight

        // ── Thumbnail area (top 65%) ────────────────────────────────────
        var thumbGO = new GameObject("Thumb");
        thumbGO.transform.SetParent(card.transform, false);

        var thumbRT = thumbGO.AddComponent<RectTransform>();
        thumbRT.anchorMin        = new Vector2(0f, 1f - THUMB_H_RATIO);
        thumbRT.anchorMax        = Vector2.one;
        thumbRT.offsetMin        = new Vector2(6f,  4f);
        thumbRT.offsetMax        = new Vector2(-6f, -6f);

        var thumbImg = thumbGO.AddComponent<Image>();

        if (thumbnail != null)
        {
            // Real thumbnail assigned — show it
            thumbImg.sprite          = thumbnail;
            thumbImg.color           = Color.white;
            thumbImg.preserveAspect  = true;
        }
        else
        {
            // No thumbnail — show placeholder background + label initial
            thumbImg.color = ThumbBg;

            var fallback = new GameObject("Fallback");
            fallback.transform.SetParent(thumbGO.transform, false);
            var fRT = fallback.AddComponent<RectTransform>();
            fRT.anchorMin = Vector2.zero;
            fRT.anchorMax = Vector2.one;
            fRT.offsetMin = Vector2.zero;
            fRT.offsetMax = Vector2.zero;

            var fTmp = fallback.AddComponent<TextMeshProUGUI>();
            fTmp.text      = label.Length > 0 ? label[0].ToString().ToUpper() : "?";
            fTmp.fontSize  = 22f;
            fTmp.color     = LabelMuted;
            fTmp.alignment = TextAlignmentOptions.Center;
            fTmp.raycastTarget = false;
        }

        thumbImg.raycastTarget = false;

        // ── Label area (bottom 35%) ─────────────────────────────────────
        var lblGO = new GameObject("Label");
        lblGO.transform.SetParent(card.transform, false);

        var lblRT = lblGO.AddComponent<RectTransform>();
        lblRT.anchorMin  = new Vector2(0f, 0f);
        lblRT.anchorMax  = new Vector2(1f, 1f - THUMB_H_RATIO);
        lblRT.offsetMin  = new Vector2(4f,  3f);
        lblRT.offsetMax  = new Vector2(-4f, -2f);

        var lbl = lblGO.AddComponent<TextMeshProUGUI>();
        lbl.text               = label;
        lbl.fontSize           = 18f;
        lbl.color              = LabelColor;
        lbl.alignment          = TextAlignmentOptions.Center;
        lbl.overflowMode       = TextOverflowModes.Truncate;
        lbl.enableWordWrapping = true;
        lbl.raycastTarget      = false;

        return card;
    }

    // ── Highlight active card ─────────────────────────────────────────

    void SetCardActive(GameObject card, bool active)
    {
        var img     = card.GetComponent<Image>();
        var outline = card.GetComponent<Outline>();
        if (img)     img.color           = active ? CardBgActive   : CardBg;
        if (outline) outline.effectColor = active ? BorderActive   : BorderNormal;
    }

    // ── Model picked ──────────────────────────────────────────────────

    void OnModelPicked(FurnitureEntry entry, GameObject card)
    {
        if (_activeCard != null) SetCardActive(_activeCard, false);
        _activeCard = card;
        SetCardActive(_activeCard, true);

        if (_changeTarget != null || _lastSwapped != null)
        {
            // Determine the item to replace: first click uses _changeTarget,
            // subsequent clicks use _lastSwapped (the previously swapped-in item).
            FurnitureItem toReplace = _lastSwapped != null ? _lastSwapped : _changeTarget;

            // Capture transform so new model lands in exact same spot
            Vector3    oldPos   = toReplace.transform.position;
            Quaternion oldRot   = toReplace.transform.rotation;
            Vector3    oldScale = toReplace.transform.localScale;

            // Remove old model from placer list and destroy it
            placer._placed.Remove(toReplace.gameObject);
            UnityEngine.Object.Destroy(toReplace.gameObject);

            // Spawn new model at same position/rotation via PlaceDirectly,
            // then restore the old scale so any resize the player did is kept.
            placer.PlaceDirectly(entry, oldPos, oldRot);
            if (placer._placed.Count > 0)
            {
                var newGO = placer._placed[placer._placed.Count - 1];
                newGO.transform.localScale = oldScale;
                _lastSwapped = newGO.GetComponent<FurnitureItem>();
            }

            // _changeTarget consumed after first swap
            _changeTarget = null;
            return;
        }

        // Normal fresh placement
        placer.BeginPlacement(entry, null);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }

    // ── Placement events ──────────────────────────────────────────────

    void HandlePlacementStarted()
    {
        if (hintText)
        {
            hintText.gameObject.SetActive(true);
            hintText.text = "Look at floor + left-click to place  |  Right-click to cancel";
        }
    }

    void HandlePlacementCancelled()
    {
        if (hintText) hintText.gameObject.SetActive(false);
    }

    void HandleFurniturePlaced(FurnitureItem item)
    {
        if (hintText) hintText.gameObject.SetActive(false);
        UpdatePinpointStatus(false);
    }
}