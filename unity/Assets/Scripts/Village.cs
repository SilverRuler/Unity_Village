using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 🧱 블록 마을 (village.silverruler.cloud) — 96×96×32 블록 월드, 청크 메시, 도트 텍스처, 격자 충돌, 3인칭, 놓기/부수기, 다른 멤버 아바타.
///  설계서: /home/base/gacha/block_village.md
///  React → Unity: JsVillageEnter(json {color, look, tag, chunks}) · JsVillageSelect(id) · JsVillageMode("place"|"break") · JsVillageJump
///                 JsVillageApply(json {ops:[{x,y,z,b}]}) · JsVillagePlayers(json [{member,x,y,z,yaw,color,look,sig,tag}]) · JsVillageSigns(json [{x,z,yaw,img}])
///                 JsMove("x|y|run") · JsCam("dYaw|dPitch|zoom" | "reset") · JsPoint("nx|ny|click")
///  Unity → React: village_ready {} · village_edit {ops:[{x,y,z,b,from}]} · village_pos {x,y,z,yaw} · village_hover {ok,reason}
/// </summary>
public partial class CraneGame
{
    // ---- 월드 상수 ----
    const int VW = 128, VH = 32, VCS = 16, VCN = VW / VCS;  // 8×8 청크 (12-08 v3: 96→128)
    const int V_GROUND = 4;                                   // 지면 높이 (Y0 돌 · Y1~2 흙 · Y3 잔디)
    const float V_REACH = 6.5f;
    const float V_FAR = 11f;                                  // 카메라가 이만큼 멀면 '집 통째 회수' 모드                               // 아바타에서 편집 가능 거리
    const float V_HALF = 0.3f, V_HEIGHT = 1.7f, V_GRAV = 22f, V_JUMP = 7.6f, V_SPEED = 4.3f;
    static readonly Vector3 V_O = new Vector3(0f, 0f, 400f);  // 월드 원점 (농구 200 과 겹치지 않게)

    // 블록: (윗면 타일, 옆면 타일, 아랫면 타일, 반투명)
    static readonly int[][] VB = new int[][]
    {
        null,
        new[] { 0, 1, 2, 0 },   // 1 잔디
        new[] { 2, 2, 2, 0 },   // 2 흙
        new[] { 3, 3, 3, 0 },   // 3 돌
        new[] { 4, 4, 4, 0 },   // 4 조약돌
        new[] { 5, 5, 5, 0 },   // 5 모래
        new[] { 7, 6, 7, 0 },   // 6 원목
        new[] { 8, 8, 8, 0 },   // 7 판자
        new[] { 9, 9, 9, 0 },   // 8 벽돌
        new[] { 10, 10, 10, 1 },// 9 유리
        new[] { 11, 11, 11, 1 },// 10 잎
        new[] { 12, 12, 12, 0 },// 11 흰 양털
        new[] { 13, 13, 13, 0 },// 12 빨강
        new[] { 14, 14, 14, 0 },// 13 주황
        new[] { 15, 15, 15, 0 },// 14 노랑
        new[] { 16, 16, 16, 0 },// 15 초록
        new[] { 17, 17, 17, 0 },// 16 파랑
        new[] { 18, 18, 18, 0 },// 17 보라
        new[] { 19, 19, 19, 0 },// 18 검정
        new[] { 20, 20, 20, 0 },// 19 금
        new[] { 21, 21, 21, 0 },// 20 울타리 (시스템)
        // ---- 🪙 SOL 상점 블록 ----
        new[] { 22, 22, 22, 0 },// 21 다이아 블록
        new[] { 23, 23, 23, 0 },// 22 석영
        new[] { 24, 24, 24, 0 },// 23 랜턴
        new[] { 28, 25, 28, 0 },// 24 책장 (위·아래 짙은 판자)
        new[] { 26, 26, 26, 1 },// 25 벚꽃 잎
        new[] { 27, 27, 27, 0 },// 26 이끼 돌벽돌
        new[] { 28, 28, 28, 0 },// 27 짙은 판자
        new[] { 29, 29, 29, 0 },// 28 기와 지붕
        new[] { 30, 30, 30, 1 },// 29 하늘 유리
        new[] { 31, 31, 31, 1 },// 30 얼음
        new[] { 32, 32, 32, 0 },// 31 자수정
        new[] { 33, 34, 33, 0 },// 32 대리석 기둥
        new[] { 35, 1, 2, 0 },  // 33 꽃밭
    };
    const int V_BLOCKS = 34, V_FENCE = 20;
    static bool VTrans(byte b) => b != 0 && VB[b][3] == 1;

    // ---- 상태 ----
    bool vlMode, vlBreak;
    byte[] vlW;
    Transform vlRoot, vlMe, vlMeBody, vlHL;
    readonly MeshFilter[] vlMF = new MeshFilter[VCN * VCN];
    readonly bool[] vlDirty = new bool[VCN * VCN];
    Material vlMatSolid, vlMatTrans, vlMatHlPlace, vlMatHlBreak;
    Texture2D vlAtlas;
    Vector3 vlPos, vlVel; bool vlGround, vlJumpReq; float vlStepVis, vlWalkPh;
    byte vlSel = 8;
    Vector2 moveIn; bool runOn; float vlPosEmitT; Vector3 vlLastSent = new Vector3(-99, 0, 0);
    Vector2 vlLastPoint = new Vector2(-1, -1);

    static int VI(int x, int y, int z) => x + z * VW + y * VW * VW;
    byte VGet(int x, int y, int z) => x < 0 || z < 0 || x >= VW || z >= VW || y < 0 || y >= VH ? (byte)0 : vlW[VI(x, y, z)];
    bool VSolid(int x, int y, int z) => y < 0 || VGet(x, y, z) != 0;

    // ======================================================================
    // 진입 / 종료
    // ======================================================================
    public void JsVillageEnter(string json)
    {
        VillageTeardown();
        JObject o; try { o = JObject.Parse(string.IsNullOrEmpty(json) ? "{}" : json); } catch { o = new JObject(); }
        vlMode = true; vlBreak = false;

        // 하늘·안개·조명
        var sky = Hex("#8ec5ff");
        if (cam) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = sky; }
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = sky;
        RenderSettings.fogStartDistance = 45f; RenderSettings.fogEndDistance = 115f;
        RenderSettings.ambientLight = Hex("#9aa7bd");

        vlRoot = new GameObject("Block Village").transform;
        vlRoot.position = V_O;
        var sun = new GameObject("Village Sun").AddComponent<Light>();
        sun.transform.SetParent(vlRoot, false);
        sun.type = LightType.Directional; sun.intensity = 1.05f; sun.color = Hex("#fff4e0");
        sun.transform.rotation = Quaternion.Euler(52f, 35f, 0f);
        sun.shadows = LightShadows.None;

        // 월드 데이터: 서버 청크가 있으면 그것, 없으면 평지
        vlW = new byte[VW * VH * VW];
        bool loaded = false;
        if (o["chunks"] is JObject ch) loaded = VillageDecodeChunks(ch);
        if (!loaded) VillageFlat();

        // 재질
        if (!vlAtlas) vlAtlas = VillageAtlas();
        vlMatSolid = Std("#ffffff", 0f, 0.92f); vlMatSolid.mainTexture = vlAtlas;
        vlMatTrans = Trans("#ffffff", 1f); vlMatTrans.mainTexture = vlAtlas; vlMatTrans.SetFloat("_Glossiness", 0.1f);
        vlMatHlPlace = Trans("#fde047", 0.28f);
        vlMatHlBreak = Trans("#ef4444", 0.32f);

