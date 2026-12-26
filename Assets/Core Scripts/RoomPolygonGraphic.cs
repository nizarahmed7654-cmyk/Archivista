using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

[RequireComponent(typeof(CanvasRenderer))]
public class RoomPolygonGraphic : MaskableGraphic
{
    public List<Vector2> polygon;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        if (polygon == null || polygon.Count < 3)
            return;

        // Add vertices
        foreach (var p in polygon)
        {
            vh.AddVert(new Vector3(p.x, p.y, 0), color, Vector2.zero);
        }

        // Triangulate using ear clipping (supports simple concave like L-shapes)
        List<int> indices = EarClipping(polygon);
        
        for (int i = 0; i < indices.Count; i += 3)
        {
            vh.AddTriangle(indices[i], indices[i + 1], indices[i + 2]);
        }
    }

    private List<int> EarClipping(List<Vector2> pts)
    {
        List<int> triangles = new List<int>();
        int n = pts.Count;
        if (n < 3) return triangles;

        List<int> V = new List<int>();
        
        // Compute signed area to ensure CCW orientation
        float area = 0;
        for (int p = n - 1, q = 0; q < n; p = q++)
        {
            area += pts[p].x * pts[q].y - pts[q].x * pts[p].y;
        }

        if (area > 0f)
            for (int v = 0; v < n; v++) V.Add(v);
        else
            for (int v = n - 1; v >= 0; v--) V.Add(v);

        int nv = n;
        int count = 2 * nv;
        for (int m = 0, v = nv - 1; nv > 2;)
        {
            if ((count--) <= 0) break; // Error: polygon is self-intersecting or degenerate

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
                count = 2 * nv;
            }
        }

        return triangles;
    }

    private bool Snip(List<Vector2> pts, int u, int v, int w, int n, List<int> V)
    {
        Vector2 A = pts[V[u]];
        Vector2 B = pts[V[v]];
        Vector2 C = pts[V[w]];

        if (Mathf.Epsilon > (((B.x - A.x) * (C.y - A.y)) - ((B.y - A.y) * (C.x - A.x))))
            return false;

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
        float ax = C.x - B.x, ay = C.y - B.y;
        float bx = A.x - C.x, by = A.y - C.y;
        float cx = B.x - A.x, cy = B.y - A.y;
        float apx = P.x - A.x, apy = P.y - A.y;
        float bpx = P.x - B.x, bpy = P.y - B.y;
        float cpx = P.x - C.x, cpy = P.y - C.y;
        float aCROSSbp = ax * bpy - ay * bpx;
        float cCROSSap = cx * apy - cy * apx;
        float bCROSScp = bx * cpy - by * cpx;
        return ((aCROSSbp >= 0.0f) && (bCROSScp >= 0.0f) && (cCROSSap >= 0.0f));
    }
}
