using UnityEngine;
using UnityEngine.EventSystems;

// NOTE: PlacementRotationOffset is NOT used by any door script.
// Door rotation is computed from wall direction in DoorPlacerUI.SpawnDoor().
// Remove PlacementRotationOffset from all door prefabs — it has no effect.
//
// DOOR PREFAB HIERARCHY REQUIRED FOR ANIMATION:
//   DoorRoot            <- prefab root  (no Animator here)
//     HingePivot        <- Animator here, using shared DoorAnimatorController
//       DoorMesh        <- your mesh children go here
//
// To reuse animation on a new door model:
//   1. Build the hierarchy above.
//   2. Assign the same DoorAnimatorController to HingePivot's Animator.
//   3. Set HingePivot's local position to the hinge edge (not the door centre).
//   4. No new clips or states needed.
public class DoorMarker : MonoBehaviour
{
    // ── Line data ──────────────────────────────────────────────────────
    [HideInInspector] public LineData   lineData;
    [HideInInspector] public Vector3    worldA;
    [HideInInspector] public Vector3    worldB;
    [HideInInspector] public Vector3    wallNorm;
    [HideInInspector] public float      doorHeight;

    // ── Placed state ───────────────────────────────────────────────────
    [HideInInspector] public GameObject placedPrefab;
    [HideInInspector] public bool       isPlaced;
    [HideInInspector] public float      savedDoorHeight = -1f;
    [HideInInspector] public float      savedDoorWidth  = -1f;
    [HideInInspector] public GameObject savedModel;

    // ── Hinge (kept so DoorPlacerUI.OnPlace() still compiles) ─────────
    [HideInInspector] public Vector3    hingePoint;

    // ── Animation ─────────────────────────────────────────────────────
    private bool      _isOpen    = false;
    private Animator  _animator;                 // found on HingePivot child

    // Clip names — must match exactly what you named them in the Animator
    private const string CLIP_OPEN  = "door_open";
    private const string CLIP_CLOSE = "door_close";

    // ── References ────────────────────────────────────────────────────
    private DoorPlacerUI      _ui;
    private static DoorMarker _selected;

    // ──────────────────────────────────────────────────────────────────
    void Start()
    {
        _ui = FindAnyObjectByType<DoorPlacerUI>(FindObjectsInactive.Include);
    }

    void Update()
    {
        // ── Furniture mode isolation ───────────────────────────────
        if (FurniturePlacer.IsPlacementMode) return;
        // ──────────────────────────────────────────────────────────

        HandleInput();
    }

    // ── Input ──────────────────────────────────────────────────────────
    void HandleInput()
    {
        if (!Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1)) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 200f)) return;

        bool hitMarker = hit.collider.gameObject == gameObject;
        bool hitDoor   = placedPrefab != null &&
                         hit.collider.transform.IsChildOf(placedPrefab.transform);

        if (!hitMarker && !hitDoor) return;

        if (Input.GetMouseButtonDown(1) && isPlaced)
            ToggleDoor();
        else if (Input.GetMouseButtonDown(0))
            Select();
    }

    // ── Toggle door open / close ───────────────────────────────────────
    public void ToggleDoor()
    {
        if (_animator == null)
        {
            Debug.LogWarning("[DoorMarker] No Animator found on HingePivot. " +
                             "Make sure HingePivot has an Animator component.");
            return;
        }

        _isOpen = !_isOpen;
        _animator.Play(_isOpen ? CLIP_OPEN : CLIP_CLOSE);
        SetDoorColliders(!_isOpen);
    }

    // ── Called by DoorPlacerUI after placing — finds the Animator ─────
    // Searches the whole placed prefab for an Animator (expected on HingePivot).
    // Required prefab hierarchy:
    //   DoorRoot
    //     HingePivot  <- Animator with DoorAnimatorController
    //       DoorMesh
    public void RecordBasePose()
    {
        if (placedPrefab == null) return;

        _animator = placedPrefab.GetComponentInChildren<Animator>();

        if (_animator == null)
            Debug.LogWarning("[DoorMarker] Animator not found inside placed door prefab. " +
                             "Add an Animator component to the HingePivot child and assign " +
                             "DoorAnimatorController to it. See the comment at the top of " +
                             "DoorMarker.cs for the required prefab hierarchy.");
        else if (!_animator.runtimeAnimatorController)
            Debug.LogWarning("[DoorMarker] Animator found on '" + _animator.name + "' but " +
                             "no Animator Controller is assigned. Drag DoorAnimatorController " +
                             "onto the Animator's Controller field in the Inspector.");

        _isOpen = false;
        SetDoorColliders(true);
    }

    // ── Selection ─────────────────────────────────────────────────────
    public void Select()
    {
        if (_selected != null && _selected != this) _selected.Deselect();
        _selected = this;
        var r = GetComponent<Renderer>();
        if (r) r.material.color = new Color(1f, 0.8f, 0f, 0.5f);
        if (_ui) _ui.Show(this);
    }

    public void Deselect()
    {
        var r = GetComponent<Renderer>();
        if (r) r.material.color = new Color(0.1f, 0.9f, 0.2f, 0.4f);
    }

    public void DeleteMarker()
    {
        if (_selected == this) _selected = null;
        if (placedPrefab) Destroy(placedPrefab);
        Destroy(gameObject);
    }

    // ── Colliders ─────────────────────────────────────────────────────
    void SetDoorColliders(bool enabled)
    {
        if (placedPrefab == null) return;
        foreach (var col in placedPrefab.GetComponentsInChildren<Collider>())
            col.enabled = enabled;
    }
}