        // 청크
        for (int cz = 0; cz < VCN; cz++)
            for (int cx = 0; cx < VCN; cx++)
            {
                var g = new GameObject($"Chunk {cx},{cz}");
                g.transform.SetParent(vlRoot, false);
                g.transform.localPosition = new Vector3(cx * VCS, 0, cz * VCS);
                var mf = g.AddComponent<MeshFilter>();
                var mr = g.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { vlMatSolid, vlMatTrans };
                mr.shadowCastingMode = ShadowCastingMode.Off;
                vlMF[cx + cz * VCN] = mf;
                VillageBuildChunk(cx, cz);
            }

        // 하이라이트 상자
        vlHL = V(vlRoot, MeshGen.BoxSingle(1.04f, 1.04f, 1.04f), vlMatHlPlace, Vector3.zero, name: "Village Highlight").transform;
        vlHL.gameObject.SetActive(false);

        // 내 아바타 (로비 꾸미기 재사용) — 광장 가운데
        vlMe = new GameObject("Village Me").transform; vlMe.SetParent(vlRoot, false);
        vlMeBody = new GameObject("Body").transform; vlMeBody.SetParent(vlMe, false);
        vlMeBody.localScale = Vector3.one * 1.4f;
        BuildAvatarBody(vlMeBody, (string)o["color"] ?? "#38bdf8", o["look"] as JObject);
        VTag(vlMe, (string)o["tag"]);
        // 시작 위치: {x, z, yaw, y?} (x·z 는 실수 좌표) — y 가 있으면 그 높이(마지막 위치), 막혀 있으면 그 칸 맨 위
        float spx = 64f, spz = 92f;
        if (o["spawn"] is JObject sp) { spx = Mathf.Clamp((float)(sp["x"] ?? 64f), 0.5f, VW - 0.5f); spz = Mathf.Clamp((float)(sp["z"] ?? 92f), 0.5f, VW - 0.5f); }
        vlPos = new Vector3(spx, VillageTopY((int)spx, (int)spz), spz);
        if (o["spawn"] is JObject sp2)
        {
            if (sp2["y"] != null) { var tryP = new Vector3(spx, (float)sp2["y"], spz); if (!VOverlap(tryP) && tryP.y >= 1f) vlPos = tryP; }
            if (sp2["yaw"] != null) vlMe.localRotation = Quaternion.Euler(0, (float)sp2["yaw"], 0);
        }
        vlVel = Vector3.zero; vlGround = false; vlStepVis = 0f;
        vlMe.localPosition = vlPos;

