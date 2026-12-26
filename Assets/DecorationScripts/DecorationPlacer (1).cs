using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class RoomDecorationPlacer : MonoBehaviour
{
    [Header("Light Catalogue")]
    public List<RoomDecorationCategory> categories = new List<RoomDecorationCategory>();

    [Header("Scene References")]
    public Transform   roomDecorContainer;
    public MeshBuilder meshBuilder;

    public static bool IsPlacementMode  { get; private set; } = false;
    public static bool IsPinpointMode   { get; private set; } = false;
    public static bool IsMoveGhostMode  { get; private set; } = false;
    // True for the rest of the frame after a pinpoint click — stops FurnitureItem reacting
    public static bool ClickConsumedThisFrame { get; private set; } = false;

    public static System.Action               OnPlacementStarted;
    public static System.Action               OnPlacementCancelled;
    public static System.Action<RoomDecorItem>    OnRoomDecorItemPlaced;
    public static System.Action<bool>         OnPinpointChanged;

    private RoomDecorationEntry _pendingEntry;
    private GameObject _ghost;
    private bool       _ghostValid;

    private RoomDecorItem.SurfaceType _ghostSurface;
    private Transform             _ghostFurnitureHit;
    private RoomDecorItem             _moveTarget;

    // Pinpoint
    private bool       _hasPinpoint = false;
    private Vector3    _pinpointWorld;
    private Vector3    _pinpointNormal;
    private Transform  _pinpointFurniture;  // non-null if pinpoint landed on furniture
    private GameObject _pinpointMarker;

    // ──────────────────────────────────────────────────────────────────
    void Update()
    {
        ClickConsumedThisFrame = false;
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

        if (!SurfaceRaycast(out RaycastHit hit)) return;

        bool onFurniture = IsFurnitureHit(hit);

        // Just use exactly where the ray hit and the normal at that point.
        // The furniture MeshCollider is accurate — no adjustments needed.
        Vector3 pinPos    = hit.point;
        Vector3 pinNormal = hit.normal;

        _hasPinpoint         = true;
        _pinpointWorld       = pinPos;
        _pinpointNormal      = pinNormal;
        _pinpointFurniture   = onFurniture ? hit.collider.transform : null;
        PlacePinpointMarker(pinPos, pinNormal);
        ClickConsumedThisFrame = true;   // block FurnitureItem from reacting this frame
        IsPinpointMode  = false;
        RelockCursor();
        OnPinpointChanged?.Invoke(true);
    }

    void PlacePinpointMarker(Vector3 pos, Vector3 normal)
    {
        if (_pinpointMarker != null) Destroy(_pinpointMarker);
        _pinpointMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        _pinpointMarker.name = "__DecorPinpoint__";

        // Place exactly at hit point — tiny fixed offset only to prevent z-fighting
        _pinpointMarker.transform.position = pos + normal * 0.005f;

        // Orient flat against the surface
        Vector3 perp = Mathf.Abs(normal.y) < 0.99f ? Vector3.up : Vector3.forward;
        _pinpointMarker.transform.rotation = Quaternion.LookRotation(
            Vector3.Cross(normal, perp).normalized, normal);

        _pinpointMarker.transform.localScale = new Vector3(0.25f, 0.005f, 0.25f);

        Destroy(_pinpointMarker.GetComponent<Collider>());
        var mat = new Material(Shader.Find("Standard"));
        mat.color = new Color(1f, 0.85f, 0f);
        mat.SetColor("_EmissionColor", new Color(1f, 0.8f, 0f) * 1.5f);
        mat.EnableKeyword("_EMISSION");
        _pinpointMarker.GetComponent<Renderer>().material = mat;

        // If on furniture, parent marker to furniture so it moves with it
        if (_pinpointFurniture != null)
            _pinpointMarker.transform.SetParent(_pinpointFurniture, worldPositionStays: true);
    }

    public void ClearPinpoint()
    {
        _hasPinpoint       = false;
        _pinpointFurniture = null;
        if (_pinpointMarker != null) { Destroy(_pinpointMarker); _pinpointMarker = null; }
        OnPinpointChanged?.Invoke(false);
    }

    // ── Public API ────────────────────────────────────────────────────

    public void BeginPlacement(RoomDecorationEntry entry)
    {
        _pendingEntry = entry;

        // If pinpoint is set — place immediately at marked spot
        if (_hasPinpoint)
        {
            RoomDecorItem.SurfaceType surface   = _pinpointFurniture != null
                                              ? RoomDecorItem.SurfaceType.Furniture
                                              : PlacementTypeToSurface(entry.placementType);
            Quaternion            rot       = OrientToSurface(_pinpointNormal, entry);
            Transform             furParent = _pinpointFurniture;
            SpawnRoomDecor(entry, _pinpointWorld, _pinpointNormal, rot, surface, furParent);
            ClearPinpoint();
            return;
        }

        DestroyGhost();
        CreateGhost(entry.prefab);
        IsPlacementMode = true;
        OnPlacementStarted?.Invoke();
        // Do NOT lock cursor — player aims via screen-centre ray while cursor stays free
        // Locking caused the open-menu button to need a double-click to register
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }

    void HandleMoveGhost()
    {
        if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
        {
            DestroyGhost();
            IsMoveGhostMode = false;
            if (_moveTarget != null)
            {
                _moveTarget.gameObject.SetActive(true);
                _moveTarget.OnMoveCompleted();
            }
            _moveTarget = null;
            return;
        }

        if (_ghost != null && SurfaceRaycast(out RaycastHit hit))
        {
            _ghost.SetActive(true);
            _ghost.transform.position = hit.point;
            ApplySurfaceOffset(_ghost, hit.point, hit.normal, ClassifySurface(hit.normal));
            _ghostValid = true;
        }
        else if (_ghost != null) { _ghost.SetActive(false); _ghostValid = false; }

        if (Input.GetMouseButtonDown(0))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            if (!_ghostValid || !SurfaceRaycast(out RaycastHit placeHit)) return;

            RoomDecorItem.SurfaceType surface = IsFurnitureHit(placeHit)
                                              ? RoomDecorItem.SurfaceType.Furniture
                                              : PlacementTypeToSurface(_moveTarget.sourceEntry.placementType);
            Quaternion rot = OrientToSurface(placeHit.normal, _moveTarget.sourceEntry);
            Transform furParent = IsFurnitureHit(placeHit) ? placeHit.collider.transform : null;

            DestroyGhost();
            IsMoveGhostMode = false;

            _moveTarget.gameObject.SetActive(true);
            _moveTarget.transform.position = placeHit.point;
            _moveTarget.transform.rotation = rot;

            if (furParent != null)
                _moveTarget.transform.SetParent(furParent, worldPositionStays: true);
            else if (roomDecorContainer != null)
                _moveTarget.transform.SetParent(roomDecorContainer, worldPositionStays: true);

            ApplySurfaceOffset(_moveTarget.gameObject, placeHit.point, placeHit.normal, surface);
            RebuildSelectionCollider(_moveTarget.gameObject);
            _moveTarget.surface = surface;
            _moveTarget.attachedToFurniture = furParent != null;
            _moveTarget.OnMoveCompleted();
            _moveTarget = null;
        }
    }

    static void RebuildSelectionCollider(GameObject go)
    {
        var existing = go.GetComponent<BoxCollider>();
        if (existing != null) Destroy(existing);
        AddSelectionCollider(go);
    }

    public void BeginMoveRoomDecor(RoomDecorItem target)
    {
        _moveTarget = target;
        IsMoveGhostMode = true;
        target.gameObject.SetActive(false);

        DestroyGhost();
        _ghost = Instantiate(target.sourceEntry.prefab);
        _ghost.name = "__DecorMoveGhost__";
        _ghost.transform.localScale = target.transform.localScale;
        _ghost.transform.rotation   = target.transform.rotation;
        foreach (var col in _ghost.GetComponentsInChildren<Collider>()) col.enabled = false;
        foreach (var l   in _ghost.GetComponentsInChildren<Light>())    l.enabled   = false;
        MakeTransparent(_ghost, 0.4f);
        _ghostValid = false;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible   = false;
        Debug.Log($"[RoomDecorationPlacer] Move ghost started for '{target.gameObject.name}'");
    }

    public void CancelPlacement()
    {
        IsPlacementMode = false;
        DestroyGhost();
        OnPlacementCancelled?.Invoke();
        RelockCursor();
    }

    public void PlaceDirectly(RoomDecorationEntry entry, Vector3 worldPos, Quaternion worldRot,
                              RoomDecorItem.SurfaceType surface, Transform furnitureParent = null)
    {
        SpawnRoomDecor(entry, worldPos, Vector3.up, worldRot, surface, furnitureParent);
    }

    public void ClearAll()
    {
        var items = FindObjectsOfType<RoomDecorItem>();
        foreach (var item in items)
        {
            if (item != null && item.gameObject != null)
                Destroy(item.gameObject);
        }
        ClearPinpoint();
    }

    // ── Ghost ─────────────────────────────────────────────────────────

    void CreateGhost(GameObject prefab)
    {
        _ghost = Instantiate(prefab);
        _ghost.name = "__DecorGhost__";
        foreach (var col in _ghost.GetComponentsInChildren<Collider>()) col.enabled = false;
        foreach (var l   in _ghost.GetComponentsInChildren<Light>())    l.enabled   = false;
        MakeTransparent(_ghost, 0.45f);
        _ghostValid = false;
    }

    void UpdateGhost()
    {
        if (_ghost == null) return;

        if (SurfaceRaycast(out RaycastHit hit))
        {
            _ghost.SetActive(true);
            _ghostSurface      = IsFurnitureHit(hit)
                                 ? RoomDecorItem.SurfaceType.Furniture
                                 : PlacementTypeToSurface(_pendingEntry.placementType);
            _ghostFurnitureHit = IsFurnitureHit(hit) ? hit.collider.transform : null;

            _ghost.transform.rotation = OrientToSurface(hit.normal, _pendingEntry);
            _ghost.transform.position = hit.point;
            ApplySurfaceOffset(_ghost, hit.point, hit.normal, _ghostSurface);

            _ghostValid = true;
        }
        else
        {
            _ghost.SetActive(false);
            _ghostValid = false;
        }
    }

    void DestroyGhost() { if (_ghost) { Destroy(_ghost); _ghost = null; } _ghostValid = false; }

    // ── Placement ─────────────────────────────────────────────────────

    void DoPlace()
    {
        if (!SurfaceRaycast(out RaycastHit hit)) return;

        RoomDecorItem.SurfaceType surface   = IsFurnitureHit(hit)
                                              ? RoomDecorItem.SurfaceType.Furniture
                                              : PlacementTypeToSurface(_pendingEntry.placementType);
        Quaternion            rot       = OrientToSurface(hit.normal, _pendingEntry);
        Transform             furParent = IsFurnitureHit(hit) ? hit.collider.transform : null;

        DestroyGhost();
        IsPlacementMode = false;
        SpawnRoomDecor(_pendingEntry, hit.point, hit.normal, rot, surface, furParent);
        // Leave cursor unlocked — menu stays open, player can pick another model
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }

    void SpawnRoomDecor(RoomDecorationEntry entry, Vector3 hitPos, Vector3 hitNormal, Quaternion rot,
                    RoomDecorItem.SurfaceType surface, Transform furnitureParent)
    {
        GameObject go = Instantiate(entry.prefab, hitPos, rot);
        go.name = entry.label;

        if (furnitureParent != null)
            go.transform.SetParent(furnitureParent, worldPositionStays: true);
        else if (roomDecorContainer != null)
            go.transform.SetParent(roomDecorContainer, worldPositionStays: true);

        // Shift so model edge is flush with the surface
        ApplySurfaceOffset(go, hitPos, hitNormal, surface);

        AddSelectionCollider(go);

        RoomDecorItem item = go.AddComponent<RoomDecorItem>();
        item.sourceEntry         = entry;
        item.originalScale       = go.transform.localScale;
        item.surface             = surface;
        item.mountNormal         = hitNormal;
        item.attachedToFurniture = furnitureParent != null;

        OnRoomDecorItemPlaced?.Invoke(item);
        Debug.Log($"[RoomDecorationPlacer] Placed '{entry.label}' surface={surface} finalPos={go.transform.position}");
    }

    // ── Surface offset ────────────────────────────────────────────────
    // Floor/Furniture : bottom of model sits ON the surface  (raise up)
    // Ceiling         : TOP of model sits ON the ceiling     (shift down so lamp hangs)
    // Wall            : no Y offset — rotation handles flush alignment

    // Measures how far below/above the pivot the mesh extents are,
    // WITHOUT relying on world-space bounds timing.
    // Returns (bottomOffset, topOffset, halfDepth) relative to pivot.
    static void GetPivotOffsets(GameObject go,
                                out float belowPivot,  // positive = bottom is this far below pivot
                                out float abovePivot,  // positive = top is this far above pivot
                                out float halfDepth)   // half-depth along Z for wall push
    {
        belowPivot = 0f; abovePivot = 0f; halfDepth = 0f;
        bool has = false;
        float minY = float.MaxValue, maxY = float.MinValue;
        float minZ = float.MaxValue, maxZ = float.MinValue;

        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            // Use localBounds transformed by the child's local-to-root matrix
            // so we are in the root GO's local space — no world-space timing issues
            Matrix4x4 m = go.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
            Bounds lb = r.localBounds;
            // 8 corners of the local bounds
            Vector3[] corners = new Vector3[8];
            Vector3 c = lb.center, e = lb.extents;
            corners[0] = m.MultiplyPoint3x4(c + new Vector3(-e.x,-e.y,-e.z));
            corners[1] = m.MultiplyPoint3x4(c + new Vector3( e.x,-e.y,-e.z));
            corners[2] = m.MultiplyPoint3x4(c + new Vector3(-e.x, e.y,-e.z));
            corners[3] = m.MultiplyPoint3x4(c + new Vector3( e.x, e.y,-e.z));
            corners[4] = m.MultiplyPoint3x4(c + new Vector3(-e.x,-e.y, e.z));
            corners[5] = m.MultiplyPoint3x4(c + new Vector3( e.x,-e.y, e.z));
            corners[6] = m.MultiplyPoint3x4(c + new Vector3(-e.x, e.y, e.z));
            corners[7] = m.MultiplyPoint3x4(c + new Vector3( e.x, e.y, e.z));

            foreach (var pt in corners)
            {
                if (pt.y < minY) minY = pt.y;
                if (pt.y > maxY) maxY = pt.y;
                if (pt.z < minZ) minZ = pt.z;
                if (pt.z > maxZ) maxZ = pt.z;
            }
            has = true;
        }
        if (!has) return;

        // In root local space: pivot is at (0,0,0)
        belowPivot = -minY;           // how far bottom is below pivot (positive number)
        abovePivot =  maxY;           // how far top is above pivot
        halfDepth  = (maxZ - minZ) * 0.5f;
    }

    void ApplySurfaceOffset(GameObject go, Vector3 hitPos, Vector3 wallNormal, RoomDecorItem.SurfaceType surface)
    {
        GetPivotOffsets(go, out float belowPivot, out float abovePivot, out float halfDepth);

        switch (surface)
        {
            case RoomDecorItem.SurfaceType.Floor:
            case RoomDecorItem.SurfaceType.Furniture:
                // hitPos is exactly where the ray hit the surface.
                // Shift lamp so its bottom sits at that Y.
                float minY = float.MaxValue;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    if (r.bounds.size.magnitude > 50f) continue;
                    if (r.bounds.min.y < minY) minY = r.bounds.min.y;
                }
                if (minY < float.MaxValue)
                    go.transform.position += new Vector3(0f, hitPos.y - minY, 0f);
                break;

            case RoomDecorItem.SurfaceType.Ceiling:
                // After -90° X rotation, local Z now points downward.
                // halfDepth (measured along local Z) = half the painting's thickness.
                // Shift pivot down so the back face sits exactly on the ceiling surface.
                go.transform.position = new Vector3(hitPos.x,
                                                    hitPos.y - halfDepth * go.transform.lossyScale.z,
                                                    hitPos.z);
                break;

            case RoomDecorItem.SurfaceType.Wall:
                // Model keeps its prefab rotation (upright), so local Z doesn't face the wall.
                // Measure the back-face depth in world space along the wall normal instead.
                // Find how far each corner of the bounds extends toward the wall (-wallNormal dir),
                // then shift so the back face sits exactly at hitPos.
                Vector3 norm   = wallNormal.normalized;
                float   minDot = float.MaxValue;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    if (r.bounds.size.magnitude > 50f) continue;
                    Bounds wb = r.bounds;
                    Vector3 wc = wb.center, we = wb.extents;
                    foreach (var corner in new[]
                    {
                        wc + new Vector3(-we.x,-we.y,-we.z), wc + new Vector3( we.x,-we.y,-we.z),
                        wc + new Vector3(-we.x, we.y,-we.z), wc + new Vector3( we.x, we.y,-we.z),
                        wc + new Vector3(-we.x,-we.y, we.z), wc + new Vector3( we.x,-we.y, we.z),
                        wc + new Vector3(-we.x, we.y, we.z), wc + new Vector3( we.x, we.y, we.z),
                    })
                    {
                        float d = Vector3.Dot(corner, norm);
                        if (d < minDot) minDot = d;
                    }
                }
                if (minDot < float.MaxValue)
                {
                    // back face is at minDot along norm; we want it at hitPos along norm
                    float hitDot = Vector3.Dot(hitPos, norm);
                    go.transform.position += norm * (hitDot - minDot);
                }
                break;
        }
    }

    static Bounds GetBounds(GameObject go)
    {
        Bounds b = new Bounds(); bool has = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    // ── Surface detection ─────────────────────────────────────────────

    bool SurfaceRaycast(out RaycastHit hit)
    {
        if (Camera.main == null) { hit = default; return false; }
        Ray ray = Camera.main.ScreenPointToRay(
            new Vector3(Screen.width * .5f, Screen.height * .5f, 0));
        return Physics.Raycast(ray, out hit, 20f);
    }

    RoomDecorItem.SurfaceType ClassifySurface(Vector3 normal)
    {
        float y = normal.y;
        if (y > 0.7f)  return RoomDecorItem.SurfaceType.Floor;
        if (y < -0.7f) return RoomDecorItem.SurfaceType.Ceiling;
        return RoomDecorItem.SurfaceType.Wall;
    }

    bool IsFurnitureHit(RaycastHit hit)
    {
        if (hit.collider.gameObject.name == "FloorCollider") return false;
        if (hit.collider.gameObject == meshBuilder?.houseContainer) return false;
        return hit.collider is BoxCollider &&
               hit.collider.GetComponent<FurnitureItem>() != null;
    }

    // Maps declared placementType to the SurfaceType stored on the item
    static RoomDecorItem.SurfaceType PlacementTypeToSurface(RoomDecorationPlacementType type)
    {
        switch (type)
        {
            case RoomDecorationPlacementType.Wall:    return RoomDecorItem.SurfaceType.Wall;
            case RoomDecorationPlacementType.Ceiling: return RoomDecorItem.SurfaceType.Ceiling;
            default:                                  return RoomDecorItem.SurfaceType.Floor;
        }
    }

    // Use the declared placementType on the entry — not runtime normal detection.
    // Wall: keep prefab rotation (floor-placed rotation = correct wall orientation).
    // Ceiling: tilt -90° X so model lays flat facing down.
    // Floor: keep prefab rotation.
    Quaternion OrientToSurface(Vector3 hitNormal, RoomDecorationEntry entry)
    {
        switch (entry.placementType)
        {
            case RoomDecorationPlacementType.Ceiling:
                return Quaternion.Euler(-90f, entry.prefab.transform.rotation.eulerAngles.y, 0f);

            case RoomDecorationPlacementType.Wall:
                // Y comes from the wall normal so the model faces outward on all four walls.
                // prefabEuler.x is e.g. -90° (makes model lay flat); adding 180° flips the
                // face from inward to outward without touching the tilt the artist set.
                // +180° on Z corrects the upside-down orientation (steering-wheel flip).
                float wallY = Mathf.Atan2(-hitNormal.x, -hitNormal.z) * Mathf.Rad2Deg;
                Vector3 prefabEuler = entry.prefab.transform.rotation.eulerAngles;
                return Quaternion.Euler(prefabEuler.x + 180f, wallY, prefabEuler.z + 180f);

            default: // Floor
                return entry.prefab.transform.rotation;
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────

    static void AddSelectionCollider(GameObject go)
    {
        var existing = go.GetComponent<Collider>();
        if (existing != null) Destroy(existing);

        Bounds b = new Bounds(); bool has = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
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