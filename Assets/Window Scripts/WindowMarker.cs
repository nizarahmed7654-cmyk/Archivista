using UnityEngine;
using UnityEngine.EventSystems;

/// Attached to the blue transparent quad spawned on each window line.
public class WindowMarker : MonoBehaviour
{
    [HideInInspector] public LineData   lineData;
    [HideInInspector] public Vector3    worldA;
    [HideInInspector] public Vector3    worldB;
    [HideInInspector] public Vector3    wallNorm;
    [HideInInspector] public float      currentSill;
    [HideInInspector] public float      currentTop;
    [HideInInspector] public GameObject placedPrefab;
    [HideInInspector] public bool       isPlaced;

    [HideInInspector] public float      savedWinWidth    = -1f;
    [HideInInspector] public float      savedWinHeight   = -1f;
    [HideInInspector] public bool       savedIsDuplicate = false;
    [HideInInspector] public int        savedDupCount    = 2;
    [HideInInspector] public GameObject savedModel;

    private WindowPlacerUI      _ui;
    private static WindowMarker _selected;

    void Start()
    {
        _ui = FindAnyObjectByType<WindowPlacerUI>(FindObjectsInactive.Include);
    }

    void Update()
    {
        // ── Furniture mode isolation ───────────────────────────────
        if (FurniturePlacer.IsPlacementMode) return;
        // ──────────────────────────────────────────────────────────

        if (Input.GetMouseButtonDown(0))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 200f))
            {
                if (hit.collider.gameObject == gameObject)
                    Select();
            }
        }
    }

    public void Select()
    {
        if (_selected != null && _selected != this)
            _selected.Deselect();
        _selected = this;

        var r = GetComponent<Renderer>();
        if (r) r.material.color = new Color(1f, 0.6f, 0f, 0.5f);

        if (_ui) _ui.Show(this);
    }

    public void Deselect()
    {
        var r = GetComponent<Renderer>();
        if (r) r.material.color = new Color(0.2f, 0.5f, 1f, 0.4f);
        if (_ui) _ui.Hide();
    }

    public void DeleteMarker()
    {
        if (_selected == this) _selected = null;
        if (placedPrefab) Destroy(placedPrefab);
        Destroy(gameObject);
    }
}