        // 카메라: 3인칭 (아바타 뒤 위)
        camYaw = camYawGoal = vlMe.localEulerAngles.y; camPitch = camPitchGoal = 28f; camDist = camDistGoal = 7.5f;
        camTarget = camTargetGoal = V_O + vlPos + new Vector3(0, 1.5f, 0);
        Emit("village_ready", new JObject { ["loaded"] = loaded });
    }

    void VillageTeardown()
    {
        if (vlRoot) Destroy(vlRoot.gameObject);
        for (int i = 0; i < vlMF.Length; i++) { if (vlMF[i] && vlMF[i].sharedMesh) Destroy(vlMF[i].sharedMesh); vlMF[i] = null; }
        if (vlMatSolid) Destroy(vlMatSolid); if (vlMatTrans) Destroy(vlMatTrans);
        if (vlMatHlPlace) Destroy(vlMatHlPlace); if (vlMatHlBreak) Destroy(vlMatHlBreak);
        vlRoot = null; vlMe = null; vlMeBody = null; vlHL = null; vlMode = false;
        vlPlayers.Clear();
    }

    public void JsVillageSelect(string id) { if (byte.TryParse(id, out var b) && b >= 1 && b < V_BLOCKS && b != V_FENCE) vlSel = b; }
    public void JsVillageMode(string m) { vlBreak = m == "break"; if (vlHL) vlHL.GetComponent<Renderer>().sharedMaterial = vlBreak ? vlMatHlBreak : vlMatHlPlace; }
    public void JsVillageJump(string _ = "") { if (vlMode) vlJumpReq = true; }

    /// 다른 사람/서버 편집 반영 {ops:[{x,y,z,b}]}
    public void JsVillageApply(string json)
    {
        if (!vlMode) return;
        JObject o; try { o = JObject.Parse(json); } catch { return; }
        if (o["ops"] is JArray ops) foreach (var op in ops) VillageSet((int)op["x"], (int)op["y"], (int)op["z"], (byte)(int)op["b"]);
        VillageFlushDirty();
    }

    // ======================================================================
    // 월드 데이터
    // ======================================================================
    void VillageFlat()
    {
        for (int z = 0; z < VW; z++)
            for (int x = 0; x < VW; x++)
            {
                vlW[VI(x, 0, z)] = 3; vlW[VI(x, 1, z)] = 2; vlW[VI(x, 2, z)] = 2; vlW[VI(x, 3, z)] = 1;
            }
        // 광장 (X 36~59, Z 36~59) 조약돌 바닥 + 집 터 울타리 — 설계서 §3
        for (int z = 36; z <= 59; z++) for (int x = 36; x <= 59; x++) vlW[VI(x, 3, z)] = 4;
        foreach (var p in VillagePlots)
        {
            int x0 = p[0], z0 = p[1], x1 = x0 + 11, z1 = z0 + 11;
            for (int x = x0; x <= x1; x++) { vlW[VI(x, V_GROUND, z0)] = V_FENCE; vlW[VI(x, V_GROUND, z1)] = V_FENCE; }
            for (int z = z0; z <= z1; z++) { vlW[VI(x0, V_GROUND, z)] = V_FENCE; vlW[VI(x1, V_GROUND, z)] = V_FENCE; }
            // 입구 (광장 쪽 가운데 2칸)
            int mx = x0 + 5, mz = z0 + 5;
            if (z1 < 36) { vlW[VI(mx, V_GROUND, z1)] = 0; vlW[VI(mx + 1, V_GROUND, z1)] = 0; }
            else if (z0 > 59) { vlW[VI(mx, V_GROUND, z0)] = 0; vlW[VI(mx + 1, V_GROUND, z0)] = 0; }
            else if (x1 < 36) { vlW[VI(x1, V_GROUND, mz)] = 0; vlW[VI(x1, V_GROUND, mz + 1)] = 0; }
            else { vlW[VI(x0, V_GROUND, mz)] = 0; vlW[VI(x0, V_GROUND, mz + 1)] = 0; }
        }
    }

    /// 집 터 12개 (X 시작, Z 시작) — 설계서 §3.1 표
    static readonly int[][] VillagePlots =
    {
        new[] { 14, 14 }, new[] { 30, 14 }, new[] { 54, 14 }, new[] { 70, 14 },
        new[] { 14, 38 }, new[] { 70, 38 }, new[] { 14, 54 }, new[] { 70, 54 },
        new[] { 14, 70 }, new[] { 30, 70 }, new[] { 54, 70 }, new[] { 70, 70 },
    };

    /// 서버 청크 {c_cx_cz: base64(RLE [값,반복]...)} — 청크 내 인덱스 x + z*16 + y*256
    bool VillageDecodeChunks(JObject ch)
    {
        int n = 0;
        foreach (var kv in ch)
        {
            var parts = kv.Key.Split('_');
            if (parts.Length != 3 || !int.TryParse(parts[1], out int cx) || !int.TryParse(parts[2], out int cz)) continue;
            byte[] rle; try { rle = System.Convert.FromBase64String((string)kv.Value); } catch { continue; }
            int i = 0;
            for (int r = 0; r + 1 < rle.Length; r += 2)
                for (int k = 0; k < rle[r + 1] && i < VCS * VCS * VH; k++, i++)
                {
                    int lx = i % VCS, lz = (i / VCS) % VCS, y = i / (VCS * VCS);
                    vlW[VI(cx * VCS + lx, y, cz * VCS + lz)] = rle[r];
                }
            n++;
        }
        return n > 0;
    }

    float VillageTopY(int x, int z) { for (int y = VH - 1; y >= 0; y--) if (VGet(x, y, z) != 0) return y + 1; return V_GROUND; }

    void VillageSet(int x, int y, int z, byte b)
    {
        if (x < 0 || z < 0 || x >= VW || z >= VW || y < 0 || y >= VH) return;
        int i = VI(x, y, z);
        if (vlW[i] == b) return;
        vlW[i] = b;
        int cx = x / VCS, cz = z / VCS;
        vlDirty[cx + cz * VCN] = true;
        int lx = x % VCS, lz = z % VCS;
        if (lx == 0 && cx > 0) vlDirty[cx - 1 + cz * VCN] = true;
        if (lx == VCS - 1 && cx < VCN - 1) vlDirty[cx + 1 + cz * VCN] = true;
        if (lz == 0 && cz > 0) vlDirty[cx + (cz - 1) * VCN] = true;
        if (lz == VCS - 1 && cz < VCN - 1) vlDirty[cx + (cz + 1) * VCN] = true;
    }

    void VillageFlushDirty()
    {
        for (int i = 0; i < vlDirty.Length; i++) if (vlDirty[i]) { vlDirty[i] = false; VillageBuildChunk(i % VCN, i / VCN); }
    }

    // ======================================================================
    // 청크 메시 (보이는 면만)
    // ======================================================================
    static readonly Vector3Int[] VDir = { new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0), new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };
    // 면마다 네 꼭짓점 (단위 정육면체, 바깥에서 볼 때 시계 방향 = Unity 앞면)
    static readonly Vector3[][] VFace =
    {
        new[] { new Vector3(0,1,0), new Vector3(0,1,1), new Vector3(1,1,1), new Vector3(1,1,0) }, // +Y
        new[] { new Vector3(0,0,1), new Vector3(0,0,0), new Vector3(1,0,0), new Vector3(1,0,1) }, // -Y
        new[] { new Vector3(1,0,0), new Vector3(1,1,0), new Vector3(1,1,1), new Vector3(1,0,1) }, // +X
        new[] { new Vector3(0,0,1), new Vector3(0,1,1), new Vector3(0,1,0), new Vector3(0,0,0) }, // -X
        new[] { new Vector3(1,0,1), new Vector3(1,1,1), new Vector3(0,1,1), new Vector3(0,0,1) }, // +Z
        new[] { new Vector3(0,0,0), new Vector3(0,1,0), new Vector3(1,1,0), new Vector3(1,0,0) }, // -Z
    };
    static readonly float[] VShade = { 1f, 0.55f, 0.8f, 0.8f, 0.9f, 0.7f }; // 면 방향별 밝기 (블록 느낌)

    readonly List<Vector3> vlVerts = new List<Vector3>();
    readonly List<Vector3> vlNorms = new List<Vector3>();
    readonly List<Vector2> vlUvs = new List<Vector2>();
    readonly List<Color> vlCols = new List<Color>();
    readonly List<int> vlTriS = new List<int>(), vlTriT = new List<int>();

    void VillageBuildChunk(int cx, int cz)
    {
        var mf = vlMF[cx + cz * VCN];
        if (!mf) return;
        vlVerts.Clear(); vlNorms.Clear(); vlUvs.Clear(); vlCols.Clear(); vlTriS.Clear(); vlTriT.Clear();
        int bx = cx * VCS, bz = cz * VCS;
        for (int y = 0; y < VH; y++)
            for (int lz = 0; lz < VCS; lz++)
                for (int lx = 0; lx < VCS; lx++)
                {
                    byte b = vlW[VI(bx + lx, y, bz + lz)];
                    if (b == 0) continue;
                    bool tr = VTrans(b);
                    for (int f = 0; f < 6; f++)
                    {
                        var d = VDir[f];
                        int nx = bx + lx + d.x, ny = y + d.y, nz = bz + lz + d.z;
                        byte nb = ny < 0 ? (byte)3 : VGet(nx, ny, nz);
                        if (nx < 0 || nz < 0 || nx >= VW || nz >= VW) nb = 0; // 월드 가장자리 면도 그림
                        if (nb != 0 && !(VTrans(nb) && nb != b)) continue;
                        if (ny < 0) continue;
                        int tile = f == 0 ? VB[b][0] : f == 1 ? VB[b][2] : VB[b][1];
                        int v0 = vlVerts.Count;
                        var o = new Vector3(lx, y, lz);
                        for (int k = 0; k < 4; k++) { vlVerts.Add(o + VFace[f][k]); vlNorms.Add(d); vlCols.Add(new Color(VShade[f], VShade[f], VShade[f], 1f)); }
                        VTileUv(tile, f);
                        var tri = tr ? vlTriT : vlTriS;
                        tri.Add(v0); tri.Add(v0 + 1); tri.Add(v0 + 2); tri.Add(v0); tri.Add(v0 + 2); tri.Add(v0 + 3);
                    }
                }
        var m = mf.sharedMesh;
        if (!m) { m = new Mesh { name = "Village Chunk" }; m.indexFormat = IndexFormat.UInt32; mf.sharedMesh = m; }
        m.Clear();
        m.SetVertices(vlVerts); m.SetNormals(vlNorms); m.SetUVs(0, vlUvs); m.SetColors(vlCols);
        m.subMeshCount = 2;
        m.SetTriangles(vlTriS, 0); m.SetTriangles(vlTriT, 1);
        m.RecalculateBounds();
    }

    // 아틀라스: 8열 × 4행, 타일 16px
    const int VT_COLS = 8, VT_ROWS = 8, VT_PX = 16;
    void VTileUv(int tile, int face)
    {
        float tw = 1f / VT_COLS, th = 1f / VT_ROWS, e = 0.5f / (VT_COLS * VT_PX);
        int c = tile % VT_COLS, r = tile / VT_COLS;
        float u0 = c * tw + e, u1 = (c + 1) * tw - e, v1 = 1f - r * th - e, v0 = 1f - (r + 1) * th + e;
        // 옆면: 0=아래왼 1=위왼 2=위오 3=아래오 / 위·아래면은 같은 순서로 깔기
        vlUvs.Add(new Vector2(u0, v0)); vlUvs.Add(new Vector2(u0, v1)); vlUvs.Add(new Vector2(u1, v1)); vlUvs.Add(new Vector2(u1, v0));
    }

    // ======================================================================
    // 도트 텍스처 (직접 생성 — 원본 게임 텍스처 사용 안 함)
    // ======================================================================
    Texture2D VillageAtlas()
    {
        int W = VT_COLS * VT_PX, H = VT_ROWS * VT_PX;
        var px = new Color32[W * H];
        var rnd = new System.Random(1208);
        float N() => (float)rnd.NextDouble();
        void Tile(int t, System.Func<int, int, Color> f)
        {
            int c = t % VT_COLS, r = t / VT_COLS;
            for (int y = 0; y < VT_PX; y++)
                for (int x = 0; x < VT_PX; x++)
                {
                    // 텍스처 v 는 아래에서 위 → 행 r 은 위에서부터
                    int gy = H - 1 - (r * VT_PX + (VT_PX - 1 - y));
                    px[gy * W + c * VT_PX + x] = f(x, y);
                }
        }
        Color J(Color c, float a) { float k = 1f + (N() - 0.5f) * a; return new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a); }
        Color grass = Hex("#5fa83a"), dirt = Hex("#8a5a35"), stone = Hex("#8b8f96"), sand = Hex("#e3d08f");
        Tile(0, (x, y) => J(grass, 0.28f));                                                      // 잔디 위
        Tile(1, (x, y) => y >= 12 - (x * 7 % 3) ? J(grass, 0.25f) : J(dirt, 0.3f));              // 잔디 옆 (y 위쪽=15)
        Tile(2, (x, y) => J(dirt, 0.32f));
        Tile(3, (x, y) => J(stone, 0.22f));
        Tile(4, (x, y) => { bool crack = (x % 6 == 0) ^ (y % 5 == 0); return crack ? J(Hex("#5b5f66"), 0.15f) : J(Hex("#9ca3ab"), 0.25f); });
        Tile(5, (x, y) => J(sand, 0.12f));
        Tile(6, (x, y) => J(x % 4 == 1 ? Hex("#5a3d22") : Hex("#7a5532"), 0.18f));                // 원목 옆 (세로 껍질)
        Tile(7, (x, y) => { float d = Mathf.Max(Mathf.Abs(x - 7.5f), Mathf.Abs(y - 7.5f)); return J(((int)d % 3 == 0) ? Hex("#a77b4a") : Hex("#c89b62"), 0.12f); });
        Tile(8, (x, y) => J((y % 4 == 0) || (x == ((y / 4) % 2 == 0 ? 3 : 11)) ? Hex("#8b6538") : Hex("#b8894e"), 0.14f)); // 판자
        Tile(9, (x, y) => { bool m = y % 4 == 0 || x == ((y / 4) % 2 == 0 ? 0 : 8); return m ? J(Hex("#cfc6b8"), 0.1f) : J(Hex("#a8432f"), 0.2f); }); // 벽돌
        Tile(10, (x, y) => (x == 0 || y == 0 || x == 15 || y == 15) ? new Color(0.85f, 0.95f, 1f, 0.95f) : (x == y + 3 && x < 9 ? new Color(1, 1, 1, 0.55f) : new Color(0.75f, 0.9f, 1f, 0.12f)));
        Tile(11, (x, y) => N() < 0.18f ? new Color(0, 0, 0, 0f) : J(Hex("#3f8a2e"), 0.35f));      // 잎 (구멍)
        string[] wool = { "#eeeeee", "#c0392b", "#e67e22", "#f1c40f", "#3fa34d", "#2e6fd8", "#8e44ad", "#26262b" };
        for (int i = 0; i < 8; i++) { var wc = Hex(wool[i]); Tile(12 + i, (x, y) => J((x + y) % 4 == 0 ? wc * 0.9f : wc, 0.08f)); }
        Tile(20, (x, y) => { bool hi = (x + y) % 9 == 0 || x == 1 || y == 14; return J(hi ? Hex("#fff3a0") : Hex("#e6b422"), 0.08f); });
        Tile(21, (x, y) => J(x < 2 || x > 13 || y % 7 == 0 ? Hex("#4a3320") : Hex("#6b4a2b"), 0.12f));
        // ---- 🪙 상점 블록 (직접 그린 도트) ----
        Tile(22, (x, y) => { bool edge = x == 0 || y == 0 || x == 15 || y == 15; bool gem = ((x + y) % 5 == 0) || ((x - y + 16) % 7 == 0); return edge ? J(Hex("#1b9c9c"), 0.05f) : gem ? J(Hex("#d9fffb"), 0.05f) : J(Hex("#4fe3e0"), 0.12f); });
        Tile(23, (x, y) => J((x == 0 || y == 0) ? Hex("#d6d2c8") : Hex("#f1eee6"), 0.04f));
        Tile(24, (x, y) => { bool frame = x <= 1 || x >= 14 || y <= 1 || y >= 14 || x == 7 || x == 8 || y == 7 || y == 8; return frame ? J(Hex("#3b3b42"), 0.1f) : J((x + y) % 5 == 0 ? Hex("#fff7c2") : Hex("#ffcf4a"), 0.08f); });
        Tile(25, (x, y) => { if (y == 0 || y == 15 || y == 7 || y == 8) return J(Hex("#5a3d22"), 0.1f); int book = x / 2; string[] bc = { "#b03a2e", "#2e6fd8", "#3fa34d", "#e6b422", "#8e44ad", "#c0392b", "#16a085", "#d35400" }; var c = Hex(bc[(book + (y > 7 ? 3 : 0)) % 8]); return x % 2 == 1 && N() < 0.3f ? J(c * 0.7f, 0.05f) : J(c, 0.12f); });
        Tile(26, (x, y) => N() < 0.16f ? new Color(0, 0, 0, 0f) : J(N() < 0.25f ? Hex("#ffe4ef") : Hex("#f7a8c8"), 0.18f));
        Tile(27, (x, y) => { bool m = y % 8 == 0 || x == ((y / 8) % 2 == 0 ? 0 : 8); var c = m ? Hex("#5b5f66") : (N() < 0.35f ? Hex("#5f8a3c") : Hex("#8b8f96")); return J(c, 0.15f); });
        Tile(28, (x, y) => J((y % 4 == 0) || (x == ((y / 4) % 2 == 0 ? 5 : 13)) ? Hex("#2e1f12") : Hex("#4a3320"), 0.14f));
        Tile(29, (x, y) => { int row = y / 4; bool line = y % 4 == 3 || (x + row * 4) % 8 == 0; return J(line ? Hex("#7a2a1d") : Hex("#b8442d"), 0.12f); });
        Tile(30, (x, y) => (x == 0 || y == 0 || x == 15 || y == 15) ? new Color(0.55f, 0.85f, 1f, 0.95f) : new Color(0.45f, 0.78f, 1f, 0.35f));
        Tile(31, (x, y) => { bool crack = (x == y) || (x == 15 - y && x > 8); return crack ? new Color(1f, 1f, 1f, 0.8f) : new Color(0.7f, 0.88f, 1f, 0.6f); });
        Tile(32, (x, y) => { bool hi = (x * 3 + y * 5) % 11 == 0; return J(hi ? Hex("#e9d5ff") : ((x / 4 + y / 4) % 2 == 0 ? Hex("#8b5cf6") : Hex("#6d28d9")), 0.1f); });
        Tile(33, (x, y) => { float d = Mathf.Max(Mathf.Abs(x - 7.5f), Mathf.Abs(y - 7.5f)); return J(d > 6 ? Hex("#d4d0c8") : Hex("#f4f2ee"), 0.05f); });
        Tile(34, (x, y) => J(x <= 1 || x >= 14 ? Hex("#d4d0c8") : (x % 4 == 3 ? Hex("#e2dfd8") : Hex("#f4f2ee")), 0.05f));
        Tile(35, (x, y) => { float r = N(); return r < 0.06f ? J(Hex("#f1c40f"), 0.1f) : r < 0.12f ? J(Hex("#ff6fa5"), 0.1f) : r < 0.16f ? J(Hex("#ffffff"), 0.05f) : J(Hex("#5fa83a"), 0.28f); });
        var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Village Atlas" };
        t.SetPixels32(px); t.Apply(false, false);
        return t;
    }

    // ======================================================================
    // 매 프레임: 이동·충돌·카메라
    // ======================================================================
    void VillageTick(float dt)
    {
        if (!vlMode || !vlMe) return;
        dt = Mathf.Min(dt, 0.05f);
        // 입력 (React 방향키·스틱 → JsMove, 카메라 기준)
        Vector3 dir = Vector3.zero;
        if (moveIn.sqrMagnitude > 0.01f && cam)
        {
            var fwd = cam.transform.forward; fwd.y = 0; fwd = fwd.sqrMagnitude < 1e-4f ? Vector3.forward : fwd.normalized;
            var right = cam.transform.right; right.y = 0; right = right.sqrMagnitude < 1e-4f ? Vector3.right : right.normalized;
            dir = right * moveIn.x + fwd * moveIn.y;
        }
        float spd = V_SPEED * (runOn ? 1.6f : 1f);
        vlVel.x = dir.x * spd; vlVel.z = dir.z * spd;
        if (vlJumpReq && vlGround) { vlVel.y = V_JUMP; vlGround = false; }
        vlJumpReq = false;
        vlVel.y = Mathf.Max(vlVel.y - V_GRAV * dt, -30f);

        VMoveAxis(0, vlVel.x * dt);
        VMoveAxis(2, vlVel.z * dt);
        vlGround = false;
        VMoveAxis(1, vlVel.y * dt);
        vlPos.x = Mathf.Clamp(vlPos.x, V_HALF, VW - V_HALF);
        vlPos.z = Mathf.Clamp(vlPos.z, V_HALF, VW - V_HALF);
        if (vlPos.y < -5f) { vlPos = new Vector3(48f, VillageTopY(48, 48), 48f); vlVel = Vector3.zero; }

        vlStepVis = Mathf.MoveTowards(vlStepVis, 0f, dt * 6f);
        vlMe.localPosition = vlPos - new Vector3(0, vlStepVis, 0);
        if (dir.sqrMagnitude > 1e-4f) vlMe.localRotation = Quaternion.Slerp(vlMe.localRotation, Quaternion.LookRotation(dir.normalized), 1f - Mathf.Exp(-dt * 12f));
        // 걷기 흔들림
        vlWalkPh = dir.sqrMagnitude > 1e-4f && vlGround ? vlWalkPh + dt * 11f : Mathf.MoveTowards(vlWalkPh, 0f, dt * 6f);
        if (vlMeBody) vlMeBody.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(vlWalkPh)) * 0.06f, 0);

        // 카메라: 아바타를 따라감
        camTargetGoal = V_O + vlPos + new Vector3(0, 1.5f, 0);
        VillageFlushDirty();
        // 내 위치 → React (0.15초마다, 움직였을 때만 / 3초마다 생존)
        vlPosEmitT -= dt;
        if (vlPosEmitT <= 0f && ((vlPos - vlLastSent).sqrMagnitude > 0.0004f || vlPosEmitT < -3f))
        {
            vlPosEmitT = 0.15f; vlLastSent = vlPos;
            Emit("village_pos", new JObject { ["x"] = Mathf.Round(vlPos.x * 100) / 100, ["y"] = Mathf.Round(vlPos.y * 100) / 100, ["z"] = Mathf.Round(vlPos.z * 100) / 100, ["yaw"] = Mathf.Round(vlMe.localEulerAngles.y) });
        }
        VillagePlayersTick(dt);
    }

    bool VOverlap(Vector3 p)
    {
        int x0 = Mathf.FloorToInt(p.x - V_HALF + 1e-4f), x1 = Mathf.FloorToInt(p.x + V_HALF - 1e-4f);
        int z0 = Mathf.FloorToInt(p.z - V_HALF + 1e-4f), z1 = Mathf.FloorToInt(p.z + V_HALF - 1e-4f);
        int y0 = Mathf.FloorToInt(p.y + 1e-4f), y1 = Mathf.FloorToInt(p.y + V_HEIGHT - 1e-4f);
        for (int y = y0; y <= y1; y++) for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) if (VSolid(x, y, z)) return true;
        return false;
    }

    void VMoveAxis(int axis, float delta)
    {
        if (Mathf.Abs(delta) < 1e-6f) { if (axis == 1) vlGround = VOverlap(vlPos + new Vector3(0, -0.02f, 0)); return; }
        var p = vlPos; p[axis] += delta;
        if (!VOverlap(p)) { vlPos = p; return; }
        if (axis == 1)
        {
            if (delta < 0) { p.y = Mathf.Floor(p.y) + 1f; vlGround = true; }
            else p.y = Mathf.Floor(p.y + V_HEIGHT) - V_HEIGHT - 1e-3f;
            vlVel.y = 0f;
            if (!VOverlap(p)) vlPos = p;
            return;
        }
        // 1칸 턱 자동 오르기
        var up = p; up.y = Mathf.Floor(vlPos.y + 1e-3f) + 1f;
        if (vlGround && up.y - vlPos.y <= 1.01f && !VOverlap(up)) { vlStepVis += up.y - vlPos.y; vlPos = up; return; }
        // 벽에 붙이기
        if (delta > 0) p[axis] = Mathf.Floor(p[axis] + V_HALF) - V_HALF - 1e-3f;
        else p[axis] = Mathf.Floor(p[axis] - V_HALF) + 1f + V_HALF + 1e-3f;
        if (!VOverlap(p)) vlPos = p;
    }

    // ======================================================================
    // 포인터: 하이라이트 · 놓기 · 부수기
    // ======================================================================
    /// nx, ny: 0~1 화면 좌표 (ny 는 위에서부터). click = 편집 실행
    void VillagePoint(float nx, float ny, bool click)
    {
        if (!cam || !vlRoot) return;
        vlLastPoint = new Vector2(nx, ny);
        var ray = cam.ScreenPointToRay(new Vector3(nx * Screen.width, (1f - ny) * Screen.height, 0f));
        bool hit = VRaycast(ray.origin - V_O, ray.direction, 60f, out var cell, out var normal);
        if (!hit) { if (vlHL) vlHL.gameObject.SetActive(false); if (click) Emit("village_miss", new JObject { ["reason"] = "블록을 눌러 주세요" }); return; }
        var target = vlBreak ? cell : cell + normal;
        // 🖍️ 학교 칠판 앞면을 누르면 낙서판 열기 (놓기·부수기 대신)
        if (vlBoardOn && normal.z == 1 && cell.z == vbZ && cell.x >= vbX0 && cell.x <= vbX1 && cell.y >= vbY0 && cell.y <= vbY1)
        {
            if (vlHL) vlHL.gameObject.SetActive(false);
            if (click)
            {
                if ((new Vector3(cell.x + 0.5f, cell.y + 0.5f, cell.z + 1f) - (vlPos + new Vector3(0, 0.9f, 0))).magnitude <= 20f) Emit("village_board", new JObject());
                else Emit("village_miss", new JObject { ["reason"] = "칠판에 더 가까이 가서 눌러 주세요" });
            }
            return;
        }
        // 🏠 멀리서(카메라 거리 11 이상) 부수기 = 집 통째 회수 요청 → 웹이 서버에 확인 (블록은 여기서 지우지 않음)
        if (vlBreak && camDistGoal >= V_FAR)
        {
            if (vlHL)
            {
                vlHL.gameObject.SetActive(true);
                vlHL.localPosition = new Vector3(cell.x + 0.5f, cell.y + 0.5f, cell.z + 0.5f);
                var hr = vlHL.GetComponent<Renderer>(); hr.sharedMaterial = vlMatHlBreak; hr.enabled = true;
            }
            if (click) Emit("village_pick", new JObject { ["x"] = cell.x, ["y"] = cell.y, ["z"] = cell.z });
            return;
        }
        var center = new Vector3(target.x + 0.5f, target.y + 0.5f, target.z + 0.5f);
        bool ok = (center - (vlPos + new Vector3(0, 0.9f, 0))).magnitude <= V_REACH && target.y >= 0 && target.y < VH
                  && target.x >= 0 && target.z >= 0 && target.x < VW && target.z < VW;
        byte cur = VGet(target.x, target.y, target.z);
        if (vlBreak) ok &= target.y > 0 && cur != 0 && cur != V_FENCE;
        else ok &= cur == 0 && !VBoxHitsMe(target);
        string ruleWhy = VRuleBlock(target.x, target.z);
        if (ruleWhy != null) ok = false;
        if (vlHL)
        {
            vlHL.gameObject.SetActive(true);
            vlHL.localPosition = center;
            var r = vlHL.GetComponent<Renderer>();
            r.sharedMaterial = vlBreak ? vlMatHlBreak : vlMatHlPlace;
            r.enabled = ok;
        }
        if (click && !ok)
        {
            float dist = (center - (vlPos + new Vector3(0, 0.9f, 0))).magnitude;
            string why = ruleWhy != null ? ruleWhy : dist > V_REACH ? "너무 멀어요 (가까이 가서 눌러 주세요)" : vlBreak ? (target.y == 0 ? "바닥은 부술 수 없어요" : cur == V_FENCE ? "울타리는 바꿀 수 없어요" : "부술 블록이 없어요") : (cur != 0 ? "이미 블록이 있어요" : "내 몸이 있는 칸이에요");
            Emit("village_miss", new JObject { ["reason"] = why });
        }
        if (!click || !ok) return;
        byte nb = vlBreak ? (byte)0 : vlSel;
        VillageSet(target.x, target.y, target.z, nb);
        VillageFlushDirty();
        Emit("village_edit", new JObject { ["ops"] = new JArray { new JObject { ["x"] = target.x, ["y"] = target.y, ["z"] = target.z, ["b"] = nb, ["from"] = cur } } });
    }

    bool VBoxHitsMe(Vector3Int c)
    {
        return c.x + 1 > vlPos.x - V_HALF && c.x < vlPos.x + V_HALF && c.z + 1 > vlPos.z - V_HALF && c.z < vlPos.z + V_HALF
               && c.y + 1 > vlPos.y && c.y < vlPos.y + V_HEIGHT;
    }

    /// 격자 DDA (Amanatides & Woo) — 월드 로컬 좌표
    bool VRaycast(Vector3 o, Vector3 d, float maxT, out Vector3Int cell, out Vector3Int normal)
    {
        cell = new Vector3Int(Mathf.FloorToInt(o.x), Mathf.FloorToInt(o.y), Mathf.FloorToInt(o.z));
        normal = Vector3Int.zero;
        int sx = d.x > 0 ? 1 : -1, sy = d.y > 0 ? 1 : -1, sz = d.z > 0 ? 1 : -1;
        float tdx = Mathf.Abs(1f / (Mathf.Abs(d.x) < 1e-6f ? 1e-6f : d.x)), tdy = Mathf.Abs(1f / (Mathf.Abs(d.y) < 1e-6f ? 1e-6f : d.y)), tdz = Mathf.Abs(1f / (Mathf.Abs(d.z) < 1e-6f ? 1e-6f : d.z));
        float tmx = ((sx > 0 ? cell.x + 1 : cell.x) - o.x) / (Mathf.Abs(d.x) < 1e-6f ? 1e-6f : d.x);
        float tmy = ((sy > 0 ? cell.y + 1 : cell.y) - o.y) / (Mathf.Abs(d.y) < 1e-6f ? 1e-6f : d.y);
        float tmz = ((sz > 0 ? cell.z + 1 : cell.z) - o.z) / (Mathf.Abs(d.z) < 1e-6f ? 1e-6f : d.z);
        float t = 0f;
        for (int i = 0; i < 400 && t <= maxT; i++)
        {
            if (cell.y < VH && cell.y >= 0 && VGet(cell.x, cell.y, cell.z) != 0) return true;
            if (tmx < tmy && tmx < tmz) { cell.x += sx; t = tmx; tmx += tdx; normal = new Vector3Int(-sx, 0, 0); }
            else if (tmy < tmz) { cell.y += sy; t = tmy; tmy += tdy; normal = new Vector3Int(0, -sy, 0); }
            else { cell.z += sz; t = tmz; tmz += tdz; normal = new Vector3Int(0, 0, -sz); }
            if (cell.y < -1 && sy < 0) return false;
        }
        return false;
    }

    /// 카메라 입력 (vlMode 일 때 JsLobbyCam 에서 호출) — 로비 범위 clamp 를 타지 않는다 (농구 검은 화면 교훈)
    void VillageCam(float dYaw, float dPitch, float zoom)
    {
        camYawGoal += dYaw;
        camPitchGoal = Mathf.Clamp(camPitchGoal + dPitch, 5f, 80f);
        if (zoom > 0f) camDistGoal = Mathf.Clamp(camDistGoal * zoom, 3f, 16f);
    }

    // ---- 🖍️ 학교 칠판 {x0,x1,y0,y1,z,img} — 칠판 앞면(+z)에 낙서 그림을 붙임 ----
    bool vlBoardOn; int vbX0, vbX1, vbY0, vbY1, vbZ; string vlBoardUrl;
    public void JsVillageBoard(string json)
    {
        if (!vlMode || !vlRoot) return;
        JObject o; try { o = JObject.Parse(json); } catch { return; }
        int x0 = (int)o["x0"], x1 = (int)o["x1"], y0 = (int)o["y0"], y1 = (int)o["y1"], z = (int)o["z"];
        vlBoardOn = true;
        vbX0 = x0; vbX1 = x1; vbY0 = y0; vbY1 = y1; vbZ = z;
        string img = (string)o["img"];
        var old = vlRoot.Find("School Board"); if (old) Destroy(old.gameObject);
        if (!string.IsNullOrEmpty(vlBoardUrl) && vlBoardUrl != img && texCache.TryGetValue(vlBoardUrl, out var ot)) { texCache.Remove(vlBoardUrl); if (ot) Destroy(ot); }
        vlBoardUrl = img;
        float w = x1 - x0 + 1, h = y1 - y0 + 1;
        V(vlRoot, MeshGen.PlaneDouble(w - 0.04f, h - 0.04f), UnlitMat("#1f2a24", img), new Vector3(x0 + w / 2f, y0 + h / 2f, z + 1.02f), Quaternion.Euler(0, 180f, 0), name: "School Board");
    }

    // ---- 🚀 빠른 이동 {x, z, yaw} ----
    public void JsTeleport(string json)
    {
        if (!vlMode || !vlMe) return;
        JObject o; try { o = JObject.Parse(json); } catch { return; }
        float x = Mathf.Clamp((float)(o["x"] ?? vlPos.x), 0.5f, VW - 0.5f), z = Mathf.Clamp((float)(o["z"] ?? vlPos.z), 0.5f, VW - 0.5f);
        vlPos = new Vector3(x, VillageTopY((int)x, (int)z), z);
        vlVel = Vector3.zero; vlGround = false;
        vlMe.localPosition = vlPos;
        if (o["yaw"] != null) { vlMe.localRotation = Quaternion.Euler(0, (float)o["yaw"], 0); camYawGoal = (float)o["yaw"]; camYaw = camYawGoal; }
        camTarget = camTargetGoal = V_O + vlPos + new Vector3(0, 1.5f, 0);
        vlLastSent = new Vector3(-99, 0, 0);
    }

    // ---- 💬 머리 위 말풍선 {member('' = 나), img} — 5초 ----
    public void JsVillageBubble(string json)
    {
        if (!vlMode) return;
        JObject o; try { o = JObject.Parse(json); } catch { return; }
        string m = (string)o["member"] ?? "";
        Transform host = string.IsNullOrEmpty(m) ? vlMe : (vlPlayers.TryGetValue(m, out var pl) ? pl.root : null);
        if (!host) return;
        var old = host.Find("Chat Bubble"); if (old) { vlTags.Remove(old); Destroy(old.gameObject); }
        var t = V(host, MeshGen.PlaneDouble(2.0f, 0.62f), UnlitMat("#ffffff", (string)o["img"]), new Vector3(0, 3.05f, 0), name: "Chat Bubble").transform;
        vlTags.Add(t);
        StartCoroutine(BubbleEnd(t, 5f));
    }
    System.Collections.IEnumerator BubbleEnd(Transform t, float s)
    {
        yield return new WaitForSeconds(s);
        if (t) { vlTags.Remove(t); Destroy(t.gameObject); }
    }

    // ---- 편집 권한 (서버와 같은 규칙을 미리 검사 → 거절될 편집은 아예 하지 않음) ----
    bool vrAdmin, vrHas; string vrMe = "";
    RectInt vrPlaza = new RectInt(36, 36, 24, 24);
    readonly List<(RectInt r, string owner)> vrPlots = new List<(RectInt, string)>();
    /// {admin, me, plaza:{x0,z0,x1,z1}, plots:[{x0,z0,x1,z1,member}]}
    public void JsVillageRules(string json)
    {
        JObject o; try { o = JObject.Parse(json); } catch { return; }
        vrHas = true; vrAdmin = (bool?)o["admin"] ?? false; vrMe = (string)o["me"] ?? "";
        if (o["plaza"] is JObject pz) vrPlaza = new RectInt((int)pz["x0"], (int)pz["z0"], (int)pz["x1"] - (int)pz["x0"] + 1, (int)pz["z1"] - (int)pz["z0"] + 1);
        vrPlots.Clear();
        if (o["plots"] is JArray arr) foreach (var p in arr) vrPlots.Add((new RectInt((int)p["x0"], (int)p["z0"], (int)p["x1"] - (int)p["x0"] + 1, (int)p["z1"] - (int)p["z0"] + 1), (string)p["member"]));
    }
    string VRuleBlock(int x, int z)
    {
        if (!vrHas || vrAdmin) return null;
        if (string.IsNullOrEmpty(vrMe)) return "구경 중에는 지을 수 없어요 (멤버로 들어와 주세요)";
        var c = new Vector2Int(x, z);
        if (vrPlaza.Contains(c)) return "광장은 관리자만 꾸밀 수 있어요 (내 집 터나 공용 땅에 지어 주세요)";
        foreach (var (r, owner) in vrPlots)
            if (r.Contains(c)) return string.IsNullOrEmpty(owner) ? "빈 집 터예요 (주인 배정 전)" : owner == vrMe ? null : $"{owner}의 집 터예요";
        return null;
    }

    static float PF(string[] p, int i) => p.Length > i && float.TryParse(p[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0f;
    /// "x|y|run" (-1~1), y+ = 카메라 앞
    public void JsMove(string s) { var p = (s ?? "").Split('|'); moveIn = Vector2.ClampMagnitude(new Vector2(PF(p, 0), PF(p, 1)), 1f); runOn = PF(p, 2) > 0.5f; }
    /// "dYaw|dPitch|zoom" 또는 "reset"
    public void JsCam(string s)
    {
        if (s == "reset") { camPitchGoal = 28f; camDistGoal = 7.5f; camYawGoal = vlMe ? vlMe.localEulerAngles.y : camYawGoal; return; }
        var p = (s ?? "").Split('|'); VillageCam(PF(p, 0), PF(p, 1), PF(p, 2));
    }
    /// "nx|ny|click" (0~1, y 는 위에서부터)
    public void JsPoint(string s) { if (!vlMode) return; var p = (s ?? "").Split('|'); if (p.Length < 2) return; VillagePoint(PF(p, 0), PF(p, 1), p.Length > 2 && p[2] == "1"); }

    // ======================================================================
    // 이름표 · 다른 멤버 · 집 터 팻말
    // ======================================================================
    void VTag(Transform parent, string url)
    {
        if (string.IsNullOrEmpty(url)) return;
        var t = V(parent, MeshGen.PlaneDouble(1.1f, 0.28f), UnlitMat("#0f172a", url), new Vector3(0, 2.55f, 0), name: "Name Tag").transform;
        vlTags.Add(t);
    }
    readonly List<Transform> vlTags = new List<Transform>();

    class VPlayer { public Transform root, body; public Vector3 target; public float yaw, ph; public string sig, tag; public float seen; }
    readonly Dictionary<string, VPlayer> vlPlayers = new Dictionary<string, VPlayer>();

    /// [{member,x,y,z,yaw,color,look,sig,tag}] — 이 목록에 없는 사람은 사라짐
    public void JsVillagePlayers(string json)
    {
        if (!vlMode) return;
        JArray arr; try { arr = JArray.Parse(json); } catch { return; }
        var seen = new HashSet<string>();
        foreach (var it in arr)
        {
            string m = (string)it["member"]; if (string.IsNullOrEmpty(m)) continue;
            seen.Add(m);
            var tp = new Vector3((float)it["x"], (float)it["y"], (float)it["z"]);
            if (!vlPlayers.TryGetValue(m, out var pl))
            {
                pl = new VPlayer();
                pl.root = new GameObject("Player " + m).transform; pl.root.SetParent(vlRoot, false);
                pl.root.localPosition = tp;
                pl.body = new GameObject("Body").transform; pl.body.SetParent(pl.root, false); pl.body.localScale = Vector3.one * 1.4f;
                vlPlayers[m] = pl;
            }
            string sig = (string)it["sig"] ?? "";
            if (sig != pl.sig) { pl.sig = sig; BuildAvatarBody(pl.body, (string)it["color"] ?? "#38bdf8", it["look"] as JObject); }
            string tag = (string)it["tag"] ?? "";
            if (tag != pl.tag)
            {
                pl.tag = tag;
                var old = pl.root.Find("Name Tag"); if (old) { vlTags.Remove(old); Destroy(old.gameObject); }
                VTag(pl.root, tag);
            }
            if ((tp - pl.target).sqrMagnitude > 400f) pl.root.localPosition = tp; // 너무 멀면 순간이동
            pl.target = tp; pl.yaw = (float)(it["yaw"] ?? 0);
        }
        var gone = new List<string>();
        foreach (var kv in vlPlayers) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
        foreach (var m in gone) { if (vlPlayers[m].root) { var nt = vlPlayers[m].root.Find("Name Tag"); if (nt) vlTags.Remove(nt); Destroy(vlPlayers[m].root.gameObject); } vlPlayers.Remove(m); }
    }

    void VillagePlayersTick(float dt)
    {
        foreach (var pl in vlPlayers.Values)
        {
            if (!pl.root) continue;
            var cur = pl.root.localPosition;
            var d = pl.target - cur;
            bool walking = new Vector2(d.x, d.z).sqrMagnitude > 0.003f;
            pl.root.localPosition = Vector3.Lerp(cur, pl.target, 1f - Mathf.Exp(-dt * 8f));
            pl.root.localRotation = Quaternion.Slerp(pl.root.localRotation, Quaternion.Euler(0, pl.yaw, 0), 1f - Mathf.Exp(-dt * 10f));
            pl.ph = walking ? pl.ph + dt * 11f : Mathf.MoveTowards(pl.ph, 0f, dt * 6f);
            if (pl.body) pl.body.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(pl.ph)) * 0.06f, 0);
        }
        if (cam) foreach (var t in vlTags) if (t) t.rotation = Quaternion.LookRotation(t.position - cam.transform.position);
    }

    /// 집 터 팻말 [{x,z,yaw,img}] (블록 좌표, 이미지 = React 가 그린 "#3 강맹의 집")
    public void JsVillageSigns(string json)
    {
        if (!vlMode) return;
        JArray arr; try { arr = JArray.Parse(json); } catch { return; }
        var old = vlRoot.Find("Plot Signs"); if (old) Destroy(old.gameObject);
        var root = new GameObject("Plot Signs").transform; root.SetParent(vlRoot, false);
        var post = Std("#5b4026", 0f, 0.8f);
        foreach (var it in arr)
        {
            var p = new Vector3((float)it["x"] + 0.5f, V_GROUND, (float)it["z"] + 0.5f);
            var s = new GameObject("Sign").transform; s.SetParent(root, false); s.localPosition = p; s.localRotation = Quaternion.Euler(0, (float)(it["yaw"] ?? 0), 0);
            V(s, MeshGen.BoxSingle(0.1f, 1.6f, 0.1f), post, new Vector3(0, 0.8f, 0), name: "Post");
            V(s, MeshGen.BoxSingle(1.9f, 0.62f, 0.06f), post, new Vector3(0, 1.75f, 0), name: "Board");
            V(s, MeshGen.PlaneDouble(1.8f, 0.52f), UnlitMat("#1f2937", (string)it["img"]), new Vector3(0, 1.75f, 0.035f), Quaternion.Euler(0, 180f, 0), name: "Text");
        }
    }

