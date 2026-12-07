using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 에디터를 열지 않고 CLI로 WebGL 빌드:
///   Unity.exe -batchmode -quit -projectPath G:\gacha\aial-village-unity -executeMethod BuildScript.BuildWebGL -logFile G:\gacha\build.log
/// 에디터에서는 상단 메뉴 [AIAL > Build WebGL] 로도 실행 가능.
/// </summary>
public static class BuildScript
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string MatDir = "Assets/Resources/Materials";

    [MenuItem("AIAL/Setup Scene + Materials")]
    public static void Setup()
    {
        EnsureMaterials();
        EnsureScene();
        AssetDatabase.SaveAssets();
    }

    [MenuItem("AIAL/Build WebGL")]
    public static void BuildWebGL()
    {
        Setup();

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);

        PlayerSettings.companyName = "AIAL";
        PlayerSettings.productName = "AIAL Village";
        PlayerSettings.SplashScreen.show = false;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.runInBackground = true;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = false;
        PlayerSettings.WebGL.nameFilesAsHashes = true;     // 파일명 = 해시 → 브라우저 영구 캐시, 새 빌드 때만 재다운로드
        PlayerSettings.WebGL.dataCaching = true;           // IndexedDB 캐시
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.template = "PROJECT:Gacha";
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
        // 씬을 런타임 코드로 생성하므로 엔진 코드 스트리핑 시 BoxCollider/HingeJoint 등이 제거됨 → 끔
        PlayerSettings.stripEngineCode = false;

        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/VillageWebGL"));
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        });
        Debug.Log($"[AIAL] Build result: {report.summary.result}, size {report.summary.totalSize / 1024 / 1024} MB → {outDir}");
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    static void EnsureMaterials()
    {
        Directory.CreateDirectory(MatDir);
        var std = Shader.Find("Standard");

        Make("Base", std, m => { m.color = Color.white; m.SetFloat("_Glossiness", 0.4f); });

        Make("Glass", std, m =>
        {
            m.color = new Color(0.75f, 0.9f, 1f, 0.08f);
            m.SetFloat("_Mode", 3f);   // Transparent
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHABLEND_ON");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetFloat("_Glossiness", 0.95f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        });

        Make("Neon", std, m =>
        {
            m.color = Color.white;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(1.6f, 1.4f, 1.0f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        });

        // 인형 PNG 누끼(알파) 컷아웃 — Three alphaTest 0.08 대응
        Make("Cutout", std, m =>
        {
            m.color = Color.white;
            m.SetFloat("_Mode", 1f);
            m.SetFloat("_Cutoff", 0.08f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            m.SetInt("_ZWrite", 1);
            m.EnableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetFloat("_Glossiness", 0.08f);
            m.SetFloat("_SpecularHighlights", 0f);
            m.SetFloat("_GlossyReflections", 0f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        });

    }

    static void Make(string name, Shader shader, System.Action<Material> init)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        init(m);
        EditorUtility.SetDirty(m);
    }

    static void EnsureScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Game").AddComponent<CraneGame>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }
}
