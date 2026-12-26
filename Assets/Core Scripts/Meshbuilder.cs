using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class MeshBuilder : MonoBehaviour
{
    [Header("House Container")]
    public GameObject houseContainer;

    [Header("Materials")]
    public Material wallMat;
    public Material floorMat;
    public Material ceilingMat;
    public Material windowFrameMat;
    public Material windowGlassMat;

    [Header("Player")]
    public Transform playerTransform;

    [Header("Wall Height (metres)")]
    [Range(2f, 5f)]
    public float wallHeight = 3f;         // fixed metres, shown in Inspector

    [Header("Wall Thickness (metres)")]
    [Range(0.1f, 0.5f)]
    public float wallThickness = 0.4f;

    [Header("Target house longest side (metres)")]
    public float targetSize = 100f;       // increase to make model bigger relative to player

    [Header("Floor / Ceiling texture tile size (metres per tile)")]
    public float textureTileSize = 2f;    // smaller = more tiles = less zoomed-in texture

    [Header("Window Prefab (optional)")]
    public GameObject windowPrefab;

    [Header("Window Marker Material (blue transparent)")]
    public Material windowMarkerMat;

    private List<GameObject> spawnedWindows  = new List<GameObject>();
    public  List<WindowMarker> spawnedMarkers  = new List<WindowMarker>();

    [Header("Door Markers")]
    public Material doorMarkerMat;
    public List<DoorMarker> spawnedDoorMarkers = new List<DoorMarker>();
    private Vector3            _buildingCentre = Vector3.zero;
    private GameObject       floorPlane;

    // stored after Build() so RebuildWindow can access them
    private FloorData _lastData;
    private float     _lastSCALE;
    private float     _lastCX, _lastCZ;

    // Submesh indices
    public const int SUB_WALL    = 0;
    public const int SUB_FLOOR   = 1;
    public const int SUB_CEILING = 2;
    public const int SUB_FRAME   = 3;
    public const int SUB_GLASS   = 4;

    // ── Build ─────────────────────────────────────────────────────────
    public void Build(FloorData data)
    {
        foreach (var g in spawnedWindows) if (g) Destroy(g);
        spawnedWindows.Clear();
        foreach (var m in spawnedMarkers) if (m) Destroy(m.gameObject);
        spawnedMarkers.Clear();
        foreach (var dm in spawnedDoorMarkers) if (dm != null) Destroy(dm.gameObject);
        spawnedDoorMarkers.Clear();

        if (data.lines == null || data.lines.Length == 0) return;

        // ── Auto-scale: fit longest image dimension to targetSize ─────
        float imgW = data.image_width  > 0 ? data.image_width  : 1000f;
        float imgH = data.image_height > 0 ? data.image_height : 1000f;
        float SCALE = targetSize / Mathf.Max(imgW, imgH);
        _lastData = data; _lastSCALE = SCALE;

        // ── Centroid of WALL lines only (ignore window/door outliers) ─
        float sumX = 0, sumZ = 0; int cnt = 0;
        foreach (var ld in data.lines)
        {
            if (ld.type != "wall") continue;
            sumX += ld.x1 + ld.x2;
            sumZ += ld.y1 + ld.y2;
            cnt  += 2;
        }
        if (cnt == 0) { // fallback: use all lines
            foreach (var ld in data.lines) { sumX+=ld.x1+ld.x2; sumZ+=ld.y1+ld.y2; cnt+=2; }
        }
        float cx = sumX / cnt;
        float cz = sumZ / cnt;
        _lastCX = cx; _lastCZ = cz;

        // ── Bounding box from WALL lines only ─────────────────────────
        float minX= float.MaxValue, maxX= float.MinValue;
        float minZ= float.MaxValue, maxZ= float.MinValue;
        foreach (var ld in data.lines)
        {
            if (ld.type != "wall") continue;
            float ax=(ld.x1-cx)*SCALE, az=(ld.y1-cz)*SCALE;
            float bx=(ld.x2-cx)*SCALE, bz=(ld.y2-cz)*SCALE;
            minX=Mathf.Min(minX,ax,bx); maxX=Mathf.Max(maxX,ax,bx);
            minZ=Mathf.Min(minZ,az,bz); maxZ=Mathf.Max(maxZ,az,bz);
        }
        float pad = wallThickness;
        minX-=pad; minZ-=pad; maxX+=pad; maxZ+=pad;

        float wH = wallHeight;
        float wT = wallThickness;

        var meshGen = new ProceduralMesh();

        // ── Lines → 3D ────────────────────────────────────────────────
        foreach (var ld in data.lines)
        {
            float wx1=(ld.x1-cx)*SCALE, wz1=(ld.y1-cz)*SCALE;
            float wx2=(ld.x2-cx)*SCALE, wz2=(ld.y2-cz)*SCALE;
            Vector3 a = new Vector3(wx1, 0, -wz1);
            Vector3 b = new Vector3(wx2, 0, -wz2);

            float len = Vector3.Distance(a, b);
            if (len < 0.05f) continue;

            Vector3 dir  = (b - a).normalized;
            Vector3 norm = new Vector3(-dir.z, 0, dir.x);

            switch (ld.type)
            {
                case "wall":
                    meshGen.AddWallBox(a, b, norm, wH, wT, 0f, SUB_WALL);
                    break;

                case "window":
                    // Solid on generation — gap cut only when user places a model
                    meshGen.AddWallBox(a, b, norm, wH, wT, 0f, SUB_WALL);
                    break;

                case "door":
                {
                    DoorMarker dm3 = FindDoorMarkerForLine(a, b);
                    float dH3 = (dm3 != null && dm3.isPlaced && dm3.doorHeight > 0f)
                                ? dm3.doorHeight : wH * 0.85f;
                    float dW3 = (dm3 != null && dm3.isPlaced && dm3.savedDoorWidth > 0f)
                                ? dm3.savedDoorWidth : len;
                    BuildDoorOpening(meshGen, a, b, dir, norm, dH3, dW3, wH, wT);
                    break;
                }
            }
        }

        // ── Floor ─────────────────────────────────────────────────────
        float floorW = (maxX - minX) / textureTileSize;
        float floorD = (maxZ - minZ) / textureTileSize;
        meshGen.AddFlat(
            new Vector3(minX, 0, -minZ), new Vector3(maxX, 0, -minZ),
            new Vector3(maxX, 0, -maxZ), new Vector3(minX, 0, -maxZ),
            SUB_FLOOR, normalUp: true, uvScale: new Vector2(floorW, floorD));

        // ── Ceiling ───────────────────────────────────────────────────
        meshGen.AddFlat(
            new Vector3(minX, wH, -minZ), new Vector3(maxX, wH, -minZ),
            new Vector3(maxX, wH, -maxZ), new Vector3(minX, wH, -maxZ),
            SUB_CEILING, normalUp: false, uvScale: new Vector2(floorW, floorD));

        // ── Apply mesh ────────────────────────────────────────────────
        Mesh mesh = meshGen.Build();
        var mf = houseContainer.GetComponent<MeshFilter>()   ?? houseContainer.AddComponent<MeshFilter>();
        var mr = houseContainer.GetComponent<MeshRenderer>() ?? houseContainer.AddComponent<MeshRenderer>();
        mf.mesh      = mesh;
        mr.materials = new Material[]{ wallMat, floorMat, ceilingMat, windowFrameMat, windowGlassMat };
        houseContainer.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        houseContainer.transform.localScale = Vector3.one;

        // ── Floor collider ────────────────────────────────────────────
        if (!floorPlane) floorPlane = new GameObject("FloorCollider");
        floorPlane.transform.position = new Vector3((minX+maxX)/2f, 0f, -((minZ+maxZ)/2f));
        var bc = floorPlane.GetComponent<BoxCollider>() ?? floorPlane.AddComponent<BoxCollider>();
        bc.size   = new Vector3(maxX-minX, 0.05f, maxZ-minZ);
        bc.center = Vector3.zero;

        // ── Mesh collider ─────────────────────────────────────────────
        var mc = houseContainer.GetComponent<MeshCollider>() ?? houseContainer.AddComponent<MeshCollider>();
        mc.sharedMesh = mesh;

        // ── Spawn player at centre, eye height below ceiling ──────────
        if (playerTransform)
        {
            float spawnX = (minX + maxX) / 2f;
            float spawnZ = -((minZ + maxZ) / 2f);
            var   cc     = playerTransform.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            playerTransform.position    = new Vector3(spawnX, 1.6f, spawnZ);
            playerTransform.eulerAngles = Vector3.zero;
            if (cc) cc.enabled = true;
        }

        // ── Compute building interior centre for inward-norm detection ──
        {
            float bcx = 0f, bcz = 0f; int bcCount = 0;
            foreach (var ld2 in _lastData.lines)
            {
                if (ld2.type != "wall") continue;
                bcx += (ld2.x1 - _lastCX) * _lastSCALE + (ld2.x2 - _lastCX) * _lastSCALE;
                bcz += -(ld2.y1 - _lastCZ) * _lastSCALE + -(ld2.y2 - _lastCZ) * _lastSCALE;
                bcCount += 2;
            }
            _buildingCentre = bcCount > 0
                ? new Vector3(bcx / bcCount, 0f, bcz / bcCount)
                : Vector3.zero;
        }

        // ── Spawn window markers ───────────────────────────────────────
        SpawnWindowMarkers(wH, wT);
        SpawnDoorMarkers(wH, wT);

        // ── Spawn per-room wall overlays ──────────────────────────────
        BuildRoomOverlays(data, wH, wT);

        Debug.Log($"[MeshBuilder] Built: scale={SCALE:F4} wallH={wH:F2}m " +
                  $"size={maxX-minX:F1}x{maxZ-minZ:F1}m");
    }

    // ── Per-room wall overlay system ───────────────────────────────────────

    /// <summary>
    /// For each defined room, spawns a child GameObject under houseContainer
    /// containing one quad per wall line — placed on the face that points INTO
    /// that room. This lets each room have its own wall material independently
    /// of the base mesh, without any ProceduralMesh refactor.
    /// </summary>
    void BuildRoomOverlays(FloorData data, float wH, float wT)
    {
        // Remove any existing overlays from a previous build
        var toDestroy = new System.Collections.Generic.List<Transform>();
        foreach (Transform child in houseContainer.transform)
            if (child.name.StartsWith("RoomOverlay_")) toDestroy.Add(child);
        foreach (var t in toDestroy) Destroy(t.gameObject);

        if (data.rooms == null || data.rooms.Length == 0) return;

        foreach (var room in data.rooms)
        {
            if (room == null || room.lineIndices == null || room.lineIndices.Length == 0)
                continue;

            // Root container for this room's overlays
            var roomGO = new GameObject("RoomOverlay_" + room.roomName);
            roomGO.transform.SetParent(houseContainer.transform, false);

            Material wMat = wallMat;
            Material fMat = floorMat;
            Material cMat = ceilingMat;

            Material foundW = FindMaterialByName(room.wallMatName);
            if (foundW) wMat = foundW;
            Material foundF = FindMaterialByName(room.floorMatName);
            if (foundF) fMat = foundF;
            Material foundC = FindMaterialByName(room.ceilingMatName);
            if (foundC) cMat = foundC;

            Vector2[] polyToUse = CleanPolygon(room.polygon);
            if (polyToUse == null) polyToUse = CleanPolygon(ReconstructPolygon(data, room));
            
            Vector2 centroidFallback = Vector2.zero;
            if (polyToUse == null)
            {
                int count = 0;
                foreach(int idx in room.lineIndices) {
                    if (idx < 0 || idx >= data.lines.Length) continue;
                    var ld = data.lines[idx];
                    centroidFallback += new Vector2(ld.x1, ld.y1);
                    centroidFallback += new Vector2(ld.x2, ld.y2);
                    count += 2;
                }
                if (count > 0) centroidFallback /= count;
            }

            // 1. Walls
            var wallMeshGen = new ProceduralMesh();
            foreach (int idx in room.lineIndices)
            {
                if (idx < 0 || idx >= data.lines.Length) continue;
                var ld = data.lines[idx];

                Vector2 p1 = new Vector2(ld.x1, ld.y1);
                Vector2 p2 = new Vector2(ld.x2, ld.y2);
                Vector2 validMid = (p1 + p2) * 0.5f;

                if (polyToUse != null && polyToUse.Length > 0)
                {
                    for (int i = 0; i < polyToUse.Length; i++)
                    {
                        Vector2 polyA = polyToUse[i];
                        Vector2 polyB = polyToUse[(i + 1) % polyToUse.Length];

                        float d1 = DistancePointToLine(polyA, p1, p2);
                        float d2 = DistancePointToLine(polyB, p1, p2);
                        
                        if (d1 < 1f && d2 < 1f)
                        {
                            validMid = (polyA + polyB) * 0.5f;
                            break;
                        }
                    }
                }

                Vector2 dir2D = new Vector2(ld.x2 - ld.x1, ld.y2 - ld.y1).normalized;
                Vector2 norm2D = new Vector2(-dir2D.y, dir2D.x); // Left normal
                
                if (polyToUse != null && polyToUse.Length >= 3)
                {
                    Vector2 testPt = validMid + norm2D * 5f;
                    if (!IsPointInPolygon(testPt, polyToUse))
                        norm2D = -norm2D; // flip so it points INWARD
                }
                else
                {
                    Vector2 testPt = validMid + norm2D * 0.1f;
                    if (Vector2.Distance(testPt, centroidFallback) > Vector2.Distance(validMid - norm2D * 0.1f, centroidFallback))
                        norm2D = -norm2D;
                }

                float wx1 = (ld.x1 - _lastCX) * _lastSCALE;
                float wz1 = (ld.y1 - _lastCZ) * _lastSCALE;
                float wx2 = (ld.x2 - _lastCX) * _lastSCALE;
                float wz2 = (ld.y2 - _lastCZ) * _lastSCALE;
                Vector3 a = new Vector3(wx1, 0f, -wz1);
                Vector3 b = new Vector3(wx2, 0f, -wz2);
                
                float len = Vector3.Distance(a, b);
                if (len < 0.05f) continue;
                
                Vector3 norm3D = new Vector3(norm2D.x, 0f, -norm2D.y).normalized;
                
                // CRITICAL FIX: Ensure 'a' is strictly on the left and 'b' on the right relative to the inward normal.
                Vector3 rightDir = Vector3.Cross(Vector3.up, norm3D).normalized;
                if (Vector3.Dot(b - a, rightDir) < 0)
                {
                    Vector3 temp = a; a = b; b = temp;
                }
                
                Vector3 a0 = a + norm3D * (wT * 0.5f + 0.002f);
                Vector3 b0 = b + norm3D * (wT * 0.5f + 0.002f);
                Vector3 a1 = a0 + Vector3.up * wH;
                Vector3 b1 = b0 + Vector3.up * wH;

                if (ld.type == "wall")
                {
                    wallMeshGen.AddFlat(a0, b0, b1, a1, 0, true, new Vector2(len, wH));
                }
                else if (ld.type == "window")
                {
                    WindowMarker wm = FindMarkerForLine(a, b);
                    if (wm != null && wm.isPlaced)
                    {
                        float oCut = (wm.savedWinWidth > 0f && wm.savedWinWidth < len) ? wm.savedWinWidth : len;
                        float oHalf = oCut * 0.5f;
                        Vector3 wMid = (a0 + b0) * 0.5f;
                        Vector3 dir = (b0 - a0).normalized;
                        Vector3 cS = wMid - dir * oHalf;
                        Vector3 cE = wMid + dir * oHalf;

                        if (Vector3.Distance(a0, cS) > 0.02f)
                            wallMeshGen.AddFlat(a0, cS, cS + Vector3.up * wH, a0 + Vector3.up * wH, 0, true, new Vector2(Vector3.Distance(a0, cS), wH));
                        
                        wallMeshGen.AddFlat(cS, cE, cE + Vector3.up * wm.currentSill, cS + Vector3.up * wm.currentSill, 0, true, new Vector2(oCut, wm.currentSill));
                        wallMeshGen.AddFlat(cS + Vector3.up * (wH - wm.currentTop), cE + Vector3.up * (wH - wm.currentTop), cE + Vector3.up * wH, cS + Vector3.up * wH, 0, true, new Vector2(oCut, wm.currentTop));
                        
                        if (Vector3.Distance(cE, b0) > 0.02f)
                            wallMeshGen.AddFlat(cE, b0, b0 + Vector3.up * wH, cE + Vector3.up * wH, 0, true, new Vector2(Vector3.Distance(cE, b0), wH));
                    }
                    else
                    {
                        wallMeshGen.AddFlat(a0, b0, b1, a1, 0, true, new Vector2(len, wH));
                    }
                }
                else if (ld.type == "door")
                {
                    DoorMarker dm = FindDoorMarkerForLine(a, b);
                    if (dm != null && dm.isPlaced)
                    {
                        float oCut = (dm.savedDoorWidth > 0f && dm.savedDoorWidth < len) ? dm.savedDoorWidth : len;
                        float oHalf = oCut * 0.5f;
                        Vector3 wMid = (a0 + b0) * 0.5f;
                        Vector3 dir = (b0 - a0).normalized;
                        Vector3 cS = wMid - dir * oHalf;
                        Vector3 cE = wMid + dir * oHalf;

                        if (Vector3.Distance(a0, cS) > 0.02f)
                            wallMeshGen.AddFlat(a0, cS, cS + Vector3.up * wH, a0 + Vector3.up * wH, 0, true, new Vector2(Vector3.Distance(a0, cS), wH));
                        
                        float lintelH = wH - dm.doorHeight;
                        if (lintelH > 0.02f)
                            wallMeshGen.AddFlat(cS + Vector3.up * dm.doorHeight, cE + Vector3.up * dm.doorHeight, cE + Vector3.up * wH, cS + Vector3.up * wH, 0, true, new Vector2(oCut, lintelH));
                        
                        if (Vector3.Distance(cE, b0) > 0.02f)
                            wallMeshGen.AddFlat(cE, b0, b0 + Vector3.up * wH, cE + Vector3.up * wH, 0, true, new Vector2(Vector3.Distance(cE, b0), wH));
                    }
                    else
                    {
                        wallMeshGen.AddFlat(a0, b0, b1, a1, 0, true, new Vector2(len, wH));
                    }
                }
            }

            Mesh wallMesh = wallMeshGen.Build();
            if (wallMesh.vertexCount > 0)
            {
                var wallGO = new GameObject("RoomWall_Merged");
                wallGO.transform.SetParent(roomGO.transform, false);
                var mf = wallGO.AddComponent<MeshFilter>();
                var mr = wallGO.AddComponent<MeshRenderer>();
                mf.mesh = wallMesh;
                mr.material = wMat;
            }

            // Build 3D Floor and Ceiling Meshes
            if (polyToUse != null && polyToUse.Length >= 3)
            {
                // Floor
                var floorGO = new GameObject("RoomFloor");
                floorGO.transform.SetParent(roomGO.transform, false);
                var floorMF = floorGO.AddComponent<MeshFilter>();
                var floorMR = floorGO.AddComponent<MeshRenderer>();
                floorMR.material = fMat;
                floorMF.mesh = GeneratePolygonMesh(polyToUse, 0.01f, true);

                // Ceiling
                var ceilingGO = new GameObject("RoomCeiling");
                ceilingGO.transform.SetParent(roomGO.transform, false);
                var ceilingMF = ceilingGO.AddComponent<MeshFilter>();
                var ceilingMR = ceilingGO.AddComponent<MeshRenderer>();
                ceilingMR.material = cMat;
                ceilingMF.mesh = GeneratePolygonMesh(polyToUse, wH - 0.01f, false);
            }
            else
            {
                Debug.LogWarning($"[MeshBuilder] Room '{room.roomName}' has missing or legacy polygon data. Floors and ceilings cannot be generated.");
            }
        }
    }

    Material FindMaterialByName(string matName)
    {
        if (string.IsNullOrEmpty(matName)) return null;
        var ui = FindObjectOfType<TextureUIManager>();
        if (ui)
        {
            foreach (var m in ui.wallMaterials) if (m != null && m.name == matName) return m;
            foreach (var m in ui.floorMaterials) if (m != null && m.name == matName) return m;
            foreach (var m in ui.ceilingMaterials) if (m != null && m.name == matName) return m;
        }
        return null;
    }

    float DistancePointToLine(Vector2 p, Vector2 l1, Vector2 l2)
    {
        float l2_dist = (l1 - l2).sqrMagnitude;
        if (l2_dist == 0) return Vector2.Distance(p, l1);
        float t = Mathf.Max(0, Mathf.Min(1, Vector2.Dot(p - l1, l2 - l1) / l2_dist));
        Vector2 projection = l1 + t * (l2 - l1);
        return Vector2.Distance(p, projection);
    }

    bool IsPointInPolygon(Vector2 point, Vector2[] polygon)
    {
        bool isInside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            if (((polygon[i].y > point.y) != (polygon[j].y > point.y)) &&
                (point.x < (polygon[j].x - polygon[i].x) * (point.y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x))
            {
                isInside = !isInside;
            }
        }
        return isInside;
    }

    Vector2[] CleanPolygon(Vector2[] poly)
    {
        if (poly == null || poly.Length < 3) return poly;
        List<Vector2> cleaned = new List<Vector2>();
        
        List<Vector2> noDupes = new List<Vector2>();
        noDupes.Add(poly[0]);
        for(int i = 1; i < poly.Length; i++)
        {
            if (Vector2.Distance(poly[i], noDupes[noDupes.Count - 1]) > 0.1f)
                noDupes.Add(poly[i]);
        }
        if (Vector2.Distance(noDupes[0], noDupes[noDupes.Count - 1]) < 0.1f)
            noDupes.RemoveAt(noDupes.Count - 1);
            
        if (noDupes.Count < 3) return noDupes.ToArray();

        for (int i = 0; i < noDupes.Count; i++)
        {
            Vector2 prev = noDupes[(i - 1 + noDupes.Count) % noDupes.Count];
            Vector2 curr = noDupes[i];
            Vector2 next = noDupes[(i + 1) % noDupes.Count];
            
            Vector2 d1 = (curr - prev).normalized;
            Vector2 d2 = (next - curr).normalized;
            
            float cross = d1.x * d2.y - d1.y * d2.x;
            if (Mathf.Abs(cross) > 0.05f) // Must have some bend
            {
                cleaned.Add(curr);
            }
        }
        return cleaned.Count >= 3 ? cleaned.ToArray() : noDupes.ToArray();
    }

    Vector2[] ReconstructPolygon(FloorData data, RoomData room)
    {
        if (room.lineIndices == null || room.lineIndices.Length < 3) return null;
        
        System.Collections.Generic.List<Vector2> endpoints = new System.Collections.Generic.List<Vector2>();
        foreach(int idx in room.lineIndices) {
            if(idx < 0 || idx >= data.lines.Length) continue;
            var ld = data.lines[idx];
            endpoints.Add(new Vector2(ld.x1, ld.y1));
            endpoints.Add(new Vector2(ld.x2, ld.y2));
        }
        
        if (endpoints.Count == 0) return null;
        
        System.Collections.Generic.List<Vector2> unique = new System.Collections.Generic.List<Vector2>();
        foreach(var ep in endpoints) {
            bool found = false;
            foreach(var u in unique) {
                if (Vector2.Distance(ep, u) < 1f) { found = true; break; }
            }
            if (!found) unique.Add(ep);
        }
        
        Vector2 centroid = Vector2.zero;
        foreach(var u in unique) centroid += u;
        centroid /= unique.Count;
        
        unique.Sort((a, b) => {
            float angleA = Mathf.Atan2(a.y - centroid.y, a.x - centroid.x);
            float angleB = Mathf.Atan2(b.y - centroid.y, b.x - centroid.x);
            return angleA.CompareTo(angleB);
        });
        
        return unique.ToArray();
    }

    /// <summary>
    /// Swaps the material on wall, floor, or ceiling inside a specific room overlay.
    /// Called by TextureUIManager when the user selects a new material
    /// for a room in the 3D texture menu — no full mesh rebuild needed.
    /// slot: 0 = wall, 1 = floor, 2 = ceiling
    /// </summary>
    public void SetRoomMaterial(string roomName, int slot, Material mat)
    {
        if (mat == null || houseContainer == null) return;
        string targetName = "RoomOverlay_" + roomName;
        Transform overlay = houseContainer.transform.Find(targetName);
        if (overlay == null)
        {
            Debug.LogWarning($"[MeshBuilder] Room overlay not found: {targetName}");
            return;
        }

        foreach (Transform child in overlay)
        {
            if (slot == 0 && child.name == "RoomWall_Merged")
            {
                var r = child.GetComponent<Renderer>();
                if (r) r.material = mat;
            }
            else if (slot == 1 && child.name == "RoomFloor")
            {
                var r = child.GetComponent<Renderer>();
                if (r) r.material = mat;
            }
            else if (slot == 2 && child.name == "RoomCeiling")
            {
                var r = child.GetComponent<Renderer>();
                if (r) r.material = mat;
            }
        }
    }

    // ── Ear Clipping for Room Floor/Ceiling ────────────────────────────────
    Mesh GeneratePolygonMesh(Vector2[] polygon, float yPos, bool normalUp)
    {
        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();

        float fW = textureTileSize > 0 ? textureTileSize : 1f;
        float fD = textureTileSize > 0 ? textureTileSize : 1f;

        foreach (var p in polygon)
        {
            float wx = (p.x - _lastCX) * _lastSCALE;
            float wz = (p.y - _lastCZ) * _lastSCALE;
            verts.Add(new Vector3(wx, yPos, -wz));
            uvs.Add(new Vector2(wx / fW, -wz / fD));
        }

        List<int> tris = EarClipping(polygon);

        // EarClipping always returns triangles that are CW in screen-space (Y-down).
        // The 2D→3D transform flips Y to -Z, which reverses the winding in the XZ plane.
        // CW in screen-space (Y-down) → CCW in XZ (viewed from +Y) → normal points UP (+Y).
        // So for FLOOR (normalUp = true)  : DO NOT flip — normal is already +Y.
        // For CEILING (normalUp = false) : flip winding so normal becomes -Y (points down).
        if (!normalUp)   // ← was "if (normalUp)" — the original condition was inverted
        {
            for (int i = 0; i < tris.Count; i += 3)
            {
                int temp = tris[i];
                tris[i] = tris[i + 2];
                tris[i + 2] = temp;
            }
        }

        Mesh m = new Mesh();
        m.vertices = verts.ToArray();
        m.uv = uvs.ToArray();
        m.triangles = tris.ToArray();
        m.RecalculateNormals();
        m.RecalculateTangents();
        return m;
    }

    private List<int> EarClipping(Vector2[] ptsArray)
    {
        List<Vector2> pts = new List<Vector2>(ptsArray);
        List<int> triangles = new List<int>();
        int n = pts.Count;
        if (n < 3) return triangles;

        float area = 0;
        for (int p = n - 1, q = 0; q < n; p = q++)
            area += pts[p].x * pts[q].y - pts[q].x * pts[p].y;

        // Force CW in screen-space (Y-down). Positive area = CW in Y-down coords.
        bool wasReversed = false;
        if (area < 0f)
        {
            pts.Reverse();
            wasReversed = true;
        }

        // V maps each current algorithm position to an index in the ORIGINAL polygon array.
        // When the polygon was reversed, position i in pts[] corresponds to original index n-1-i.
        // Initialising V this way means triangles.Add(V[...]) always emits original indices,
        // so the returned list is directly usable against the vertex array built from ptsArray.
        List<int> V = new List<int>();
        if (wasReversed)
        {
            for (int v = 0; v < n; v++) V.Add(n - 1 - v); // ← Fix: was always V.Add(v)
        }
        else
        {
            for (int v = 0; v < n; v++) V.Add(v);
        }

        int nv = n;
        // Use 2·nv² instead of 2·nv so concave rooms with many reflex vertices
        // don't exhaust the counter before all ears are found (avoids partial floors).
        int count = 2 * nv * nv;   // ← Fix: was "2 * nv"
        for (int m = 0, v = nv - 1; nv > 2;)
        {
            if ((count--) <= 0) break;

            int u = v; if (nv <= u) u = 0;
            v = u + 1; if (nv <= v) v = 0;
            int w = v + 1; if (nv <= w) w = 0;

            if (Snip(pts, u, v, w, nv, V))
            {
                triangles.Add(V[u]);
                triangles.Add(V[v]);
                triangles.Add(V[w]);
                V.RemoveAt(v);
                nv--;
                count = 2 * nv * nv;   // ← Fix: was "2 * nv"
            }
        }
        return triangles;
    }

    private bool Snip(List<Vector2> pts, int u, int v, int w, int n, List<int> V)
    {
        Vector2 A = pts[V[u]];
        Vector2 B = pts[V[v]];
        Vector2 C = pts[V[w]];

        if (Mathf.Epsilon > (((B.x - A.x) * (C.y - A.y)) - ((B.y - A.y) * (C.x - A.x)))) return false;

        for (int p = 0; p < n; p++)
        {
            if ((p == u) || (p == v) || (p == w)) continue;
            Vector2 P = pts[V[p]];
            if (InsideTriangle(A, B, C, P)) return false;
        }
        return true;
    }

    private bool InsideTriangle(Vector2 A, Vector2 B, Vector2 C, Vector2 P)
    {
        float ax = C.x - B.x, ay = C.y - B.y, bx = A.x - C.x, by = A.y - C.y;
        float cx = B.x - A.x, cy = B.y - A.y, apx = P.x - A.x, apy = P.y - A.y;
        float bpx = P.x - B.x, bpy = P.y - B.y, cpx = P.x - C.x, cpy = P.y - C.y;
        float aCROSSbp = ax * bpy - ay * bpx, cCROSSap = cx * apy - cy * apx, bCROSScp = bx * cpy - by * cpx;
        return ((aCROSSbp >= 0.0f) && (bCROSScp >= 0.0f) && (cCROSSap >= 0.0f));
    }

    // ── Spawn blue marker quads on all window lines ────────────────────
    void SpawnWindowMarkers(float wH, float wT)
    {
        if (windowMarkerMat == null) return;
        foreach (var ld in _lastData.lines)
        {
            if (ld.type != "window") continue;

            float wx1=( ld.x1-_lastCX)*_lastSCALE, wz1=(ld.y1-_lastCZ)*_lastSCALE;
            float wx2=( ld.x2-_lastCX)*_lastSCALE, wz2=(ld.y2-_lastCZ)*_lastSCALE;
            Vector3 a = new Vector3(wx1, 0, -wz1);
            Vector3 b = new Vector3(wx2, 0, -wz2);
            float   len  = Vector3.Distance(a, b);
            if (len < 0.05f) continue;

            Vector3 dir  = (b - a).normalized;
            Vector3 norm = new Vector3(-dir.z, 0, dir.x);

            // Ensure norm always points OUTWARD (away from room centre at origin)
            // so that (centre - norm * offset) lands on the INTERIOR face — always clickable from inside
            Vector3 wallMid = (a + b) * 0.5f;
            if (Vector3.Dot(wallMid, norm) < 0f)
                norm = -norm;

            float sill = wH * 0.30f;
            float top  = wH * 0.78f;

            // Quad centre
            Vector3 centre = (a + b) * 0.5f + Vector3.up * (wH * 0.5f);

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "WindowMarker";
            go.transform.position = centre - norm * (wT * 0.51f); // inner face
            go.transform.rotation = Quaternion.LookRotation(norm, Vector3.up);
            go.transform.localScale = new Vector3(len, wH, 1f);

            // Back quad — visible from outside
            var go2 = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go2.name = "WindowMarkerBack";
            go2.transform.position   = centre + norm * (wT * 0.51f);
            go2.transform.rotation   = Quaternion.LookRotation(-norm, Vector3.up);
            go2.transform.localScale = new Vector3(len, wH, 1f);
            go2.transform.SetParent(go.transform, true);
            var col2b = go2.GetComponent<Collider>(); if (col2b) Destroy(col2b);
            var r2 = go2.GetComponent<Renderer>();
            if (windowMarkerMat != null) { r2.material = windowMarkerMat; r2.material.color = new Color(0.2f, 0.5f, 1f, 0.4f); }

            var r = go.GetComponent<Renderer>();
            r.material = windowMarkerMat;
            r.material.color = new Color(0.2f, 0.5f, 1f, 0.4f);

            // Box collider for raycast
            var col = go.GetComponent<Collider>();
            if (col) Destroy(col);
            var bc2 = go.AddComponent<BoxCollider>();
            bc2.size = Vector3.one;

            var marker        = go.AddComponent<WindowMarker>();
            marker.lineData   = ld;
            marker.worldA     = a;
            marker.worldB     = b;
            marker.wallNorm   = norm;
            marker.currentSill = sill;
            marker.currentTop  = top;

            spawnedMarkers.Add(marker);
        }
    }

    // ── Rebuild only the wall segment for one window marker ────────────
    public void RebuildWindow(WindowMarker marker, float newSill, float newTop, float newWinWidth = -1f)
    {
        // We rebuild the ENTIRE mesh with the updated sill/top for this marker's line
        // Update the lineData reference in our stored data
        marker.currentSill = newSill;
        marker.currentTop  = newTop;

        // Rebuild full mesh — fast enough, only one mesh
        float wH = wallHeight;
        float wT = wallThickness;
        float imgW = _lastData.image_width  > 0 ? _lastData.image_width  : 1000f;
        float imgH = _lastData.image_height > 0 ? _lastData.image_height : 1000f;

        float minX= float.MaxValue, maxX= float.MinValue;
        float minZ= float.MaxValue, maxZ= float.MinValue;
        foreach (var ld in _lastData.lines)
        {
            if (ld.type != "wall") continue;
            float ax=(ld.x1-_lastCX)*_lastSCALE, az=(ld.y1-_lastCZ)*_lastSCALE;
            float bx=(ld.x2-_lastCX)*_lastSCALE, bz=(ld.y2-_lastCZ)*_lastSCALE;
            minX=Mathf.Min(minX,ax,bx); maxX=Mathf.Max(maxX,ax,bx);
            minZ=Mathf.Min(minZ,az,bz); maxZ=Mathf.Max(maxZ,az,bz);
        }
        minX-=wT; minZ-=wT; maxX+=wT; maxZ+=wT;

        var meshGen = new ProceduralMesh();

        foreach (var ld in _lastData.lines)
        {
            float wx1=(ld.x1-_lastCX)*_lastSCALE, wz1=(ld.y1-_lastCZ)*_lastSCALE;
            float wx2=(ld.x2-_lastCX)*_lastSCALE, wz2=(ld.y2-_lastCZ)*_lastSCALE;
            Vector3 a = new Vector3(wx1, 0, -wz1);
            Vector3 b = new Vector3(wx2, 0, -wz2);
            float len = Vector3.Distance(a, b);
            if (len < 0.05f) continue;
            Vector3 dir  = (b - a).normalized;
            Vector3 norm2 = new Vector3(-dir.z, 0, dir.x);

            // Check if this line matches the marker being rebuilt
            bool isThis = (Vector3.Distance(a, marker.worldA) < 0.1f &&
                           Vector3.Distance(b, marker.worldB) < 0.1f);

            float sill = isThis ? newSill  : wH * 0.30f;
            float top2  = isThis ? newTop   : wH * 0.78f;

            switch (ld.type)
            {
                case "wall":
                    meshGen.AddWallBox(a, b, norm2, wH, wT, 0f, SUB_WALL);
                    break;
                case "window":
                    if (isThis)
                    {
                        float cutW    = (newWinWidth > 0f && newWinWidth < len) ? newWinWidth : len;
                        float halfCut = cutW * 0.5f;
                        Vector3 wMid  = (a + b) * 0.5f;
                        Vector3 cStart = wMid - dir * halfCut;
                        Vector3 cEnd   = wMid + dir * halfCut;
                        if (Vector3.Distance(a, cStart) > 0.02f)
                            meshGen.AddWallBox(a, cStart, norm2, wH, wT, 0f, SUB_WALL);
                        meshGen.AddWallBox(cStart, cEnd, norm2, sill,      wT, 0f,   SUB_WALL);
                        meshGen.AddWallBox(cStart, cEnd, norm2, wH - top2, wT, top2, SUB_WALL);
                        if (Vector3.Distance(cEnd, b) > 0.02f)
                            meshGen.AddWallBox(cEnd, b, norm2, wH, wT, 0f, SUB_WALL);
                    }
                    else
                    {
                        // Check if another marker on this line has been placed
                        WindowMarker otherMarker = FindMarkerForLine(a, b);
                        if (otherMarker != null && otherMarker.isPlaced)
                        {
                            float oCut  = (otherMarker.savedWinWidth > 0f && otherMarker.savedWinWidth < len) ? otherMarker.savedWinWidth : len;
                            float oHalf = oCut * 0.5f;
                            Vector3 oMid = (a + b) * 0.5f;
                            Vector3 oS   = oMid - dir * oHalf;
                            Vector3 oE   = oMid + dir * oHalf;
                            if (Vector3.Distance(a, oS) > 0.02f)
                                meshGen.AddWallBox(a, oS, norm2, wH, wT, 0f, SUB_WALL);
                            meshGen.AddWallBox(oS, oE, norm2, otherMarker.currentSill,           wT, 0f,                            SUB_WALL);
                            meshGen.AddWallBox(oS, oE, norm2, wH - otherMarker.currentTop, wT, otherMarker.currentTop, SUB_WALL);
                            if (Vector3.Distance(oE, b) > 0.02f)
                                meshGen.AddWallBox(oE, b, norm2, wH, wT, 0f, SUB_WALL);
                        }
                        else
                        {
                            // Unplaced window — solid wall
                            meshGen.AddWallBox(a, b, norm2, wH, wT, 0f, SUB_WALL);
                        }
                    }
                    break;
                case "door":
                {
                    // Check if this door has been placed with custom height
                    DoorMarker dm = FindDoorMarkerForLine(a, b);
                    float dH = (dm != null && dm.isPlaced && dm.doorHeight > 0f)
                               ? dm.doorHeight : wH * 0.85f;
                    float dW = (dm != null && dm.isPlaced && dm.savedDoorWidth > 0f)
                               ? dm.savedDoorWidth : len;
                    BuildDoorOpening(meshGen, a, b, dir, norm2, dH, dW, wH, wT);
                    break;
                }
            }
        }

        float fW = (maxX-minX)/textureTileSize;
        float fD = (maxZ-minZ)/textureTileSize;
        meshGen.AddFlat(
            new Vector3(minX,0,-minZ),new Vector3(maxX,0,-minZ),
            new Vector3(maxX,0,-maxZ),new Vector3(minX,0,-maxZ),
            SUB_FLOOR, normalUp:true, uvScale: new Vector2(fW,fD));
        meshGen.AddFlat(
            new Vector3(minX,wH,-minZ),new Vector3(maxX,wH,-minZ),
            new Vector3(maxX,wH,-maxZ),new Vector3(minX,wH,-maxZ),
            SUB_CEILING, normalUp:false, uvScale: new Vector2(fW,fD));

        Mesh mesh = meshGen.Build();
        var mf = houseContainer.GetComponent<MeshFilter>();
        if (mf) mf.mesh = mesh;
        var mc = houseContainer.GetComponent<MeshCollider>();
        if (mc) mc.sharedMesh = mesh;

    }

    // ── Spawn green door markers ────────────────────────────────────
    void SpawnDoorMarkers(float wH, float wT)
    {
        // Destroy old door markers
        foreach (var dm in spawnedDoorMarkers)
            if (dm != null) Destroy(dm.gameObject);
        spawnedDoorMarkers.Clear();

        if (doorMarkerMat == null) return;

        foreach (var ld in _lastData.lines)
        {
            if (ld.type != "door") continue;

            float dx1 = (ld.x1 - _lastCX) * _lastSCALE, dz1 = (ld.y1 - _lastCZ) * _lastSCALE;
            float dx2 = (ld.x2 - _lastCX) * _lastSCALE, dz2 = (ld.y2 - _lastCZ) * _lastSCALE;
            Vector3 a = new Vector3(dx1, 0, -dz1);
            Vector3 b = new Vector3(dx2, 0, -dz2);
            float   len = Vector3.Distance(a, b);
            if (len < 0.05f) continue;

            Vector3 dir  = (b - a).normalized;
            Vector3 norm = new Vector3(-dir.z, 0, dir.x);
            float   dH   = wH * 0.85f; // default door height

            Vector3 centre = (a + b) * 0.5f + Vector3.up * (dH * 0.5f);

            // Ensure norm always points OUTWARD so marker is on the interior face
            if (Vector3.Dot((a + b) * 0.5f, norm) < 0f)
                norm = -norm;

            // Front quad (inner face)
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "DoorMarker";
            go.transform.position   = centre - norm * (wT * 0.51f);
            go.transform.rotation   = Quaternion.LookRotation(norm, Vector3.up);
            go.transform.localScale = new Vector3(len, dH, 1f);

            var col = go.GetComponent<Collider>(); if (col) Destroy(col);
            var bc  = go.AddComponent<BoxCollider>();
            bc.size      = Vector3.one;
            bc.isTrigger = true;   // player can walk through, raycast still hits it

            var r = go.GetComponent<Renderer>();
            r.material = doorMarkerMat;
            r.material.color = new Color(0.1f, 0.9f, 0.2f, 0.4f); // green

            // Back quad (outer face)
            var go2 = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go2.name = "DoorMarkerBack";
            go2.transform.position   = centre + norm * (wT * 0.51f);
            go2.transform.rotation   = Quaternion.LookRotation(-norm, Vector3.up);
            go2.transform.localScale = new Vector3(len, dH, 1f);
            var col2 = go2.GetComponent<Collider>(); if (col2) Destroy(col2);
            var r2 = go2.GetComponent<Renderer>();
            r2.material = doorMarkerMat;
            r2.material.color = new Color(0.1f, 0.9f, 0.2f, 0.4f);
            go2.transform.SetParent(go.transform, true);

            var marker      = go.AddComponent<DoorMarker>();
            marker.lineData  = ld;
            marker.worldA    = a;
            marker.worldB    = b;
            marker.wallNorm  = norm;
            marker.doorHeight = dH;

            spawnedDoorMarkers.Add(marker);
        }
    }

    // ── Build a proper door opening with lintel + side jambs ───────────
    void BuildDoorOpening(ProceduralMesh meshGen,
                          Vector3 a, Vector3 b, Vector3 dir, Vector3 norm,
                          float doorH, float doorW, float wH, float wT)
    {
        float len   = Vector3.Distance(a, b);
        float halfD = Mathf.Min(doorW, len) * 0.5f;
        Vector3 mid    = (a + b) * 0.5f;
        Vector3 dStart = mid - dir * halfD;   // left edge of opening (hinge side)
        Vector3 dEnd   = mid + dir * halfD;   // right edge of opening

        // Left filler (full height solid wall left of opening)
        if (Vector3.Distance(a, dStart) > 0.02f)
            meshGen.AddWallBox(a, dStart, norm, wH, wT, 0f, SUB_WALL);

        // Lintel — the piece ABOVE the opening only (no sill at bottom).
        // addBottom:true closes the underside face that is visible when
        // the player looks up through the door opening from below.
        float lintelH = wH - doorH;
        if (lintelH > 0.02f)
            meshGen.AddWallBox(dStart, dEnd, norm, lintelH, wT, doorH, SUB_WALL,
                               addBottom: true);

        // Right filler (full height solid wall right of opening)
        if (Vector3.Distance(dEnd, b) > 0.02f)
            meshGen.AddWallBox(dEnd, b, norm, wH, wT, 0f, SUB_WALL);
        // NOTE: NO jamb boxes — they block the player and create paper walls
    }

    // Find door marker matching a line
    DoorMarker FindDoorMarkerForLine(Vector3 a, Vector3 b)
    {
        foreach (var m in spawnedDoorMarkers)
        {
            if (m == null) continue;
            if ((Vector3.Distance(m.worldA, a) < 0.1f && Vector3.Distance(m.worldB, b) < 0.1f) ||
                (Vector3.Distance(m.worldA, b) < 0.1f && Vector3.Distance(m.worldB, a) < 0.1f))
                return m;
        }
        return null;
    }

    // ── Rebuild mesh for one door marker ─────────────────────────────
    public void RebuildDoor(DoorMarker marker, float newDoorH, float newDoorW)
    {
        marker.doorHeight     = newDoorH;
        marker.savedDoorWidth = newDoorW;

        float wH = wallHeight;
        float wT = wallThickness;

        float minX= float.MaxValue, maxX= float.MinValue;
        float minZ= float.MaxValue, maxZ= float.MinValue;
        foreach (var ld in _lastData.lines)
        {
            if (ld.type != "wall") continue;
            float ax=(ld.x1-_lastCX)*_lastSCALE, az=(ld.y1-_lastCZ)*_lastSCALE;
            float bx=(ld.x2-_lastCX)*_lastSCALE, bz=(ld.y2-_lastCZ)*_lastSCALE;
            minX=Mathf.Min(minX,ax,bx); maxX=Mathf.Max(maxX,ax,bx);
            minZ=Mathf.Min(minZ,az,bz); maxZ=Mathf.Max(maxZ,az,bz);
        }
        minX-=wT; minZ-=wT; maxX+=wT; maxZ+=wT;

        var meshGen = new ProceduralMesh();

        foreach (var ld in _lastData.lines)
        {
            float wx1=(ld.x1-_lastCX)*_lastSCALE, wz1=(ld.y1-_lastCZ)*_lastSCALE;
            float wx2=(ld.x2-_lastCX)*_lastSCALE, wz2=(ld.y2-_lastCZ)*_lastSCALE;
            Vector3 a = new Vector3(wx1, 0, -wz1);
            Vector3 b = new Vector3(wx2, 0, -wz2);
            float len = Vector3.Distance(a, b);
            if (len < 0.05f) continue;
            Vector3 dir2  = (b - a).normalized;
            Vector3 norm2 = new Vector3(-dir2.z, 0, dir2.x);

            bool isThis = (Vector3.Distance(a, marker.worldA) < 0.1f &&
                           Vector3.Distance(b, marker.worldB) < 0.1f);

            switch (ld.type)
            {
                case "wall":
                    meshGen.AddWallBox(a, b, norm2, wH, wT, 0f, SUB_WALL);
                    break;
                case "window":
                {
                    WindowMarker wm = FindMarkerForLine(a, b);
                    if (wm != null && wm.isPlaced)
                    {
                        float oCut  = (wm.savedWinWidth > 0f && wm.savedWinWidth < len) ? wm.savedWinWidth : len;
                        float oHalf = oCut * 0.5f;
                        Vector3 oMid = (a + b) * 0.5f;
                        Vector3 oS   = oMid - dir2 * oHalf;
                        Vector3 oE   = oMid + dir2 * oHalf;
                        if (Vector3.Distance(a, oS) > 0.02f)
                            meshGen.AddWallBox(a, oS, norm2, wH, wT, 0f, SUB_WALL);
                        meshGen.AddWallBox(oS, oE, norm2, wm.currentSill, wT, 0f, SUB_WALL);
                        meshGen.AddWallBox(oS, oE, norm2, wH - wm.currentTop, wT, wm.currentTop, SUB_WALL);
                        if (Vector3.Distance(oE, b) > 0.02f)
                            meshGen.AddWallBox(oE, b, norm2, wH, wT, 0f, SUB_WALL);
                    }
                    else
                        meshGen.AddWallBox(a, b, norm2, wH, wT, 0f, SUB_WALL);
                    break;
                }
                case "door":
                {
                    float dH4 = isThis ? newDoorH : wH * 0.85f;
                    float dW4 = isThis ? newDoorW : len;
                    // Check other placed doors
                    if (!isThis)
                    {
                        DoorMarker dm4 = FindDoorMarkerForLine(a, b);
                        if (dm4 != null && dm4.isPlaced)
                        { dH4 = dm4.doorHeight; dW4 = dm4.savedDoorWidth > 0f ? dm4.savedDoorWidth : len; }
                    }
                    BuildDoorOpening(meshGen, a, b, dir2, norm2, dH4, dW4, wH, wT);
                    break;
                }
            }
        }

        float fW2 = (maxX-minX)/textureTileSize;
        float fD2 = (maxZ-minZ)/textureTileSize;
        meshGen.AddFlat(
            new Vector3(minX,0,-minZ),new Vector3(maxX,0,-minZ),
            new Vector3(maxX,0,-maxZ),new Vector3(minX,0,-maxZ),
            SUB_FLOOR, normalUp:true, uvScale: new Vector2(fW2,fD2));
        meshGen.AddFlat(
            new Vector3(minX,wH,-minZ),new Vector3(maxX,wH,-minZ),
            new Vector3(maxX,wH,-maxZ),new Vector3(minX,wH,-maxZ),
            SUB_CEILING, normalUp:false, uvScale: new Vector2(fW2,fD2));

        Mesh mesh = meshGen.Build();
        var mf = houseContainer.GetComponent<MeshFilter>();
        if (mf) mf.mesh = mesh;
        var mc = houseContainer.GetComponent<MeshCollider>();
        if (mc) mc.sharedMesh = mesh;
    }

    // Find spawned marker matching a wall line
    WindowMarker FindMarkerForLine(Vector3 a, Vector3 b)
    {
        foreach (var m in spawnedMarkers)
        {
            if (m == null) continue;
            if ((Vector3.Distance(m.worldA, a) < 0.1f && Vector3.Distance(m.worldB, b) < 0.1f) ||
                (Vector3.Distance(m.worldA, b) < 0.1f && Vector3.Distance(m.worldB, a) < 0.1f))
                return m;
        }
        return null;
    }
}

