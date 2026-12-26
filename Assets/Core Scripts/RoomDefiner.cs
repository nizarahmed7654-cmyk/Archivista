// RoomDefiner.cs
// Handles the RoomSelect editor tool.
// Attach this component to a dedicated GameObject in the scene (e.g. "RoomDefiner").
// Assign all Inspector fields.

using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public class RoomDefiner : MonoBehaviour
{
    // ── Inspector references ──────────────────────────────────────────────────
    [Header("Core References")]
    public SceneFlowManager manager;

    /// <summary>
    /// A RectTransform that sits BELOW lineContainer in the sibling order.
    /// All room fill polygons are spawned here.
    /// </summary>
    public RectTransform roomFillContainer;

    [Header("UI Buttons")]
    /// <summary>
    /// Button to confirm the current line selection and close the room.
    /// Set it inactive by default.
    /// </summary>
    public Button confirmRoomBtn;

    [Header("Name Prompt UI")]
    public GameObject     namePromptPanel;
    public TMP_InputField roomNameInput;
    public Button         confirmNameBtn;
    public Button         cancelNameBtn;

    // ── Room tint palette (up to 8 rooms) ────────────────────────────────────
    static readonly Color[] ROOM_COLORS =
    {
        new Color(1.00f, 0.40f, 0.40f, 0.22f), // red
        new Color(0.40f, 0.70f, 1.00f, 0.22f), // blue
        new Color(0.40f, 1.00f, 0.40f, 0.22f), // green
        new Color(1.00f, 0.80f, 0.20f, 0.22f), // yellow
        new Color(0.90f, 0.40f, 1.00f, 0.22f), // purple
        new Color(0.30f, 1.00f, 0.85f, 0.22f), // teal
        new Color(1.00f, 0.55f, 0.10f, 0.22f), // orange
        new Color(0.60f, 0.60f, 1.00f, 0.22f), // lavender
    };

    // ── Runtime tracing state ─────────────────────────────────────────────────
    private List<EditableLine>      loopLines    = new List<EditableLine>();
    private List<Vector2>           loopPoints   = new List<Vector2>(); // ordered vertices
    // Stores the effective (possibly trimmed) sub-segment endpoints for each
    // entry in loopLines — parallel list, always same length.
    private List<(Vector2 p1, Vector2 p2)> loopSegments = new List<(Vector2, Vector2)>();

    // Ghost line visual
    private GameObject    ghostLineObj;
    private RectTransform ghostRT;

    // Pending room waiting for a name
    private RoomData   pendingRoom;
    private GameObject pendingFill; // the colored rectangle shown in editor

    // ── Unity lifecycle ───────────────────────────────────────────────────────
    void Start()
    {
        if (namePromptPanel) namePromptPanel.SetActive(false);
        if (confirmNameBtn)  confirmNameBtn.onClick.AddListener(OnNameConfirmed);
        if (cancelNameBtn)   cancelNameBtn.onClick.AddListener(OnNameCancelled);
        if (confirmRoomBtn)
        {
            confirmRoomBtn.onClick.AddListener(OnConfirmRoomClicked);
            confirmRoomBtn.gameObject.SetActive(false);
        }
    }

    public void OnToolChanged(EditTool newTool)
    {
        if (newTool != EditTool.RoomSelect)
        {
            ResetLoop();
            if (confirmRoomBtn) confirmRoomBtn.gameObject.SetActive(false);
            if (ghostLineObj) ghostLineObj.SetActive(false);
        }
        else
        {
            UpdateUI();
        }
    }

    public void OnLineClicked(EditableLine line, Vector2 clickPt)
    {
        // ── Second click on an already-selected line: extend its segment ────────
        if (loopLines.Contains(line))
        {
            TryExtendSegment(line);
            return;
        }

        // ── Trim to the clicked sub-segment ──────────────────────────────────
        (Vector2 segP1, Vector2 segP2) = GetClickedSegment(line, clickPt);

        if (loopLines.Count == 0)
        {
            loopLines.Add(line);
            loopSegments.Add((segP1, segP2));
            loopPoints.Add(segP1);
            loopPoints.Add(segP2);
            line.SetRoomHighlight(true, segP1, segP2);
            ShowStatus("Line 1 selected. Click the next wall (in order around the room).");
            UpdateUI();
            return;
        }

        // ── Intersection-first chaining ───────────────────────────────────────
        // The user clicks in perimeter order (CW or CCW).
        // 1. Try to find the exact corner via infinite-line intersection.
        //    This handles every 90-degree or angled corner perfectly.
        // 2. If lines are parallel (same-side wall split by a door/window),
        //    fall back to bridging the nearest pair of endpoints.

        EditableLine prevLine = loopLines[loopLines.Count - 1];
        (Vector2 prevP1, Vector2 prevP2) prevSeg = loopSegments[loopSegments.Count - 1];

        Vector2 cornerPt;
        Vector2 newOpenEnd;

        if (TryIntersectSegments(prevSeg.prevP1, prevSeg.prevP2, segP1, segP2, out cornerPt))
        {
            // Clean intersection found → the corner IS the intersection point.
            // The far end of the new segment (away from the corner) is the new open end.
            float d1 = Vector2.Distance(segP1, cornerPt);
            float d2 = Vector2.Distance(segP2, cornerPt);
            newOpenEnd = (d1 >= d2) ? segP1 : segP2;
        }
        else
        {
            // Parallel lines — door/window gap on the same wall.
            // Bridge: connect the nearest pair of endpoints.
            float d11 = Vector2.Distance(prevSeg.prevP1, segP1);
            float d12 = Vector2.Distance(prevSeg.prevP1, segP2);
            float d21 = Vector2.Distance(prevSeg.prevP2, segP1);
            float d22 = Vector2.Distance(prevSeg.prevP2, segP2);

            float minD = Mathf.Min(d11, d12, d21, d22);
            if      (minD == d11) { cornerPt = prevSeg.prevP1; newOpenEnd = segP2; }
            else if (minD == d12) { cornerPt = prevSeg.prevP1; newOpenEnd = segP1; }
            else if (minD == d21) { cornerPt = prevSeg.prevP2; newOpenEnd = segP2; }
            else                  { cornerPt = prevSeg.prevP2; newOpenEnd = segP1; }
        }

        // On the very first connection we also need to choose the loop's fixed start.
        if (loopLines.Count == 1)
        {
            // The start is the endpoint of segment 0 that is FURTHEST from cornerPt.
            float d1 = Vector2.Distance(prevSeg.prevP1, cornerPt);
            float d2 = Vector2.Distance(prevSeg.prevP2, cornerPt);
            loopPoints[0] = (d1 >= d2) ? prevSeg.prevP1 : prevSeg.prevP2;
            loopPoints[1] = cornerPt;
            loopPoints.Add(newOpenEnd);
        }
        else
        {
            // Snap the existing open end to the computed corner, add new open end.
            loopPoints[loopPoints.Count - 1] = cornerPt;
            loopPoints.Add(newOpenEnd);
        }

        loopLines.Add(line);
        loopSegments.Add((segP1, segP2));
        line.SetRoomHighlight(true, segP1, segP2);
        ShowStatus($"{loopLines.Count} line(s) selected. Click next wall or Confirm.");

        UpdateGhost();
        UpdateUI();
    }

    bool TryIntersectSegments(Vector2 a1, Vector2 a2, Vector2 b1, Vector2 b2, out Vector2 pt)
    {
        pt = Vector2.zero;
        Vector2 d1    = a2 - a1;
        Vector2 d2    = b2 - b1;
        float   cross = d1.x * d2.y - d1.y * d2.x;

        if (Mathf.Abs(cross) < 0.5f) return false; // parallel / nearly parallel

        Vector2 diff = b1 - a1;
        float   t    = (diff.x * d2.y - diff.y * d2.x) / cross;
        pt = a1 + t * d1;
        return true;
    }

    /// <summary>
    /// Called when the user clicks a line that is already in the loop.
    /// Extends the matching segment (first or last) to the next intersection
    /// point along that wall. This lets you expand the boundary when two
    /// adjacent walls share the same room.
    /// </summary>
    void TryExtendSegment(EditableLine line)
    {
        int idx = loopLines.IndexOf(line);
        // We support extending only the last segment (open end)
        // or the first segment (fixed start) — the two free ends of the chain.
        bool isLast  = (idx == loopLines.Count - 1);
        bool isFirst = (idx == 0);
        if (!isLast && !isFirst) return;

        // Compute all split parameters along this wall
        Vector2 lineVec = line.P2 - line.P1;
        float   lineLen = lineVec.magnitude;
        if (lineLen < 1f) return;

        var splits = new List<float> { 0f, 1f };
        foreach (var other in manager.GetAllLines())
        {
            if (other == line) continue;
            Vector2 d1    = line.P2  - line.P1;
            Vector2 d2    = other.P2 - other.P1;
            float   cross = d1.x * d2.y - d1.y * d2.x;
            if (Mathf.Abs(cross) < 0.01f) continue;
            Vector2 diff = other.P1 - line.P1;
            float   t    = (diff.x * d2.y - diff.y * d2.x) / cross;
            float   s    = (diff.x * d1.y - diff.y * d1.x) / cross;
            if (t > 0.01f && t < 0.99f && s >= -0.08f && s <= 1.08f)
                splits.Add(Mathf.Clamp01(t));
        }
        splits.Sort();
        for (int i = splits.Count - 1; i > 0; i--)
            if (splits[i] - splits[i - 1] < 0.005f) splits.RemoveAt(i);

        // Current segment endpoints as parameters along the line
        (Vector2 sp1, Vector2 sp2) cur = loopSegments[idx];
        float tSp1 = Vector2.Dot(cur.sp1 - line.P1, lineVec) / (lineLen * lineLen);
        float tSp2 = Vector2.Dot(cur.sp2 - line.P1, lineVec) / (lineLen * lineLen);
        tSp1 = Mathf.Clamp01(tSp1);
        tSp2 = Mathf.Clamp01(tSp2);

        if (isLast)
        {
            // Open end is loopPoints[last], which corresponds to whichever of
            // sp1/sp2 the chaining set as newOpenEnd. Find the parameter of the
            // open end and extend to the NEXT split in that direction.
            Vector2 openEnd = loopPoints[loopPoints.Count - 1];
            float tOpen = Vector2.Dot(openEnd - line.P1, lineVec) / (lineLen * lineLen);
            tOpen = Mathf.Clamp01(tOpen);

            // Determine direction: open end is at tSp1 or tSp2?
            bool openIsSp2 = (Mathf.Abs(tOpen - tSp2) < Mathf.Abs(tOpen - tSp1));
            float tFixed  = openIsSp2 ? tSp1 : tSp2;

            // Direction from fixed end toward open end
            float dir = tOpen - tFixed;
            if (Mathf.Abs(dir) < 0.001f) return;

            // Find the next split beyond tOpen in that direction
            float tNext = tOpen;
            if (dir > 0)
            {
                foreach (float t in splits)
                    if (t > tOpen + 0.002f) { tNext = t; break; }
            }
            else
            {
                for (int i = splits.Count - 1; i >= 0; i--)
                    if (splits[i] < tOpen - 0.002f) { tNext = splits[i]; break; }
            }

            if (Mathf.Approximately(tNext, tOpen)) return; // already at the end

            Vector2 newOpenEnd = Vector2.Lerp(line.P1, line.P2, tNext);
            Vector2 newFixed   = Vector2.Lerp(line.P1, line.P2, tFixed);

            loopSegments[idx] = (newFixed, newOpenEnd);
            loopPoints[loopPoints.Count - 1] = newOpenEnd;
            line.SetRoomHighlight(true, newFixed, newOpenEnd);
        }
        else // isFirst
        {
            // The fixed start is loopPoints[0].
            Vector2 fixedStart = loopPoints[0];
            float tStart = Vector2.Dot(fixedStart - line.P1, lineVec) / (lineLen * lineLen);
            tStart = Mathf.Clamp01(tStart);

            // The other end of segment 0 is the junction (loopPoints[1])
            float tJunction = Mathf.Abs(tStart - tSp1) < Mathf.Abs(tStart - tSp2) ? tSp2 : tSp1;

            // Direction: start extends AWAY from the junction
            float dir = tStart - tJunction;
            if (Mathf.Abs(dir) < 0.001f) return;

            float tNext = tStart;
            if (dir > 0)
            {
                foreach (float t in splits)
                    if (t > tStart + 0.002f) { tNext = t; break; }
            }
            else
            {
                for (int i = splits.Count - 1; i >= 0; i--)
                    if (splits[i] < tStart - 0.002f) { tNext = splits[i]; break; }
            }

            if (Mathf.Approximately(tNext, tStart)) return;

            Vector2 newStart   = Vector2.Lerp(line.P1, line.P2, tNext);
            Vector2 newJunction = Vector2.Lerp(line.P1, line.P2, tJunction);

            loopSegments[idx] = (newStart, newJunction);
            loopPoints[0] = newStart;
            line.SetRoomHighlight(true, newStart, newJunction);
        }

        ShowStatus($"Segment extended. Click next wall or Confirm.");
        UpdateGhost();
    }

    /// <summary>
    /// Returns the sub-segment of <paramref name="line"/> that contains
    /// <paramref name="clickPt"/> (in lineContainer local space), clipped on
    /// both sides to the nearest T-intersection with any other line in the scene.
    ///
    /// How it works:
    ///   1. Project clickPt onto line → parameter tClick ∈ [0,1].
    ///   2. For every other line, solve for the crossing parameter t on this
    ///      line. Keep only crossings that are strictly inside the segment
    ///      AND whose partner parameter s confirms the other line actually
    ///      reaches this line (not just an extended-line ghost hit).
    ///   3. Sort split points, find the interval [tLow, tHigh] containing
    ///      tClick, return the interpolated endpoints.
    /// </summary>
    (Vector2 p1, Vector2 p2) GetClickedSegment(EditableLine line, Vector2 clickPt)
    {
        Vector2 lineVec = line.P2 - line.P1;
        float   lineLen = lineVec.magnitude;
        if (lineLen < 1f) return (line.P1, line.P2);

        // Parameter of the click along the line (0 = P1, 1 = P2)
        float tClick = Vector2.Dot(clickPt - line.P1, lineVec) / (lineLen * lineLen);
        tClick = Mathf.Clamp01(tClick);

        // Seed with the natural endpoints
        var splits = new List<float> { 0f, 1f };

        foreach (var other in manager.GetAllLines())
        {
            if (other == line) continue;

            Vector2 d1    = line.P2  - line.P1;
            Vector2 d2    = other.P2 - other.P1;
            float   cross = d1.x * d2.y - d1.y * d2.x;
            if (Mathf.Abs(cross) < 0.01f) continue; // parallel — no crossing

            Vector2 diff = other.P1 - line.P1;
            float   t    = (diff.x * d2.y - diff.y * d2.x) / cross; // on THIS line
            float   s    = (diff.x * d1.y - diff.y * d1.x) / cross; // on OTHER line

            // t must be strictly inside this segment; s must confirm the other
            // line physically reaches this one (generous tolerance for thick walls).
            if (t > 0.01f && t < 0.99f && s >= -0.08f && s <= 1.08f)
                splits.Add(Mathf.Clamp01(t));
        }

        splits.Sort();

        // Deduplicate splits that are very close together
        for (int i = splits.Count - 1; i > 0; i--)
            if (splits[i] - splits[i - 1] < 0.005f)
                splits.RemoveAt(i);

        // Find the interval [tLow, tHigh] that brackets tClick
        float tLow = 0f, tHigh = 1f;
        for (int i = 0; i < splits.Count - 1; i++)
        {
            if (tClick >= splits[i] - 0.001f && tClick <= splits[i + 1] + 0.001f)
            {
                tLow  = splits[i];
                tHigh = splits[i + 1];
                break;
            }
        }

        return (Vector2.Lerp(line.P1, line.P2, tLow),
                Vector2.Lerp(line.P1, line.P2, tHigh));
    }

    void UpdateUI()
    {
        if (confirmRoomBtn)
        {
            confirmRoomBtn.gameObject.SetActive(loopLines.Count > 0);
            confirmRoomBtn.interactable = loopLines.Count >= 3;
        }
    }

    // ── Ghost Line ────────────────────────────────────────────────────────────
    void UpdateGhost()
    {
        if (loopPoints.Count < 2)
        {
            if (ghostLineObj) ghostLineObj.SetActive(false);
            return;
        }

        Vector2 loopStart = loopPoints[0];
        Vector2 openEnd   = loopPoints[loopPoints.Count - 1];

        if (Vector2.Distance(loopStart, openEnd) < 5f)
        {
            if (ghostLineObj) ghostLineObj.SetActive(false); // Closed
            return;
        }

        if (ghostLineObj == null)
        {
            ghostLineObj = new GameObject("GhostLine");
            ghostLineObj.transform.SetParent(roomFillContainer, false);
            ghostRT = ghostLineObj.AddComponent<RectTransform>();
            ghostRT.anchorMin = Vector2.zero;
            ghostRT.anchorMax = Vector2.zero;
            ghostRT.pivot = new Vector2(0f, 0.5f);

            var img = ghostLineObj.AddComponent<RawImage>();
            img.texture = BuildStripeTexture(8);
            img.color = new Color(1f, 0.9f, 0f, 0.8f);
            img.raycastTarget = false;
        }

        ghostLineObj.SetActive(true);
        float len = Vector2.Distance(openEnd, loopStart);
        float ang = Mathf.Atan2(loopStart.y - openEnd.y, loopStart.x - openEnd.x) * Mathf.Rad2Deg;

        ghostRT.anchoredPosition = openEnd;
        ghostRT.sizeDelta = new Vector2(len, 6f);
        ghostRT.localEulerAngles = new Vector3(0, 0, ang);

        // Tile the stripe
        var rImg = ghostLineObj.GetComponent<RawImage>();
        rImg.uvRect = new Rect(0, 0, len / 12f, 1f);
    }

    // ── Room confirmation ─────────────────────────────────────────────────────
    void OnConfirmRoomClicked()
    {
        if (loopPoints.Count < 3) return;

        // The polygon closes by connecting loopPoints[last] back to loopPoints[0].
        // We DON'T snap those points to an intersection here — the ghost line already
        // shows the exact closing edge, and the polygon is correct as-is.
        // Just remove any accidental duplicate closing vertex.
        if (loopPoints.Count > 3 &&
            Vector2.Distance(loopPoints[0], loopPoints[loopPoints.Count - 1]) < 0.5f)
        {
            loopPoints.RemoveAt(loopPoints.Count - 1);
        }

        if (ghostLineObj) ghostLineObj.SetActive(false);
        if (confirmRoomBtn) confirmRoomBtn.gameObject.SetActive(false);

        // Gather line indices from the manager's full list
        List<EditableLine> allLines = manager.GetAllLines();
        int[] indices = loopLines
            .Select(l => allLines.IndexOf(l))
            .Where(i => i >= 0)
            .ToArray();

        if (indices.Length == 0)
        {
            Debug.LogWarning("[RoomDefiner] Could not resolve line indices. Room not saved.");
            ResetLoop();
            return;
        }

        // Pick tint color
        int    roomCount  = manager.GetRoomCount();
        Color  tint       = ROOM_COLORS[roomCount % ROOM_COLORS.Length];
        string defaultName = "Room " + (roomCount + 1);

        float imgW = manager.loadedData.image_width > 0 ? manager.loadedData.image_width : 1f;
        float imgH = manager.loadedData.image_height > 0 ? manager.loadedData.image_height : 1f;
        float uiW = manager.floorPlanImage != null ? manager.floorPlanImage.rectTransform.rect.width : 700f;
        float uiH = manager.floorPlanImage != null ? manager.floorPlanImage.rectTransform.rect.height : 700f;

        List<Vector2> imagePoly = new List<Vector2>();
        foreach (var p in loopPoints)
        {
            float ix = (p.x / uiW + 0.5f) * imgW;
            float iy = (0.5f - p.y / uiH) * imgH;
            imagePoly.Add(new Vector2(ix, iy));
        }

        pendingRoom = new RoomData
        {
            roomId      = System.Guid.NewGuid().ToString(),
            roomName    = defaultName,
            lineIndices = indices,
            colorR      = tint.r,
            colorG      = tint.g,
            colorB      = tint.b,
            polygon     = imagePoly.ToArray() // Exact mathematical polygon in Image Space!
        };

        // Draw a custom polygon fill in the editor
        pendingFill = DrawFill(loopPoints, tint);

        // Show name prompt
        ShowNamePrompt(defaultName);
        ShowStatus("Name the room and press Confirm.");
    }

    // ── Name prompt callbacks ─────────────────────────────────────────────────
    void ShowNamePrompt(string defaultName)
    {
        if (namePromptPanel == null) return;
        namePromptPanel.SetActive(true);
        if (roomNameInput) { roomNameInput.text = defaultName; roomNameInput.Select(); }
    }

    void OnNameConfirmed()
    {
        if (pendingRoom == null) return;

        string typed = roomNameInput != null ? roomNameInput.text.Trim() : "";
        if (!string.IsNullOrEmpty(typed)) pendingRoom.roomName = typed;

        // Update the fill label (name shown over the polygon)
        if (pendingFill != null)
        {
            var lbl = pendingFill.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl) lbl.text = pendingRoom.roomName;
        }

        manager.RegisterRoom(pendingRoom);

        // Ownership of pendingFill transferred to the scene — don't destroy it
        pendingFill = null;
        pendingRoom = null;

        if (namePromptPanel) namePromptPanel.SetActive(false);
        ResetLoop();
        ShowStatus("Room saved. Select more lines or switch tool.");
    }

    void OnNameCancelled()
    {
        // Destroy the fill and discard the pending room
        if (pendingFill) Destroy(pendingFill);
        pendingFill = null;
        pendingRoom = null;

        if (namePromptPanel) namePromptPanel.SetActive(false);
        ResetLoop();
        ShowStatus("Room cancelled.");
    }

    // ── Loop reset (called after confirm or cancel) ───────────────────────────
    public void ResetLoop()
    {
        foreach (var l in loopLines) l.SetRoomHighlight(false);
        loopLines.Clear();
        loopSegments.Clear();
        loopPoints.Clear();
        if (ghostLineObj) ghostLineObj.SetActive(false);
    }

    GameObject DrawFill(List<Vector2> pts, Color tint)
    {
        var go = new GameObject("RoomFill");
        go.transform.SetParent(roomFillContainer, false);
        var rt = go.AddComponent<RectTransform>();
        // Stretch-fill roomFillContainer with a centred pivot so that
        // local (0,0) of this RectTransform matches the centre-origin
        // coordinate space that EditableLine / loopPoints use.
        rt.anchorMin        = Vector2.zero;
        rt.anchorMax        = Vector2.one;
        rt.pivot            = new Vector2(0.5f, 0.5f);
        rt.offsetMin        = Vector2.zero;
        rt.offsetMax        = Vector2.zero;

        var pg = go.AddComponent<RoomPolygonGraphic>();
        pg.polygon = new List<Vector2>(pts);
        pg.color = tint;

        // Mask the children so stripes only appear inside the polygon
        var mask = go.AddComponent<Mask>();
        mask.showMaskGraphic = true;

        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        float cx = 0, cy = 0;
        foreach (var p in pts)
        {
            if (p.x < minX) minX = p.x;  if (p.x > maxX) maxX = p.x;
            if (p.y < minY) minY = p.y;  if (p.y > maxY) maxY = p.y;
            cx += p.x; cy += p.y;
        }
        if (pts.Count > 0) { cx /= pts.Count; cy /= pts.Count; }

        // Diagonal stripe overlay
        var stripeGO = new GameObject("Stripe");
        stripeGO.transform.SetParent(go.transform, false);
        var srt = stripeGO.AddComponent<RectTransform>();
        srt.anchorMin = Vector2.zero;
        srt.anchorMax = Vector2.zero;
        srt.pivot = Vector2.zero;
        srt.anchoredPosition = new Vector2(minX, minY);
        srt.sizeDelta = new Vector2(maxX - minX, maxY - minY);

        var sImg = stripeGO.AddComponent<RawImage>();
        sImg.texture = BuildStripeTexture(8);
        sImg.uvRect = new Rect(0, 0, (maxX - minX) / 8f, (maxY - minY) / 8f);
        sImg.color = new Color(tint.r, tint.g, tint.b, 0.30f);
        sImg.raycastTarget = false;

        var lblGO = new GameObject("RoomLabel");
        lblGO.transform.SetParent(go.transform, false);
        var lrt = lblGO.AddComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.zero;
        lrt.pivot = new Vector2(0.5f, 0.5f);
        lrt.anchoredPosition = new Vector2(cx, cy);
        lrt.sizeDelta = new Vector2(200, 50);

        var lbl = lblGO.AddComponent<TextMeshProUGUI>();
        lbl.text = "…";
        lbl.fontSize = 14f;
        lbl.color = new Color(1f, 1f, 1f, 0.85f);
        lbl.alignment = TextAlignmentOptions.Center;
        lbl.fontStyle = FontStyles.Bold;
        lbl.raycastTarget = false;

        return go;
    }

    // ── Texture helpers ───────────────────────────────────────────────────────
    Texture2D BuildStripeTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode   = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Point;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool stripe = ((x + y) % 4 == 0);
                tex.SetPixel(x, y, stripe ? new Color(1f, 1f, 1f, 0.5f) : Color.clear);
            }
        tex.Apply();
        return tex;
    }

    // ── Status helper ─────────────────────────────────────────────────────────
    void ShowStatus(string msg)
    {
        if (manager) manager.SetEditorStatus(msg);
    }
}