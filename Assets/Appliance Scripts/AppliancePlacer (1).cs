using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class AppliancePlacer : MonoBehaviour
{
    [Header("Light Catalogue")]
    public List<ApplianceCategory> categories = new List<ApplianceCategory>();

    [Header("Scene References")]
    public Transform   applianceContainer;
    public MeshBuilder meshBuilder;

    public static bool IsPlacementMode  { get; private set; } = false;
    public static bool IsPinpointMode   { get; private set; } = false;
    public static bool IsMoveGhostMode  { get; private set; } = false;
    // True for the rest of the frame after a pinpoint click — stops FurnitureItem reacting
    public static bool ClickConsumedThisFrame { get; private set; } = false;

    public static System.Action               OnPlacementStarted;
    public static System.Action               OnPlacementCancelled;
    public static System.Action<ApplianceItem>    OnApplianceItemPlaced;
    public static System.Action<bool>         OnPinpointChanged;

    private ApplianceEntry _pendingEntry;
    private GameObject _ghost;
    private bool       _ghostValid;

    private ApplianceItem.SurfaceType _ghostSurface;
    private Transform             _ghostFurnitureHit;
    private ApplianceItem             _moveTarget;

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
        _pinpointMarker.name = "__AppliancePinpoint__";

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

    public void BeginPlacement(ApplianceEntry entry)
    {
        _pendingEntry = entry;

        // If pinpoint is set — place immediately at marked spot
        if (_hasPinpoint)
        {
            ApplianceItem.SurfaceType surface   = _pinpointFurniture != null
                                              ? ApplianceItem.SurfaceType.Furniture
                                              : ClassifySurface(_pinpointNormal);
            Quaternion            rot       = OrientToSurface(_pinpointNormal, entry);
            Transform             furParent = _pinpointFurniture;
            SpawnAppliance(entry, _pinpointWorld, _pinpointNormal, rot, surface, furParent);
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

            ApplianceItem.SurfaceType surface = ClassifySurface(placeHit.normal);
            Quaternion rot = OrientToSurface(placeHit.normal, _moveTarget.sourceEntry);
            Transform furParent = IsFurnitureHit(placeHit) ? placeHit.collider.transform : null;

            DestroyGhost();
            IsMoveGhostMode = false;

            _moveTarget.gameObject.SetActive(true);
            _moveTarget.transform.position = placeHit.point;
            _moveTarget.transform.rotation = rot;

            if (furParent != null)
                _moveTarget.transform.SetParent(furParent, worldPositionStays: true);
            else if (applianceContainer != null)
                _moveTarget.transform.SetParent(applianceContainer, worldPositionStays: true);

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

    public void BeginMoveAppliance(ApplianceItem target)
    {
        _moveTarget = target;
        IsMoveGhostMode = true;
        target.gameObject.SetActive(false);

        DestroyGhost();
        _ghost = Instantiate(target.sourceEntry.prefab);
        _ghost.name = "__ApplianceMoveGhost__";
        _ghost.transform.localScale = target.transform.localScale;
        _ghost.transform.rotation   = target.transform.rotation;
        foreach (var col in _ghost.GetComponentsInChildren<Collider>()) col.enabled = false;
        foreach (var l   in _ghost.GetComponentsInChildren<Light>())    l.enabled   = false;
        MakeTransparent(_ghost, 0.4f);
        _ghostValid = false;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible   = false;
        Debug.Log($"[AppliancePlacer] Move ghost started for '{target.gameObject.name}'");
    }

    public void CancelPlacement()
    {
        IsPlacementMode = false;
        DestroyGhost();
        OnPlacementCancelled?.Invoke();
        RelockCursor();
    }

    public void PlaceDirectly(ApplianceEntry entry, Vector3 worldPos, Quaternion worldRot,
                              ApplianceItem.SurfaceType surface, Transform furnitureParent = null)
    {
        SpawnAppliance(entry, worldPos, Vector3.up, worldRot, surface, furnitureParent);
    }

    public void ClearAll()
    {
        var items = FindObjectsOfType<ApplianceItem>();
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
        _ghost.name = "__ApplianceGhost__";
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
            _ghostSurface      = ClassifySurface(hit.normal);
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

        ApplianceItem.SurfaceType surface   = ClassifySurface(hit.normal);
        Quaternion            rot       = OrientToSurface(hit.normal, _pendingEntry);
        Transform             furParent = IsFurnitureHit(hit) ? hit.collider.transform : null;

        DestroyGhost();
        IsPlacementMode = false;
        SpawnAppliance(_pendingEntry, hit.point, hit.normal, rot, surface, furParent);
        // Leave cursor unlocked — menu stays open, player can pick another model
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }

    void SpawnAppliance(ApplianceEntry entry, Vector3 hitPos, Vector3 hitNormal, Quaternion rot,
                    ApplianceItem.SurfaceType surface, Transform furnitureParent)
    {
        GameObject go = Instantiate(entry.prefab, hitPos, rot);
        go.name = entry.label;

        if (furnitureParent != null)
            go.transform.SetParent(furnitureParent, worldPositionStays: true);
        else if (applianceContainer != null)
            go.transform.SetParent(applianceContainer, worldPositionStays: true);

        // Shift so model edge is flush with the surface
        ApplySurfaceOffset(go, hitPos, hitNormal, surface);

        AddSelectionCollider(go);

        ApplianceItem item = go.AddComponent<ApplianceItem>();
        item.sourceEntry         = entry;
        item.originalScale       = go.transform.localScale;
        item.surface             = surface;
        item.attachedToFurniture = furnitureParent != null;

        OnApplianceItemPlaced?.Invoke(item);
        Debug.Log($"[AppliancePlacer] Placed '{entry.label}' surface={surface} finalPos={go.transform.position}");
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

    void ApplySurfaceOffset(GameObject go, Vector3 hitPos, Vector3 wallNormal, ApplianceItem.SurfaceType surface)
    {
        GetPivotOffsets(go, out float belowPivot, out float abovePivot, out float halfDepth);

        switch (surface)
        {
            case ApplianceItem.SurfaceType.Floor:
            case ApplianceItem.SurfaceType.Furniture:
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

            case ApplianceItem.SurfaceType.Ceiling:
                // Place pivot so TOP of model is exactly at hitPos.y — lamp hangs down
                go.transform.position = new Vector3(hitPos.x,
                                                    hitPos.y - abovePivot * go.transform.lossyScale.y,
                                                    hitPos.z);
                break;

            case ApplianceItem.SurfaceType.Wall:
                // Push outward so front face is flush with wall surface
                Vector3 norm      = wallNormal.normalized;
                float   pushOut   = halfDepth * go.transform.lossyScale.z;
                go.transform.position = hitPos + norm * pushOut;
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

    ApplianceItem.SurfaceType ClassifySurface(Vector3 normal)
    {
        float y = normal.y;
        if (y > 0.7f)  return ApplianceItem.SurfaceType.Floor;
        if (y < -0.7f) return ApplianceItem.SurfaceType.Ceiling;
        return ApplianceItem.SurfaceType.Wall;
    }

    bool IsFurnitureHit(RaycastHit hit)
    {
        if (hit.collider.gameObject.name == "FloorCollider") return false;
        if (hit.collider.gameObject == meshBuilder?.houseContainer) return false;
        return hit.collider is BoxCollider &&
               hit.collider.GetComponent<FurnitureItem>() != null;
    }

    // Uses the placementType declared on the entry in the Inspector.
    // Wall: X+180 flips prefab from -90 to +90 (lays flat against wall).
    //       Y = wallY (from hit normal) + e.y (prefab's own Y offset).
    //       The e.y term is critical — it lets artists correct per-model face direction
    //       in the Inspector. e.g. if a cabinet face points along +X instead of +Z,
    //       set prefab Y = +90 and it will correctly offset wallY on every wall.
    //       Previously e.y was ignored, so changing prefab Y had no effect.
    // Ceiling: tilt -90° on X so model hangs flat against ceiling.
    // Floor / Furniture: keep prefab rotation as-is.
    // Any: falls through to runtime normal detection with the same per-surface logic.
    Quaternion OrientToSurface(Vector3 hitNormal, ApplianceEntry entry)
    {
        switch (entry.placementType)
        {
            case AppliancePlacementType.Wall:
            {
                float wallY = Mathf.Atan2(-hitNormal.x, -hitNormal.z) * Mathf.Rad2Deg;
                Vector3 e   = entry.prefab.transform.rotation.eulerAngles;
                return Quaternion.Euler(e.x + 180f, wallY + e.y, e.z);
            }

            case AppliancePlacementType.Ceiling:
                return Quaternion.Euler(-90f, entry.prefab.transform.rotation.eulerAngles.y, 0f);

            case AppliancePlacementType.Any:
                switch (ClassifySurface(hitNormal))
                {
                    case ApplianceItem.SurfaceType.Wall:
                    {
                        float wallY = Mathf.Atan2(-hitNormal.x, -hitNormal.z) * Mathf.Rad2Deg;
                        Vector3 e   = entry.prefab.transform.rotation.eulerAngles;
                        return Quaternion.Euler(e.x + 180f, wallY + e.y, e.z);
                    }
                    case ApplianceItem.SurfaceType.Ceiling:
                        return Quaternion.Euler(-90f, entry.prefab.transform.rotation.eulerAngles.y, 0f);
                    default:
                        return entry.prefab.transform.rotation;
                }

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