// ── Procedural mesh accumulator ───────────────────────────────────────────────
public class ProceduralMesh
{
    const int NSUBS = 5;
    List<Vector3> verts = new List<Vector3>();
    List<Vector2> uvs   = new List<Vector2>();
    List<int>[]   tris;

    public ProceduralMesh()
    {
        tris = new List<int>[NSUBS];
        for (int i = 0; i < NSUBS; i++) tris[i] = new List<int>();
    }

    public void AddWallBox(Vector3 a, Vector3 b, Vector3 norm,
                           float height, float thickness,
                           float yOffset = 0f, int sub = 0, float offsetN = 0f,
                           bool addBottom = false)
    {
        Vector3 half = norm * (thickness / 2f + offsetN);
        Vector3 a0=a+half+Vector3.up*yOffset, b0=b+half+Vector3.up*yOffset;
        Vector3 a1=a0+Vector3.up*height,      b1=b0+Vector3.up*height;
        Vector3 c0=a-half+Vector3.up*yOffset, d0=b-half+Vector3.up*yOffset;
        Vector3 c1=c0+Vector3.up*height,      d1=d0+Vector3.up*height;
        float   L = Vector3.Distance(a, b);

        AddQuad(a0,b0,b1,a1, sub, new Vector2(L,       height));
        AddQuad(d0,c0,c1,d1, sub, new Vector2(L,       height));
        AddQuad(c0,a0,a1,c1, sub, new Vector2(thickness,height));
        AddQuad(b0,d0,d1,b1, sub, new Vector2(thickness,height));
        AddQuad(a1,b1,d1,c1, sub, new Vector2(L,       thickness)); // top
        // Bottom face — only needed for floating pieces like the door lintel,
        // where the underside is visible from below. Normal walls sit on the
        // floor so their bottom is hidden and this is skipped for performance.
        if (addBottom)
            AddQuad(c0,d0,b0,a0, sub, new Vector2(L, thickness));
    }

