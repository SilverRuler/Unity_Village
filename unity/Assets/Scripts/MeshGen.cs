using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Three.js 지오메트리(BoxGeometry/CylinderGeometry/TorusGeometry/RingGeometry/CircleGeometry/PlaneGeometry/SphereGeometry)를
/// 같은 정점·UV·면 순서로 재현한다. 결과 메시는 "Three(오른손) 좌표"이므로 반드시 Mirror 노드(scale z = -1) 아래에 둔다.
/// (Unity는 음수 스케일 오브젝트의 컬링을 자동으로 뒤집어 주므로 앞면/뒷면이 Three와 동일하게 보인다.)
/// </summary>
public static class MeshGen
{
    static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

    static Mesh Cached(string key, System.Func<Mesh> make)
    {
        if (cache.TryGetValue(key, out var m) && m) return m;
        m = make();
        m.name = key;
        cache[key] = m;
        return m;
    }

    static Mesh Finish(List<Vector3> v, List<Vector2> uv, List<int> tri)
    {
        var m = new Mesh();
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v);
        m.SetUVs(0, uv);
        m.SetTriangles(tri, 0);
        m.RecalculateNormals();
        SanitizeNormals(m);
        m.RecalculateBounds();
        return m;
    }

    /// 12-06: 앞/뒤 면이 맞붙는 가장자리 정점은 법선 합이 0 → 셰이더 normalize 에서 NaN.
    /// NaN 픽셀이 반사 프로브에 찍히면 캐비닛 전체가 검게 됨 (#18·#19 사고). 0/NaN 법선은 위(+y)로 대체.
    public static void SanitizeNormals(Mesh m)
    {
        var n = m.normals;
        bool bad = false;
        for (int i = 0; i < n.Length; i++)
        {
            var v = n[i];
            if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || v.sqrMagnitude < 1e-8f) { n[i] = Vector3.up; bad = true; }
        }
        if (bad) m.normals = n;
    }

    // ---- BoxGeometry (그룹 6개: px, nx, py, ny, pz, nz) ----
    public static Mesh Box(float w, float h, float d) => Cached($"box{w:F3}_{h:F3}_{d:F3}", () =>
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>();
        var groups = new List<List<int>>();
        // buildPlane(u, v, w, udir, vdir, width, height, depth)
        void Plane(int u, int vv, int ww, float udir, float vdir, float width, float height, float depth)
        {
            var tri = new List<int>();
            int start = v.Count;
            for (int iy = 0; iy <= 1; iy++)
            {
                float y = iy * height - height / 2f;
                for (int ix = 0; ix <= 1; ix++)
                {
                    float x = ix * width - width / 2f;
                    var p = Vector3.zero;
                    p[u] = x * udir; p[vv] = y * vdir; p[ww] = depth / 2f;
                    v.Add(p);
                    uv.Add(new Vector2(ix, 1 - iy));
                }
            }
            int a = start, b = start + 2, c = start + 3, dd = start + 1;
            tri.AddRange(new[] { a, b, dd, b, c, dd });
            groups.Add(tri);
        }
        Plane(2, 1, 0, -1, -1, d, h, w);   // px
        Plane(2, 1, 0, 1, -1, d, h, -w);   // nx
        Plane(0, 2, 1, 1, 1, w, d, h);     // py
        Plane(0, 2, 1, 1, -1, w, d, -h);   // ny
        Plane(0, 1, 2, 1, -1, w, h, d);    // pz
        Plane(0, 1, 2, -1, -1, w, h, -d);  // nz
        var m = new Mesh();
        m.SetVertices(v); m.SetUVs(0, uv);
        m.subMeshCount = 6;
        for (int i = 0; i < 6; i++) m.SetTriangles(groups[i], i);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    });

    /// 단일 서브메시 박스 (재질 1개)
    public static Mesh BoxSingle(float w, float h, float d) => Cached($"box1_{w:F3}_{h:F3}_{d:F3}", () =>
    {
        var src = Box(w, h, d);
        var m = new Mesh();
        m.vertices = src.vertices; m.uv = src.uv; m.normals = src.normals;
        var all = new List<int>();
        for (int i = 0; i < 6; i++) all.AddRange(src.GetTriangles(i));
        m.SetTriangles(all, 0);
        m.RecalculateBounds();
        return m;
    });

    // ---- CylinderGeometry(radiusTop, radiusBottom, height, radialSegments) ----
    public static Mesh Cylinder(float rt, float rb, float h, int seg) => Cached($"cyl{rt:F3}_{rb:F3}_{h:F3}_{seg}", () =>
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        float half = h / 2f;
        // torso
        for (int y = 0; y <= 1; y++)
        {
            float r = y == 0 ? rt : rb;
            for (int x = 0; x <= seg; x++)
            {
                float u = (float)x / seg, theta = u * Mathf.PI * 2f;
                v.Add(new Vector3(r * Mathf.Sin(theta), y == 0 ? half : -half, r * Mathf.Cos(theta)));
                uv.Add(new Vector2(u, 1 - y));
            }
        }
        for (int x = 0; x < seg; x++)
        {
            int a = x, b = seg + 1 + x, c = seg + 2 + x, d = x + 1;
            tri.AddRange(new[] { a, b, d, b, c, d });
        }
        // caps
        foreach (bool top in new[] { true, false })
        {
            float r = top ? rt : rb; float sign = top ? 1 : -1;
            if (r <= 0f) continue;
            int center = v.Count;
            v.Add(new Vector3(0, half * sign, 0)); uv.Add(new Vector2(0.5f, 0.5f));
            int ring = v.Count;
            for (int x = 0; x <= seg; x++)
            {
                float theta = (float)x / seg * Mathf.PI * 2f;
                float cos = Mathf.Cos(theta), sin = Mathf.Sin(theta);
                v.Add(new Vector3(r * sin, half * sign, r * cos));
                uv.Add(new Vector2(cos * 0.5f + 0.5f, sin * 0.5f * sign + 0.5f));
            }
            for (int x = 0; x < seg; x++)
            {
                if (top) tri.AddRange(new[] { ring + x, ring + x + 1, center });
                else tri.AddRange(new[] { ring + x + 1, ring + x, center });
            }
        }
        return Finish(v, uv, tri);
    });

    // ---- TorusGeometry(radius, tube, radialSegments, tubularSegments) — XY 평면 ----
    public static Mesh Torus(float radius, float tube, int radial, int tubular) => Cached($"tor{radius:F3}_{tube:F3}_{radial}_{tubular}", () =>
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int j = 0; j <= radial; j++)
            for (int i = 0; i <= tubular; i++)
            {
                float u = (float)i / tubular * Mathf.PI * 2f, vv = (float)j / radial * Mathf.PI * 2f;
                v.Add(new Vector3((radius + tube * Mathf.Cos(vv)) * Mathf.Cos(u), (radius + tube * Mathf.Cos(vv)) * Mathf.Sin(u), tube * Mathf.Sin(vv)));
                uv.Add(new Vector2((float)i / tubular, (float)j / radial));
            }
        for (int j = 1; j <= radial; j++)
            for (int i = 1; i <= tubular; i++)
            {
                int a = (tubular + 1) * j + i - 1, b = (tubular + 1) * (j - 1) + i - 1, c = (tubular + 1) * (j - 1) + i, d = (tubular + 1) * j + i;
                tri.AddRange(new[] { a, b, d, b, c, d });
            }
        return Finish(v, uv, tri);
    });

    // ---- RingGeometry(inner, outer, segments) — XY 평면, +Z 법선 ----
    public static Mesh Ring(float inner, float outer, int seg) => Cached($"ring{inner:F3}_{outer:F3}_{seg}", () =>
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int j = 0; j <= 1; j++)
        {
            float r = j == 0 ? inner : outer;
            for (int i = 0; i <= seg; i++)
            {
                float t = (float)i / seg * Mathf.PI * 2f;
                var p = new Vector3(r * Mathf.Cos(t), r * Mathf.Sin(t), 0);
                v.Add(p); uv.Add(new Vector2((p.x / outer + 1) / 2, (p.y / outer + 1) / 2));
            }
        }
        for (int i = 0; i < seg; i++)
        {
            int a = i, b = i + seg + 1, c = i + seg + 2, d = i + 1;
            tri.AddRange(new[] { a, b, d, b, c, d });
        }
        return Finish(v, uv, tri);
    });

    // ---- CircleGeometry(radius, segments) — XY 평면, +Z 법선 ----
    public static Mesh Circle(float r, int seg) => Cached($"circ{r:F3}_{seg}", () =>
    {
        var v = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) }; var tri = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float t = (float)i / seg * Mathf.PI * 2f;
            var p = new Vector3(r * Mathf.Cos(t), r * Mathf.Sin(t), 0);
            v.Add(p); uv.Add(new Vector2((p.x / r + 1) / 2, (p.y / r + 1) / 2));
        }
        for (int i = 1; i <= seg; i++) tri.AddRange(new[] { i, i + 1, 0 });
        return Finish(v, uv, tri);
    });

    // ---- PlaneGeometry(w, h) — XY 평면, +Z 법선 ----
    public static Mesh Plane(float w, float h) => Cached($"plane{w:F3}_{h:F3}", () =>
    {
        var v = new List<Vector3> { new Vector3(-w / 2, h / 2, 0), new Vector3(w / 2, h / 2, 0), new Vector3(-w / 2, -h / 2, 0), new Vector3(w / 2, -h / 2, 0) };
        var uv = new List<Vector2> { new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0) };
        var tri = new List<int> { 0, 2, 1, 2, 3, 1 };
        return Finish(v, uv, tri);
    });

    /// 양면 평면 (아크릴 유리처럼 DoubleSide 재질 대용)
    public static Mesh PlaneDouble(float w, float h) => Cached($"plane2{w:F3}_{h:F3}", () =>
    {
        var v = new List<Vector3> { new Vector3(-w / 2, h / 2, 0), new Vector3(w / 2, h / 2, 0), new Vector3(-w / 2, -h / 2, 0), new Vector3(w / 2, -h / 2, 0) };
        v.AddRange(v.ToArray());
        var uv = new List<Vector2> { new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0) };
        uv.AddRange(uv.ToArray());
        var tri = new List<int> { 0, 2, 1, 2, 3, 1, 4, 5, 6, 6, 5, 7 };
        var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        m.SetNormals(new List<Vector3> { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward, Vector3.back, Vector3.back, Vector3.back, Vector3.back });
        m.RecalculateBounds();
        return m;
    });

    // ---- SphereGeometry(radius, widthSegments, heightSegments) ----
    public static Mesh Sphere(float r, int ws, int hs) => Cached($"sph{r:F3}_{ws}_{hs}", () =>
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        var grid = new List<int[]>();
        int idx = 0;
        for (int iy = 0; iy <= hs; iy++)
        {
            var row = new int[ws + 1];
            float vv = (float)iy / hs;
            for (int ix = 0; ix <= ws; ix++)
            {
                float u = (float)ix / ws;
                v.Add(new Vector3(-r * Mathf.Cos(u * Mathf.PI * 2) * Mathf.Sin(vv * Mathf.PI), r * Mathf.Cos(vv * Mathf.PI), r * Mathf.Sin(u * Mathf.PI * 2) * Mathf.Sin(vv * Mathf.PI)));
                uv.Add(new Vector2(u, 1 - vv));
                row[ix] = idx++;
            }
            grid.Add(row);
        }
        for (int iy = 0; iy < hs; iy++)
            for (int ix = 0; ix < ws; ix++)
            {
                int a = grid[iy][ix + 1], b = grid[iy][ix], c = grid[iy + 1][ix], d = grid[iy + 1][ix + 1];
                if (iy != 0) tri.AddRange(new[] { a, b, d });
                if (iy != hs - 1) tri.AddRange(new[] { b, c, d });
            }
        return Finish(v, uv, tri);
    });

    /// 인형 지오메트리 JSON(positions/uvs/indices) → 메시 (Three 좌표 그대로)
    public static Mesh FromArrays(float[] pos, float[] uvs, int[] indices)
    {
        var v = new List<Vector3>(pos.Length / 3); var uv = new List<Vector2>(pos.Length / 3);
        for (int i = 0; i + 2 < pos.Length; i += 3) v.Add(new Vector3(pos[i], pos[i + 1], pos[i + 2]));
        for (int i = 0; i < v.Count; i++) uv.Add(uvs != null && uvs.Length >= (i + 1) * 2 ? new Vector2(uvs[i * 2], uvs[i * 2 + 1]) : Vector2.zero);
        return Finish(v, uv, new List<int>(indices));
    }

    /// 물리용 단위 원기둥 (반지름 0.5, 높이 1, Y축) — 볼록 MeshCollider 용
    public static Mesh ColliderCylinder => Cached("colcyl", () => Cylinder(0.5f, 0.5f, 1f, 20));
}