#if UNITY_EDITOR
    // ======================================================================
    // 에디터 테스트: 마을 생성 → 걷기·턱 오르기·점프·놓기·부수기 → 스크린샷
    // ======================================================================
    void VSnapCam()
    {
        camTarget = camTargetGoal; camYaw = camYawGoal; camPitch = camPitchGoal; camDist = camDistGoal;
        ApplyCam(); cam.fieldOfView = 50f;
    }
    void VSteps(int n) { for (int i = 0; i < n; i++) { VillageTick(1f / 60f); VSnapCam(); } }
    void VShot(string path)
    {
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt; cam.aspect = 1280f / 720f; cam.Render();
        RenderTexture.active = rt;
        var img = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        img.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); img.Apply();
        System.IO.File.WriteAllBytes(path, img.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null;
    }

    public static void SimVillage(string outPrefix)
    {
        var go = new GameObject("Game");
        var g = go.AddComponent<CraneGame>();
        g.Awake();
        g.simMode = true; g.embedded = false;
        g.JsVillageEnter("{\"color\":\"#f472b6\",\"spawn\":{\"x\":48.5,\"z\":48.5}}");
        g.VSteps(30);
        Debug.Log($"[VILLAGE] spawn pos={g.vlPos} ground={g.vlGround}");
        // 1) 앞(+z)으로 걷기: 카메라 yaw 0 → 앞 = +z
        var start = g.vlPos;
        g.VillageSet(48, 4, 51, 8); g.VillageSet(49, 4, 51, 8);                     // 1칸 턱
        g.VillageSet(48, 4, 55, 8); g.VillageSet(48, 5, 55, 8); g.VillageSet(49, 4, 55, 8); g.VillageSet(49, 5, 55, 8); // 2칸 벽
        g.VillageFlushDirty();
        g.moveIn = new Vector2(0f, 1f);
        g.VSteps(90);
        Debug.Log($"[VILLAGE] after walk 1.5s pos={g.vlPos} (step-up expected y=5)");
        g.VSteps(120);
        Debug.Log($"[VILLAGE] blocked by 2-high wall pos={g.vlPos} (z should stay < 55)");
        g.JsVillageJump(); g.VSteps(60);
        Debug.Log($"[VILLAGE] after jump pos={g.vlPos}");
        g.moveIn = Vector2.zero; g.VSteps(30);
        // 2) 놓기: 화면 가운데 조금 아래(아바타 앞 바닥)를 클릭
        int before = 0; foreach (var b in g.vlW) if (b != 0) before++;
        g.vlSel = 12; g.VillagePoint(0.5f, 0.75f, true); g.VillagePoint(0.45f, 0.75f, true);
        int afterPlace = 0; foreach (var b in g.vlW) if (b != 0) afterPlace++;
        g.JsVillageMode("break"); g.VillagePoint(0.5f, 0.75f, true);
        int afterBreak = 0; foreach (var b in g.vlW) if (b != 0) afterBreak++;
        Debug.Log($"[VILLAGE] blocks before={before} afterPlace={afterPlace} afterBreak={afterBreak}");
        g.JsVillageMode("place");
        // 작은 집 하나 지어 놓고 사진
        for (int x = 40; x <= 44; x++) for (int y = 4; y <= 6; y++) { g.VillageSet(x, y, 44, 7); g.VillageSet(x, y, 40, 7); }
        for (int z = 40; z <= 44; z++) for (int y = 4; y <= 6; y++) { g.VillageSet(40, y, z, 9); g.VillageSet(44, y, z, 8); }
        for (int x = 40; x <= 44; x++) for (int z = 40; z <= 44; z++) g.VillageSet(x, 7, z, 6);
        g.VillageSet(42, 4, 44, 0); g.VillageSet(42, 5, 44, 0);
        for (int i = 0; i < 5; i++) { g.VillageSet(46, 4 + i, 42, 6); }
        for (int x = 45; x <= 47; x++) for (int z = 41; z <= 43; z++) for (int y = 8; y <= 10; y++) g.VillageSet(x, y, z, 10);
        for (int i = 0; i < 8; i++) g.VillageSet(50 + i, 4, 40, (byte)(11 + i));
        g.VillageSet(52, 4, 42, 19); g.VillageSet(53, 4, 42, 5); g.VillageSet(54, 4, 42, 4); g.VillageSet(55, 4, 42, 3); g.VillageSet(56, 4, 42, 2);
        g.VillageFlushDirty();
        g.vlPos = new Vector3(48.5f, 4f, 37f); g.vlVel = Vector3.zero;
        g.camYawGoal = 200f; g.camPitchGoal = 24f; g.camDistGoal = 9f;
        g.VSteps(5);
        g.VillagePoint(0.42f, 0.62f, false);
        g.VShot(outPrefix + "_3p.png");
        g.camYawGoal = 225f; g.camPitchGoal = 55f; g.camDistGoal = 30f; g.VSteps(2);
        g.VShot(outPrefix + "_wide.png");
        g.camPitchGoal = 80f; g.camDistGoal = 95f; g.camTargetGoal = V_O + new Vector3(48, 0, 48); g.camTarget = g.camTargetGoal;
        { var rot = Quaternion.Euler(80f, g.camYawGoal, 0f); g.cam.transform.position = g.camTargetGoal - rot * Vector3.forward * 95f; g.cam.transform.rotation = rot; g.cam.farClipPlane = 300f; RenderSettings.fogEndDistance = 400f; RenderSettings.fogStartDistance = 300f; }
        g.VShot(outPrefix + "_top.png");
        Object.DestroyImmediate(go);
    }
#endif
}
