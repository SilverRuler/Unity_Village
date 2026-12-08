using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// 🧱 AIAL 블록 마을 (village.silverruler.cloud) — Unity 공통 기반.
///  클래스 이름은 가챠 프로젝트와 같은 CraneGame (GameObject "Game") — 아바타 꾸미기 코드(LobbyAvatarLook.cs)를 그대로 재사용하기 위해.
///  React ↔ Unity: SendMessage('Game', 'JsXxx', str) / window.__aialUnityBridge.emit(type, json)  (Plugins/WebGL/AialBridge.jslib)
/// </summary>
public partial class CraneGame : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int AialIsEmbedded();
    [DllImport("__Internal")] static extern void AialEmit(string type, string payload);
#else
    static int AialIsEmbedded() => 0;
    static void AialEmit(string type, string payload) { }
#endif
    static void Emit(string type, JObject o) => AialEmit(type, o.ToString(Newtonsoft.Json.Formatting.None));

    bool simMode, embedded;
    Camera cam;
    Material matBase, matGlass, matNeon, matCutout;
    readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
    readonly Dictionary<string, List<Action<Texture2D>>> texPending = new Dictionary<string, List<Action<Texture2D>>>();

    // 3인칭 궤도 카메라
    Vector3 camTarget, camTargetGoal;
    float camYaw, camYawGoal, camPitch = 28f, camPitchGoal = 28f, camDist = 7.5f, camDistGoal = 7.5f;

    void Awake()
    {
        Application.targetFrameRate = 60;
        embedded = AialIsEmbedded() == 1;
#if UNITY_WEBGL && !UNITY_EDITOR
        // 키 입력은 웹(React)이 JsMove 등으로 넘겨줌 → Unity가 키보드를 가로채면 채팅창에 영어가 안 써짐
        WebGLInput.captureAllKeyboardInput = false;
#endif
        matBase = Resources.Load<Material>("Materials/Base");
        matGlass = Resources.Load<Material>("Materials/Glass");
        matNeon = Resources.Load<Material>("Materials/Neon");
        matCutout = Resources.Load<Material>("Materials/Cutout");
        if (!cam)
        {
            var cg = new GameObject("Main Camera");
            cam = cg.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f; cam.farClipPlane = 260f; cam.fieldOfView = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor;
        }
        QualitySettings.shadows = ShadowQuality.Disable;
    }

    void Start()
    {
        // React 없이 열면(단독 테스트) 바로 평지 마을
        if (!embedded && !simMode) JsVillageEnter("{}");
        Emit("unity_ready", new JObject());
    }

    void Update()
    {
        float dt = Time.deltaTime;
        VillageTick(dt);
        float k = 1f - Mathf.Exp(-dt * 9f);
        camYaw = Mathf.LerpAngle(camYaw, camYawGoal, k);
        camPitch = Mathf.Lerp(camPitch, camPitchGoal, k);
        camDist = Mathf.Lerp(camDist, camDistGoal, k);
        camTarget = Vector3.Lerp(camTarget, camTargetGoal, 1f - Mathf.Exp(-dt * 14f));
        ApplyCam();
    }

    void ApplyCam()
    {
        if (!cam) return;
        var rot = Quaternion.Euler(camPitch, camYaw, 0f);
        cam.transform.rotation = rot;
        cam.transform.position = camTarget - rot * Vector3.forward * camDist;
    }

    // ---- 헬퍼 (가챠 프로젝트와 같은 시그니처) ----
    static Color Hex(string hex, Color fb = default) => !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : fb;

    Material Std(string hex, float metal, float rough, string emHex = null, float emI = 0f)
    {
        Material m;
        if (!string.IsNullOrEmpty(emHex) && emI > 0f) { m = new Material(matNeon); m.SetColor("_EmissionColor", Hex(emHex) * emI); }
        else m = new Material(matBase);
        m.color = Hex(hex, Color.white);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Glossiness", Mathf.Clamp01(1f - rough));
        return m;
    }

    Material Trans(string hex, float alpha)
    {
        var m = new Material(matGlass);
        var c = Hex(hex, Color.white); c.a = alpha;
        m.color = c;
        m.SetFloat("_Glossiness", 0.35f);
        m.SetFloat("_Metallic", 0f);
        return m;
    }

    Material UnlitMat(string hex, string url)
    {
        var m = new Material(matNeon) { color = Color.black };
        m.SetFloat("_Glossiness", 0f);
        m.SetColor("_EmissionColor", Hex(hex));
        if (!string.IsNullOrEmpty(url))
            LoadTex(url, t => { if (!m) return; m.SetTexture("_EmissionMap", t); m.SetColor("_EmissionColor", Color.white); });
        return m;
    }

    GameObject V(Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion? rot = null, Vector3? scale = null, string name = "v")
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = rot ?? Quaternion.identity;
        g.transform.localScale = scale ?? Vector3.one;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return g;
    }

    void LoadTex(string url, Action<Texture2D> done)
    {
        if (texCache.TryGetValue(url, out var t) && t) { done(t); return; }
        if (texPending.TryGetValue(url, out var list)) { list.Add(done); return; }
        texPending[url] = new List<Action<Texture2D>> { done };
        StartCoroutine(LoadTexCo(url));
    }

    IEnumerator LoadTexCo(string url)
    {
        using var req = UnityWebRequestTexture.GetTexture(url);
        yield return req.SendWebRequest();
        Texture2D tex = null;
        if (req.result == UnityWebRequest.Result.Success)
        {
            tex = DownloadHandlerTexture.GetContent(req);
            tex.wrapMode = TextureWrapMode.Clamp;
            texCache[url] = tex;
        }
        if (texPending.TryGetValue(url, out var list)) { texPending.Remove(url); foreach (var cb in list) if (tex) cb(tex); }
    }

    // ---- 아바타 꾸미기(LobbyAvatarLook.cs)가 쓰는 것: 마을에서는 펫을 단순 표현 ----
    static readonly Vector3 PET_OFFSET = new Vector3(-0.45f, 0f, -0.35f);
    void RegisterPet(Transform pet, Transform owner) { }
    void BuildCapsuleVisual(Transform vis, string colorHex, string img)
    {
        V(vis, MeshGen.Sphere(0.09f, 12, 10), Std(string.IsNullOrEmpty(colorHex) ? "#f472b6" : colorHex, 0.1f, 0.4f), Vector3.zero, name: "Capsule");
    }
    Transform BuildBigDollModel(Transform parent, Vector3 localPos, float height, string imgUrl, string name = "Big Doll 3D")
    {
        var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = localPos;
        var m = new Material(matCutout);
        if (!string.IsNullOrEmpty(imgUrl)) LoadTex(imgUrl, tx => { if (m) m.mainTexture = tx; });
        V(t, MeshGen.PlaneDouble(height * 0.7f, height), m, new Vector3(0, height / 2f, 0), name: "Doll");
        return t;
    }
}