    public void AddFlat(Vector3 v0,Vector3 v1,Vector3 v2,Vector3 v3, int sub, bool normalUp, Vector2 uvScale = default)
    {
        Vector2 uv = (uvScale == default) ? Vector2.one : uvScale;
        if (normalUp) AddQuad(v0,v1,v2,v3, sub, uv);
        else          AddQuad(v3,v2,v1,v0, sub, uv);
    }

    public void AddGlassQuad(Vector3 bl,Vector3 br,Vector3 tl,Vector3 tr, int sub)
    {
        AddQuad(bl,br,tr,tl, sub, Vector2.one);
        AddQuad(tl,tr,br,bl, sub, Vector2.one);
    }

    void AddQuad(Vector3 v0,Vector3 v1,Vector3 v2,Vector3 v3, int sub, Vector2 uvScale)
    {
        int i = verts.Count;
        verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
        uvs.Add(new Vector2(0,0));
        uvs.Add(new Vector2(uvScale.x,0));
        uvs.Add(new Vector2(uvScale.x,uvScale.y));
        uvs.Add(new Vector2(0,uvScale.y));
        tris[sub].AddRange(new[]{ i,i+1,i+2, i,i+2,i+3 });
    }

    public Mesh Build()
    {
        var m          = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.vertices     = verts.ToArray();
        m.uv           = uvs.ToArray();
        m.subMeshCount = NSUBS;
        for (int i = 0; i < NSUBS; i++) m.SetTriangles(tris[i].ToArray(), i);
        m.RecalculateNormals();
        m.RecalculateTangents();
        m.RecalculateBounds();
        return m;
    }
}