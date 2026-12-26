using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Added at runtime to every placed light fixture.
/// Click to open RoomDecorEditUI.
/// Tracks whether it is parented to a furniture piece.
/// </summary>
public class RoomDecorItem : MonoBehaviour
{
    [HideInInspector] public RoomDecorationEntry  sourceEntry;
    [HideInInspector] public Vector3      originalScale;
    [HideInInspector] public SurfaceType surface;        // how it was placed
    [HideInInspector] public bool        attachedToFurniture = false;
    [HideInInspector] public Vector3      mountNormal;   // surface normal at placement — used for wall reground
    public string instanceId;

    void Awake()
    {
        if (string.IsNullOrEmpty(instanceId))
            instanceId = System.Guid.NewGuid().ToString();
    }

    public enum SurfaceType { Floor, Wall, Ceiling, Furniture }

    // ── Internals ─────────────────────────────────────────────────────
    private RoomDecorEditUI      _editUI;
    private static RoomDecorItem _selected;

    private bool          _highlighted = false;

    private struct RendererMats
    {
        public Renderer   rend;
        public Material[] origMats;
    }
    private RendererMats[] _cache;

    // ──────────────────────────────────────────────────────────────────
    void Start()
    {
        _editUI = FindAnyObjectByType<RoomDecorEditUI>(FindObjectsInactive.Include);

        if (_editUI == null)
            Debug.LogError("[RoomDecorItem] RoomDecorEditUI not found in scene.");

        CacheMaterials();
    }

    void Update()
    {
        if (RoomDecorationPlacer.IsPlacementMode) return;

        if (Input.GetMouseButtonDown(0))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 200f))
            {
                if (hit.collider.gameObject == gameObject)
                {
                    if (_selected == this) Deselect();
                    else                  Select();
                }
            }
        }
    }



    // ── Selection ─────────────────────────────────────────────────────

    public void Select()
    {
        if (_selected != null && _selected != this) _selected.Deselect();
        _selected = this;
        ApplyHighlight();
        if (_editUI) _editUI.Show(this);
    }

    public void Deselect()
    {
        if (_selected == this) _selected = null;
        ClearHighlight();
        // Only call Hide if panel still points at us — avoids circular call
        if (_editUI != null && _editUI.CurrentItem == this)
        {
            _editUI.CurrentItem = null;   // break the loop first
            _editUI.Hide();
        }
    }

    public void OnMoveCompleted()
    {
        CacheMaterials();
        Select();
    }

    public void ClearSelectionHighlight() => ClearHighlight();

    public void DeleteSelf()
    {
        if (_selected == this) _selected = null;
        if (_editUI && _editUI.CurrentItem == this) _editUI.Hide();
        Destroy(gameObject);
    }

    public static void DeselectAll()
    {
        if (_selected != null) _selected.Deselect();
    }

    // ── Highlight ─────────────────────────────────────────────────────

    public void CacheMaterials()
    {
        var renderers = GetComponentsInChildren<Renderer>();
        _cache = new RendererMats[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] mats   = renderers[i].materials;
            Material[] copies = new Material[mats.Length];
            for (int j = 0; j < mats.Length; j++)
                copies[j] = new Material(mats[j]);
            _cache[i] = new RendererMats { rend = renderers[i], origMats = copies };
        }
        _highlighted = false;
    }

    void ApplyHighlight()
    {
        if (_highlighted) return;
        _highlighted = true;
        foreach (var e in _cache)
        {
            if (e.rend == null) continue;
            Material[] mats = e.rend.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                mats[i].SetFloat("_Mode", 3);
                mats[i].SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mats[i].SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mats[i].SetInt("_ZWrite", 0);
                mats[i].EnableKeyword("_ALPHABLEND_ON");
                mats[i].renderQueue = 3000;
                Color c = mats[i].color;
                c.r = Mathf.Max(c.r, 0.9f); c.g = Mathf.Max(c.g, 0.8f); c.b *= 0.3f; c.a = 0.65f;
                mats[i].color = c;
            }
            e.rend.materials = mats;
        }
    }

    void ClearHighlight()
    {
        if (!_highlighted) return;
        _highlighted = false;
        foreach (var e in _cache)
        {
            if (e.rend == null) continue;
            Material[] restore = new Material[e.origMats.Length];
            for (int i = 0; i < e.origMats.Length; i++)
                restore[i] = new Material(e.origMats[i]);
            e.rend.materials = restore;
        }
    }
}