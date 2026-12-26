using UnityEngine;
using UnityEngine.EventSystems;

public class FurnitureItem : MonoBehaviour
{
    [HideInInspector] public Vector3        originalScale;
    [HideInInspector] public FurnitureEntry sourceEntry;
    public string instanceId;

    void Awake()
    {
        if (string.IsNullOrEmpty(instanceId))
            instanceId = System.Guid.NewGuid().ToString();
    }

    public bool IsMoveMode { get; private set; } = false;

    private FurnitureEditUI      _editUI;
    private static FurnitureItem _selected;
    private bool                 _highlighted = false;

    // Store renderer + its original materials together so order never mismatches
    private struct RendererMats
    {
        public Renderer  rend;
        public Material[] origMats;
    }
    private RendererMats[] _cache;

    // ──────────────────────────────────────────────────────────────────
    void Start()
    {
        _editUI = FindAnyObjectByType<FurnitureEditUI>(FindObjectsInactive.Include);
        if (_editUI == null)
            Debug.LogError("[FurnitureItem] FurnitureEditUI not found.");

        CacheMaterials();
    }

    void Update()
    {
        if (FurniturePlacer.IsPlacementMode      ||
            FurniturePlacer.IsPinpointMode      ||
            FurniturePlacer.IsMoveGhostMode     ||
            LightPlacer.IsPlacementMode         ||
            LightPlacer.IsPinpointMode          ||
            LightPlacer.ClickConsumedThisFrame) return;

        if (IsMoveMode) return;

        if (Input.GetMouseButtonDown(0))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 200f))
            {
                if (hit.collider.gameObject == gameObject)
                {
                    if (_selected == this) Deselect();   // click again → close
                    else                  Select();
                }
            }
        }
    }

    // ── Material cache ────────────────────────────────────────────────
    // Called once at Start and again after a Move so materials are fresh.

    public void CacheMaterials()
    {
        var renderers = GetComponentsInChildren<Renderer>();
        _cache = new RendererMats[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            // r.materials returns *new* instances every call — store them once
            Material[] mats  = renderers[i].materials;
            Material[] copies = new Material[mats.Length];
            for (int j = 0; j < mats.Length; j++)
                copies[j] = new Material(mats[j]);   // deep copy

            _cache[i] = new RendererMats { rend = renderers[i], origMats = copies };
        }
        _highlighted = false;
    }

    public void ApplySelectionHighlight()
    {
        if (_highlighted) return;
        _highlighted = true;

        foreach (var entry in _cache)
        {
            if (entry.rend == null) continue;
            Material[] mats = entry.rend.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                mats[i].SetFloat("_Mode", 3);
                mats[i].SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mats[i].SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mats[i].SetInt("_ZWrite", 0);
                mats[i].EnableKeyword("_ALPHABLEND_ON");
                mats[i].renderQueue = 3000;
                Color c = mats[i].color;
                c.r *= 0.4f; c.g *= 0.6f;
                c.b  = Mathf.Max(c.b, 0.9f);
                c.a  = 0.6f;
                mats[i].color = c;
            }
            entry.rend.materials = mats;
        }
    }

    public void ClearSelectionHighlight()
    {
        if (!_highlighted) return;
        _highlighted = false;

        // Restore using the stored renderer references directly
        foreach (var entry in _cache)
        {
            if (entry.rend == null) continue;
            // Assign fresh copies so we don't hand back shared references
            Material[] restore = new Material[entry.origMats.Length];
            for (int i = 0; i < entry.origMats.Length; i++)
                restore[i] = new Material(entry.origMats[i]);
            entry.rend.materials = restore;
        }
    }

    // ── Public API ────────────────────────────────────────────────────

    public void Select()
    {
        if (_selected != null && _selected != this) _selected.Deselect();
        _selected = this;
        ApplySelectionHighlight();
        if (_editUI) _editUI.Show(this);
    }

    public void Deselect()
    {
        if (_selected == this) _selected = null;
        ClearSelectionHighlight();
        if (_editUI && _editUI.CurrentItem == this) _editUI.Hide();
    }

    public void EnterMoveMode()  { IsMoveMode = true; }
    public void ExitMoveMode()   { IsMoveMode = false; }

    public void OnMoveCompleted()
    {
        IsMoveMode = false;
        CacheMaterials();   // re-cache after move (position changed, materials may differ)
        Select();
    }

    public void RestoreFromChange()
    {
        gameObject.SetActive(true);
    }

    public void DeleteSelf()
    {
        if (_selected == this) _selected = null;
        ClearSelectionHighlight();
        if (_editUI && _editUI.CurrentItem == this) _editUI.Hide();
        Destroy(gameObject);
    }

    public static void DeselectAll()
    {
        if (_selected != null) _selected.Deselect();
    }
}