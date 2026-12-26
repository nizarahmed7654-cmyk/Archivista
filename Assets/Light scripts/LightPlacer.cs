using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class LightPlacer : MonoBehaviour
{
    [Header("Light Catalogue")]
    public List<LightCategory> categories = new List<LightCategory>();

    [Header("Scene References")]
    public Transform   lightContainer;
    public MeshBuilder meshBuilder;

    public static bool IsPlacementMode  { get; private set; } = false;
    public static bool IsPinpointMode   { get; private set; } = false;
    public static bool IsMoveGhostMode  { get; private set; } = false;
    // True for the rest of the frame after a pinpoint click — stops FurnitureItem reacting
    public static bool ClickConsumedThisFrame { get; private set; } = false;

    public static System.Action               OnPlacementStarted;
    public static System.Action               OnPlacementCancelled;
    public static System.Action<LightItem>    OnLightPlaced;
    public static System.Action<bool>         OnPinpointChanged;

    private LightEntry _pendingEntry;
    private GameObject _ghost;
    private bool       _ghostValid;

    private LightItem.SurfaceType _ghostSurface;
    private Transform             _ghostFurnitureHit;
    private LightItem             _moveTarget;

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
        _pinpointMarker.name = "__LightPinpointMarker__";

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

    public void BeginPlacement(LightEntry entry)
    {
        _pendingEntry = entry;

        // If pinpoint is set — place immediately at marked spot
        if (_hasPinpoint)
        {
            LightItem.SurfaceType surface   = _pinpointFurniture != null
                                              ? LightItem.SurfaceType.Furniture
                                              : ClassifySurface(_pinpointNormal);
            Quaternion            rot       = OrientToSurface(_pinpointNormal, entry.prefab.transform.rotation);
            Transform             furParent = _pinpointFurniture;
            SpawnLight(entry, _pinpointWorld, _pinpointNormal, rot, surface, furParent);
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

            LightItem.SurfaceType surface = ClassifySurface(placeHit.normal);
            Quaternion rot = OrientToSurface(placeHit.normal, _moveTarget.sourceEntry.prefab.transform.rotation);
            Transform furParent = IsFurnitureHit(placeHit) ? placeHit.collider.transform : null;

            DestroyGhost();
            IsMoveGhostMode = false;

            _moveTarget.gameObject.SetActive(true);
            _moveTarget.transform.position = placeHit.point;
            _moveTarget.transform.rotation = rot;

            if (furParent != null)
                _moveTarget.transform.SetParent(furParent, worldPositionStays: true);
            else if (lightContainer != null)
                _moveTarget.transform.SetParent(lightContainer, worldPositionStays: true);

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

    public void BeginMoveLight(LightItem target)
    {
        _moveTarget = target;
        IsMoveGhostMode = true;
        target.gameObject.SetActive(false);

        DestroyGhost();
        _ghost = Instantiate(target.sourceEntry.prefab);
        _ghost.name = "__LightMoveGhost__";
        _ghost.transform.localScale = target.transform.localScale;
        _ghost.transform.rotation   = target.transform.rotation;
        foreach (var col in _ghost.GetComponentsInChildren<Collider>()) col.enabled = false;
        foreach (var l   in _ghost.GetComponentsInChildren<Light>())    l.enabled   = false;
        MakeTransparent(_ghost, 0.4f);
        _ghostValid = false;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible   = false;
        Debug.Log($"[LightPlacer] Move ghost started for '{target.gameObject.name}'");
    }

    public void CancelPlacement()
    {
        IsPlacementMode = false;
        DestroyGhost();
        OnPlacementCancelled?.Invoke();
        RelockCursor();
    }

    public void PlaceDirectly(LightEntry entry, Vector3 worldPos, Quaternion worldRot,
                              LightItem.SurfaceType surface, Transform furnitureParent = null)
    {
        SpawnLight(entry, worldPos, Vector3.up, worldRot, surface, furnitureParent);
    }

    public void ClearAll()
    {
        var items = FindObjectsOfType<LightItem>();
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
        _ghost.name = "__LightGhost__";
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

            _ghost.transform.rotation = OrientToSurface(hit.normal, _pendingEntry.prefab.transform.rotation);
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

        LightItem.SurfaceType surface   = ClassifySurface(hit.normal);
        Quaternion            rot       = OrientToSurface(hit.normal, _pendingEntry.prefab.transform.rotation);
        Transform             furParent = IsFurnitureHit(hit) ? hit.collider.transform : null;

        DestroyGhost();
        IsPlacementMode = false;
        SpawnLight(_pendingEntry, hit.point, hit.normal, rot, surface, furParent);
        // Leave cursor unlocked — menu stays open, player can pick another model
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }

    void SpawnLight(LightEntry entry, Vector3 hitPos, Vector3 hitNormal, Quaternion rot,
                    LightItem.SurfaceType surface, Transform furnitureParent)
    {
        GameObject go = Instantiate(entry.prefab, hitPos, rot);
        go.name = entry.label;

        if (furnitureParent != null)
            go.transform.SetParent(furnitureParent, worldPositionStays: true);
        else if (lightContainer != null)
            go.transform.SetParent(lightContainer, worldPositionStays: true);

        // Shift so model edge is flush with the surface
        ApplySurfaceOffset(go, hitPos, hitNormal, surface);

        AddSelectionCollider(go);

        LightItem item = go.AddComponent<LightItem>();
        item.sourceEntry         = entry;
        item.originalScale       = go.transform.localScale;
        item.surface             = surface;
        item.attachedToFurniture = furnitureParent != null;

        OnLightPlaced?.Invoke(item);
        Debug.Log($"[LightPlacer] Placed '{entry.label}' surface={surface} finalPos={go.transform.position}");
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

    void ApplySurfaceOffset(GameObject go, Vector3 hitPos, Vector3 wallNormal, LightItem.SurfaceType surface)
    {
        GetPivotOffsets(go, out float belowPivot, out float abovePivot, out float halfDepth);

        switch (surface)
        {
            case LightItem.SurfaceType.Floor:
            case LightItem.SurfaceType.Furniture:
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

            case LightItem.SurfaceType.Ceiling:
                // Place pivot so TOP of model is exactly at hitPos.y — lamp hangs down
                go.transform.position = new Vector3(hitPos.x,
                                                    hitPos.y - abovePivot * go.transform.lossyScale.y,
                                                    hitPos.z);
                break;

            case LightItem.SurfaceType.Wall:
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

    LightItem.SurfaceType ClassifySurface(Vector3 normal)
    {
        float y = normal.y;
        if (y > 0.7f)  return LightItem.SurfaceType.Floor;
        if (y < -0.7f) return LightItem.SurfaceType.Ceiling;
        return LightItem.SurfaceType.Wall;
    }

    bool IsFurnitureHit(RaycastHit hit)
    {
        if (hit.collider.gameObject.name == "FloorCollider") return false;
        if (hit.collider.gameObject == meshBuilder?.houseContainer) return false;
        return hit.collider is BoxCollider &&
               hit.collider.GetComponent<FurnitureItem>() != null;
    }

    // Keep the prefab's own rotation for floor and ceiling lights —
    // they are already correctly oriented in the prefab.
    // Only wall sconces need to be rotated to face the wall normal.
    Quaternion OrientToSurface(Vector3 hitNormal, Quaternion prefabRotation)
    {
        switch (ClassifySurface(hitNormal))
        {
            case LightItem.SurfaceType.Wall:
                return Quaternion.LookRotation(-hitNormal, Vector3.up)* Quaternion.Euler(0f, 180f, 0f);
            default:
                return prefabRotation;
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