using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class FurniturePlacer : MonoBehaviour
{
    [Header("Furniture Catalogue")]
    public List<FurnitureCategory> categories = new List<FurnitureCategory>();

    [Header("Scene References")]
    public Transform furnitureContainer;

    public static bool IsPlacementMode    { get; private set; } = false;
    public static bool IsPinpointMode     { get; private set; } = false;
    public static bool IsMoveGhostMode    { get; private set; } = false;

    // True when ghost is parked at pinpoint position waiting for confirm click
    private bool _pinpointGhostActive = false;

    public static System.Action                OnPlacementStarted;
    public static System.Action                OnPlacementCancelled;
    public static System.Action<FurnitureItem> OnFurniturePlaced;
    public static System.Action<bool>          OnPinpointChanged;

    private FurnitureEntry _pendingEntry;
    private GameObject     _ghost;
    private bool           _ghostValid;
    private FurnitureItem  _replaceTarget;

    // Move ghost — the item being repositioned
    private FurnitureItem  _moveTarget;

    private bool       _hasPinpoint = false;
    private Vector3    _pinpointWorld;
    private GameObject _pinpointMarker;

    public readonly List<GameObject> _placed = new List<GameObject>();

    // ──────────────────────────────────────────────────────────────────
    void Update()
    {
        if (IsPinpointMode)   { HandlePinpointInput(); return; }
        if (IsMoveGhostMode)  { HandleMoveGhost();     return; }
        if (!IsPlacementMode) return;

        UpdateGhost();

        if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
        { CancelPlacement(); return; }

        if (Input.GetMouseButtonDown(0))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            if (_ghostValid) DoPlace();
        }
    }

    // ── Pinpoint ──────────────────────────────────────────────────────

    public void EnterPinpointMode()
    {
        IsPinpointMode  = true;
        IsPlacementMode = false;
        DestroyGhost();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }

    void HandlePinpointInput()
    {
        if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
        { IsPinpointMode = false; RelockCursor(); return; }

        if (!Input.GetMouseButtonDown(0)) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 300f)) return;
        if (hit.collider.gameObject.name != "FloorCollider") return;

        _hasPinpoint   = true;
        _pinpointWorld = hit.point;
        PlacePinpointMarker(hit.point);
        IsPinpointMode = false;
        RelockCursor();
        OnPinpointChanged?.Invoke(true);
    }

    void PlacePinpointMarker(Vector3 pos)
    {
        if (_pinpointMarker != null) Destroy(_pinpointMarker);
        _pinpointMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        _pinpointMarker.name = "__PinpointMarker__";
        _pinpointMarker.transform.position   = pos + Vector3.up * 0.02f;
        _pinpointMarker.transform.localScale  = new Vector3(0.3f, 0.05f, 0.3f);
        Destroy(_pinpointMarker.GetComponent<Collider>());
        var mat = new Material(Shader.Find("Standard"));
        mat.color = new Color(1f, 0.9f, 0f);
        mat.SetColor("_EmissionColor", new Color(1f, 0.85f, 0f) * 1.5f);
        mat.EnableKeyword("_EMISSION");
        _pinpointMarker.GetComponent<Renderer>().material = mat;
    }

    public void ClearPinpoint()
    {
        _hasPinpoint = false;
        if (_pinpointMarker != null) { Destroy(_pinpointMarker); _pinpointMarker = null; }
        OnPinpointChanged?.Invoke(false);
    }

    // ── Move ghost mode ───────────────────────────────────────────────
    /// Called by FurnitureEditUI Move button.
    /// Hides the real model and spawns a ghost — same as initial placement.
    /// Left-click = confirm new position. Right-click/Escape = cancel.
    public void BeginMoveGhost(FurnitureItem target)
    {
        _moveTarget    = target;
        IsMoveGhostMode = true;

        // Hide real model while ghost is shown
        target.gameObject.SetActive(false);

        // Build ghost from the same prefab, matching current size and rotation
        DestroyGhost();
        _ghost = Instantiate(target.sourceEntry.prefab);
        _ghost.name = "__MoveGhost__";
        _ghost.transform.localScale = target.transform.localScale;   // match resized scale
        _ghost.transform.rotation   = target.transform.rotation;     // match current rotation
        foreach (var col in _ghost.GetComponentsInChildren<Collider>()) col.enabled = false;
        MakeTransparent(_ghost, 0.4f);
        _ghostValid = false;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible   = false;

        Debug.Log($"[FurniturePlacer] Move ghost started for '{target.gameObject.name}'");
    }

    void HandleMoveGhost()
    {
        // Cancel — restore original position
        if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
        {
            DestroyGhost();
            IsMoveGhostMode = false;
            if (_moveTarget != null)
            {
                _moveTarget.gameObject.SetActive(true);
                _moveTarget.ExitMoveMode();
                _moveTarget.OnMoveCompleted();   // reselects and reopens panel
            }
            _moveTarget = null;
            return;
        }

        // Update ghost position only — keep scale and rotation set at BeginMoveGhost
        if (CenterFloorRaycast(out RaycastHit hit))
        {
            _ghost.SetActive(true);
            _ghost.transform.position = hit.point;
            GroundToFloor(_ghost, hit.point.y);
            _ghostValid = true;
        }
        else
        {
            _ghost.SetActive(false);
            _ghostValid = false;
        }

        // Confirm placement
        if (Input.GetMouseButtonDown(0))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            if (!_ghostValid) return;

            if (CenterFloorRaycast(out RaycastHit placeHit))
            {
                DestroyGhost();
                IsMoveGhostMode = false;

                // Move real model to new position
                _moveTarget.gameObject.SetActive(true);
                _moveTarget.transform.position = placeHit.point;
                GroundToFloor(_moveTarget.gameObject, placeHit.point.y);

                // Rebuild selection collider to match new grounded position
                RebuildSelectionCollider(_moveTarget.gameObject);

                _moveTarget.ExitMoveMode();
                _moveTarget.OnMoveCompleted();   // reselects and reopens panel

                Debug.Log($"[FurniturePlacer] Moved '{_moveTarget.gameObject.name}' to {placeHit.point}");
                _moveTarget = null;
            }
        }
    }

    // ── Standard placement ────────────────────────────────────────────

    /// <summary>
    /// Instantly places a model at an exact world position/rotation.
    /// Used by FurnitureMenuUI for live swap and by SaveManager on load.
    /// No ghost, no cursor change.
    /// </summary>
    public void PlaceDirectly(FurnitureEntry entry, Vector3 worldPos, Quaternion worldRot)
    {
        GameObject go = Instantiate(entry.prefab, worldPos, worldRot);
        go.name = entry.label;

        var rotFix = go.GetComponent<PlacementRotationOffset>();
        if (rotFix != null)
            go.transform.Rotate(rotFix.eulerOffset, Space.World);

        if (furnitureContainer != null)
            go.transform.SetParent(furnitureContainer, worldPositionStays: true);

        GroundToFloor(go, 0f);
        AddSelectionCollider(go);

        FurnitureItem item = go.AddComponent<FurnitureItem>();
        item.originalScale = go.transform.localScale;
        item.sourceEntry   = entry;
        // FIX: assign a stable instanceId so any appliances/decorations/lights
        // placed on this piece can reference it as a parent during save/load.
        item.instanceId    = System.Guid.NewGuid().ToString();

        _placed.Add(go);
        OnFurniturePlaced?.Invoke(item);

        Debug.Log($"[FurniturePlacer] PlaceDirectly '{entry.label}' at {worldPos}");
    }

    public void BeginPlacement(FurnitureEntry entry, FurnitureItem replaceTarget = null)
    {
        _pendingEntry  = entry;
        _replaceTarget = replaceTarget;

        DestroyGhost();
        CreateGhost(entry.prefab);
        IsPlacementMode = true;
        OnPlacementStarted?.Invoke();

        if (_hasPinpoint)
        {
            // Park ghost at pinpoint — player sees it there and clicks to confirm
            _pinpointGhostActive = true;
            _ghost.transform.position = _pinpointWorld;
            GroundToFloor(_ghost, _pinpointWorld.y);
            _ghost.SetActive(true);
            _ghostValid = true;
            // Keep cursor free so player can click the confirm button or scene
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible   = true;
        }
        else
        {
            _pinpointGhostActive = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible   = false;
        }
    }

    void DoPlace()
    {
        Vector3 placePos;

        if (_pinpointGhostActive)
        {
            placePos = _pinpointWorld;
        }
        else
        {
            if (!CenterFloorRaycast(out RaycastHit hit)) return;
            placePos = hit.point;
        }

        PlaceAtPoint(placePos, _pendingEntry, _replaceTarget,
                     clearPinpoint: _pinpointGhostActive);
        _pinpointGhostActive = false;
        DestroyGhost();
        IsPlacementMode = false;
        if (!_pinpointGhostActive) RelockCursor();
        // cursor already free when pinpoint ghost was active — leave it free
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }

    void PlaceAtPoint(Vector3 floorPoint, FurnitureEntry entry,
                      FurnitureItem replaceTarget, bool clearPinpoint)
    {
        // Use ghost position (floorPoint). For a swap, keep the old rotation but NOT the old position —
        // the ghost shows where the player wants the new model to appear.
        Vector3    spawnPos = floorPoint;
        Quaternion spawnRot = replaceTarget != null ? replaceTarget.transform.rotation
                                                    : entry.prefab.transform.rotation;

        if (replaceTarget != null && replaceTarget.gameObject != null)
        {
            _placed.Remove(replaceTarget.gameObject);
            Destroy(replaceTarget.gameObject);
        }

        GameObject go = Instantiate(entry.prefab, spawnPos, spawnRot);
        go.name = entry.label;

        // Apply per-prefab rotation correction if the component exists
        var rotFix = go.GetComponent<PlacementRotationOffset>();
        if (rotFix != null)
            go.transform.Rotate(rotFix.eulerOffset, Space.World);

        if (furnitureContainer != null)
            go.transform.SetParent(furnitureContainer, worldPositionStays: true);

        GroundToFloor(go, floorPoint.y);
        AddSelectionCollider(go);

        FurnitureItem item = go.AddComponent<FurnitureItem>();
        item.originalScale = go.transform.localScale;
        item.sourceEntry   = entry;
        // FIX: assign a stable instanceId so any appliances/decorations/lights
        // placed on this piece can reference it as a parent during save/load.
        item.instanceId    = System.Guid.NewGuid().ToString();

        _placed.Add(go);
        if (clearPinpoint) ClearPinpoint();
        _replaceTarget = null;
        OnFurniturePlaced?.Invoke(item);

        Debug.Log($"[FurniturePlacer] Placed '{entry.label}' pos={go.transform.position} scale={go.transform.localScale}");
    }

    public void CancelPlacement()
    {
        IsPlacementMode      = false;
        _pinpointGhostActive = false;
        if (_replaceTarget != null && _replaceTarget.gameObject != null)
            _replaceTarget.RestoreFromChange();
        _replaceTarget = null;
        DestroyGhost();
        OnPlacementCancelled?.Invoke();
        RelockCursor();
    }

    public void ClearAll()
    {
        foreach (var go in _placed) if (go) Destroy(go);
        _placed.Clear();
        ClearPinpoint();
    }

    // ── Collider helpers ──────────────────────────────────────────────

    static void AddSelectionCollider(GameObject go)
    {
        var existing = go.GetComponent<Collider>();
        if (existing != null) Destroy(existing);

        Bounds b = new Bounds(); bool has = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r.bounds.size.magnitude > 50f) continue;
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!has) return;

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = go.transform.InverseTransformPoint(b.center);
        box.size   = new Vector3(
            b.size.x / go.transform.lossyScale.x,
            b.size.y / go.transform.lossyScale.y,
            b.size.z / go.transform.lossyScale.z);
    }

    static void RebuildSelectionCollider(GameObject go)
    {
        var existing = go.GetComponent<BoxCollider>();
        if (existing != null) Destroy(existing);
        AddSelectionCollider(go);
    }

    // ── Ground ────────────────────────────────────────────────────────

    static void GroundToFloor(GameObject go, float floorY)
    {
        float minY = float.MaxValue;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r.bounds.size.magnitude > 50f) continue;
            if (r.bounds.min.y < minY) minY = r.bounds.min.y;
        }
        if (minY == float.MaxValue) return;
        go.transform.position += new Vector3(0f, floorY - minY, 0f);
    }

    // ── Ghost ─────────────────────────────────────────────────────────

    void CreateGhost(GameObject prefab)
    {
        _ghost = Instantiate(prefab);
        _ghost.name = "__FurnitureGhost__";
        foreach (var col in _ghost.GetComponentsInChildren<Collider>()) col.enabled = false;
        MakeTransparent(_ghost, 0.4f);
        _ghostValid = false;
    }

    void UpdateGhost()
    {
        if (_ghost == null) return;

        if (_pinpointGhostActive)
        {
            // Ghost stays fixed at pinpoint — don't move it with screen center ray
            _ghost.SetActive(true);
            _ghostValid = true;
            return;
        }

        if (CenterFloorRaycast(out RaycastHit hit))
        {
            _ghost.SetActive(true);
            _ghost.transform.position = hit.point;
            _ghost.transform.rotation = _pendingEntry.prefab.transform.rotation;
            GroundToFloor(_ghost, hit.point.y);
            _ghostValid = true;
        }
        else { _ghost.SetActive(false); _ghostValid = false; }
    }

    void DestroyGhost() { if (_ghost) { Destroy(_ghost); _ghost = null; } _ghostValid = false; }

    // ── Helpers ───────────────────────────────────────────────────────

    static bool CenterFloorRaycast(out RaycastHit hit)
    {
        if (Camera.main == null) { hit = default; return false; }
        Ray ray = Camera.main.ScreenPointToRay(
            new Vector3(Screen.width * .5f, Screen.height * .5f, 0));
        if (Physics.Raycast(ray, out hit, 150f))
            if (hit.collider.gameObject.name == "FloorCollider") return true;
        hit = default; return false;
    }

    static void RelockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible   = false;
    }

    static void MakeTransparent(GameObject root, float alpha)
    {
        foreach (var rend in root.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = rend.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = new Material(mats[i]);
                m.SetFloat("_Mode", 3);
                m.SetInt("_SrcBlend",  (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend",  (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON");
                m.EnableKeyword("_ALPHABLEND_ON");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = 3000;
                Color c = m.color; c.a = alpha; m.color = c;
                mats[i] = m;
            }
            rend.materials = mats;
        }
    }
}