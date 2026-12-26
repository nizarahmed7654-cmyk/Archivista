using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Added at runtime to every placed light fixture.
/// Click to open LightEditUI.
/// Tracks whether it is parented to a furniture piece.
/// </summary>
public class LightItem : MonoBehaviour
{
    [HideInInspector] public LightEntry  sourceEntry;
    [HideInInspector] public FurnitureLightEntry furnitureLightEntry; // set when placed via FurnitureLightMenuUI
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
    private Light            _light;
    private LightEditUI      _editUI;
    private static LightItem _selected;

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
        _light = GetComponentInChildren<Light>();

        if (_light == null)
        {
            // No BulbPoint set up — auto-create a light at the top of the model
            GameObject bulb = new GameObject("BulbPoint_Auto");
            bulb.transform.SetParent(transform, false);

            // Position at the visual top of the mesh
            float topY = float.MinValue;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r.bounds.size.magnitude > 50f) continue;
                if (r.bounds.max.y > topY) topY = r.bounds.max.y;
            }
            // Convert world topY to local Y
            float localTopY = topY == float.MinValue
                ? 0.5f
                : transform.InverseTransformPoint(new Vector3(0f, topY, 0f)).y;
            bulb.transform.localPosition = new Vector3(0f, localTopY * 0.85f, 0f);

            _light           = bulb.AddComponent<Light>();
            _light.type      = LightType.Point;
            _light.intensity = 1.5f;
            _light.range     = 5f;
            _light.color     = new Color(1f, 0.9f, 0.7f);   // warm white default

            Debug.Log($"[LightItem] Auto-added Light to '{gameObject.name}' at local Y={bulb.transform.localPosition.y:F2}");
        }

        _editUI = FindAnyObjectByType<LightEditUI>(FindObjectsInactive.Include);

        if (_editUI == null)
            Debug.LogError("[LightItem] LightEditUI not found in scene.");

        CacheMaterials();
    }

    void Update()
    {
        if (LightPlacer.IsPlacementMode) return;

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

    // ── Light control ─────────────────────────────────────────────────

    public Light GetLight() => _light;

    public bool IsOn => _light != null && _light.enabled;

    public void SetOn(bool on)
    {
        if (_light) _light.enabled = on;
    }

    public void SetIntensity(float v)  { if (_light) _light.intensity = v; }
    public void SetRange(float v)      { if (_light) _light.range     = v; }
    public void SetColor(Color c)      { if (_light) _light.color     = c; }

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