// FPMGridOverlay.cs  v1.1
// FIX: The grid RectTransform is forced to 8000×8000 canvas units in Awake.
//      At the minimum zoom (0.3×) this covers ~2666px on a 1080p screen,
//      so its edges are never visible inside the viewport — eliminating the
//      "duplicated border" line that appeared when zooming in/out.
//
//      Dots are now drawn only at MAJOR intersections to stay safely under
//      Unity's 65 535-vertex-index limit for a single UI mesh.

using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class FPMGridOverlay : Graphic
{
    // ── Inspector ─────────────────────────────────────────────────────────────
    [Header("Grid Settings")]
    [Tooltip("Canvas pixels between each grid line (at zoom 1 = 1 metre).")]
    public float cellSize = 80f;

    [Header("Appearance")]
    public Color  majorLineColor = new Color(0.25f, 0.32f, 0.50f, 0.30f);
    public Color  minorLineColor = new Color(0.25f, 0.32f, 0.50f, 0.12f);
    public Color  dotColor       = new Color(0.40f, 0.50f, 0.70f, 0.35f);
    public float  lineThickness  = 1f;
    public float  dotRadius      = 2.5f;
    public int    majorEvery     = 5;   // 1 major cell = 5 minor cells = 5 m

    // ── FIX: force a large rect so edges stay off-screen at any zoom ──────────
    // The value 8000 handles min-zoom 0.3 on screens up to ~2400 px wide.
    // Increase to 12000 if your project allows zooming further out.
    private const float GRID_EXTENT = 8000f;

    protected override void Awake()
    {
        base.Awake();
        var rt = GetComponent<RectTransform>();
        // Centre-anchored, no stretching — the grid is just a large fixed square.
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot     = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(GRID_EXTENT, GRID_EXTENT);
    }

    // ── Graphic override: populate mesh ───────────────────────────────────────
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect  r     = rectTransform.rect;
        float left  = r.xMin;
        float right = r.xMax;
        float bot   = r.yMin;
        float top   = r.yMax;

        int colStart = Mathf.FloorToInt(left  / cellSize);
        int colEnd   = Mathf.CeilToInt (right / cellSize);
        int rowStart = Mathf.FloorToInt(bot   / cellSize);
        int rowEnd   = Mathf.CeilToInt (top   / cellSize);

        // ── Vertical lines ───────────────────────────────────────────────────
        for (int col = colStart; col <= colEnd; col++)
        {
            float x   = col * cellSize;
            bool  maj = (col % majorEvery == 0);
            AddLine(vh, new Vector2(x, bot), new Vector2(x, top), lineThickness, maj ? majorLineColor : minorLineColor);
        }

        // ── Horizontal lines ─────────────────────────────────────────────────
        for (int row = rowStart; row <= rowEnd; row++)
        {
            float y   = row * cellSize;
            bool  maj = (row % majorEvery == 0);
            AddLine(vh, new Vector2(left, y), new Vector2(right, y), lineThickness, maj ? majorLineColor : minorLineColor);
        }

        // ── Dots: MAJOR intersections only ────────────────────────────────────
        // Drawing dots at EVERY intersection on an 8000×8000 grid with 80 px cells
        // would produce 100×100 = 10 000 dots × 9 verts = 90 000 verts, exceeding
        // Unity's 16-bit index limit of 65 535. Restricting to major intersections
        // (every 5 cells) yields 20×20 = 400 dots × 9 verts = 3 600 verts — safe.
        int majorColStart = Mathf.FloorToInt((float)colStart / majorEvery) * majorEvery;
        int majorRowStart = Mathf.FloorToInt((float)rowStart / majorEvery) * majorEvery;

        for (int col = majorColStart; col <= colEnd; col += majorEvery)
        {
            for (int row = majorRowStart; row <= rowEnd; row += majorEvery)
            {
                float x = col * cellSize;
                float y = row * cellSize;
                AddDot(vh, new Vector2(x, y), dotRadius, dotColor);
            }
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    void AddLine(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color c)
    {
        Vector2 dir  = (b - a).normalized;
        Vector2 perp = new Vector2(-dir.y, dir.x) * (thickness * 0.5f);

        int start = vh.currentVertCount;
        vh.AddVert(a - perp, c, Vector2.zero);
        vh.AddVert(a + perp, c, Vector2.zero);
        vh.AddVert(b + perp, c, Vector2.zero);
        vh.AddVert(b - perp, c, Vector2.zero);
        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start, start + 2, start + 3);
    }

    void AddDot(VertexHelper vh, Vector2 centre, float radius, Color c)
    {
        const int segs = 8;
        int start = vh.currentVertCount;
        vh.AddVert(centre, c, Vector2.zero);

        for (int i = 0; i < segs; i++)
        {
            float ang = i * Mathf.PI * 2f / segs;
            vh.AddVert(centre + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius, c, Vector2.zero);
        }
        for (int i = 0; i < segs; i++)
        {
            int a = start + 1 + i;
            int b = start + 1 + (i + 1) % segs;
            vh.AddTriangle(start, a, b);
        }
    }

    protected override void OnRectTransformDimensionsChange() => SetVerticesDirty();

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        // Re-apply the large rect in the editor when values change
        if (rectTransform != null)
        {
            rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.pivot     = new Vector2(0.5f, 0.5f);
            rectTransform.sizeDelta = new Vector2(GRID_EXTENT, GRID_EXTENT);
        }
        SetVerticesDirty();
    }
#endif
}