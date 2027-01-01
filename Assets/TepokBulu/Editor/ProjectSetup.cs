using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TepokBulu.EditorTools
{
    /// <summary>
    /// Builds everything that Unity itself must generate: import settings, URP assets, materials, athletes and the match scene.
    /// Runs once when the project is first opened. Run it again from the menu to rebuild (this overwrites the generated files).
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        const string Root = "Assets/TepokBulu/", Art = Root + "Art/", Gen = Root + "Settings/", ScenePath = Root + "Scenes/Match.unity", Urp = "Packages/com.unity.render-pipelines.universal/";

        static ProjectSetup() { if (!Application.isBatchMode) EditorApplication.delayCall += FirstRun; }
        static void FirstRun() { if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += FirstRun; return; } if (!File.Exists(ScenePath)) Run(); }

        [MenuItem("Tepok Bulu/Siapkan ulang proyek")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            try
            {
                Bar("Pengaturan impor", .05f); foreach (var d in new[] { Gen, Gen + "Materials", Gen + "Athletes", Root + "Scenes" }) Directory.CreateDirectory(d); AssetDatabase.Refresh(); ImportSettings();
                Bar("Render pipeline", .35f); Pipeline(); Player();
                Bar("Material", .5f); var m = Materials();
                Bar("Atlet", .65f); var athletes = Athletes(m, out var umpire, out var judge);
                Bar("Scene", .8f); Scene(m, athletes, umpire, judge); AssetDatabase.SaveAssets(); Debug.Log("Tepok Bulu siap. Tekan Play untuk mencoba.");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }
        static void Bar(string t, float p) => EditorUtility.DisplayProgressBar("Menyiapkan Tepok Bulu", t, p);
        static T Load<T>(string path) where T : Object { var a = AssetDatabase.LoadAssetAtPath<T>(path); if (!a) Debug.LogError("Aset tidak ditemukan: " + path); return a; }
        /// <summary>Creates the asset, or overwrites the old one in place so references stay valid.</summary>
        static T Store<T>(T a, string path) where T : Object { var old = AssetDatabase.LoadAssetAtPath<T>(path); if (old) { EditorUtility.CopySerialized(a, old); old.name = Path.GetFileNameWithoutExtension(path); EditorUtility.SetDirty(old); return old; } AssetDatabase.CreateAsset(a, path); return a; }

        // ------------------------------------------------------------ importers
        static void ImportSettings()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Art.TrimEnd('/') }))
            {
                var i = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)); bool person = i.assetPath.Contains("/Athletes/");
                i.materialImportMode = ModelImporterMaterialImportMode.None; i.importAnimation = false; i.importCameras = i.importLights = i.importBlendShapes = false; i.animationType = person ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None; i.importNormals = ModelImporterNormals.Import; i.importTangents = ModelImporterTangents.CalculateMikk; i.optimizeGameObjects = false; i.meshCompression = ModelImporterMeshCompression.Off; i.SaveAndReimport();
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid); var i = AssetImporter.GetAtPath(path) as TextureImporter; if (!i) continue; var n = Path.GetFileNameWithoutExtension(path);
                bool normal = n.EndsWith("_Normal"), mask = n.EndsWith("_Mask"); i.textureType = normal ? TextureImporterType.NormalMap : n == "UI_Circle" ? TextureImporterType.Sprite : TextureImporterType.Default; if (n == "UI_Circle") i.spriteImportMode = SpriteImportMode.Single; i.sRGBTexture = !normal && !mask; i.mipmapEnabled = n != "T_Crowd_Palette" && n != "UI_Circle"; i.streamingMipmaps = false; i.anisoLevel = n.StartsWith("T_Court") || n.StartsWith("T_Wood") || n.StartsWith("T_Net") ? 8 : 4; i.alphaIsTransparency = n == "T_Net_Albedo" || n == "UI_Circle"; i.maxTextureSize = n.StartsWith("T_Court") || n.StartsWith("T_Led") ? 4096 : 2048; i.wrapMode = TextureWrapMode.Repeat;
                if (n == "T_Crowd_Palette") { i.filterMode = FilterMode.Point; i.textureCompression = TextureImporterCompression.Uncompressed; } if (n == "T_Net_Albedo") { i.mipMapsPreserveCoverage = true; i.alphaTestReferenceValue = .4f; }
                i.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = n != "T_Crowd_Palette" && n != "UI_Circle", maxTextureSize = n.StartsWith("T_Court") ? 4096 : 2048, format = normal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6 }); i.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------ rendering and player settings
        static void Pipeline()
        {
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Gen + "TepokBulu_Renderer.asset");
            if (!rd) { rd = ScriptableObject.CreateInstance<UniversalRendererData>(); rd.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(Urp + "Runtime/Data/PostProcessData.asset"); AssetDatabase.CreateAsset(rd, Gen + "TepokBulu_Renderer.asset"); ResourceReloader.ReloadAllNullIn(rd, Urp.TrimEnd('/')); }
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Gen + "TepokBulu_URP.asset"); if (!rp) { rp = UniversalRenderPipelineAsset.Create(rd); AssetDatabase.CreateAsset(rp, Gen + "TepokBulu_URP.asset"); }
            rp.supportsHDR = true; rp.msaaSampleCount = 4; rp.renderScale = 1f; rp.shadowDistance = 32f; rp.shadowCascadeCount = 1; Field(rp, "m_MainLightShadowsSupported", true); Field(rp, "m_SoftShadowsSupported", true); FieldInt(rp, "m_MainLightShadowmapResolution", 2048); EditorUtility.SetDirty(rp); EditorUtility.SetDirty(rd);
            GraphicsSettings.defaultRenderPipeline = rp; int level = QualitySettings.GetQualityLevel(); for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = rp; QualitySettings.skinWeights = SkinWeights.FourBones; QualitySettings.vSyncCount = 0; } QualitySettings.SetQualityLevel(level, false);
        }
        static void Field(Object o, string name, bool v) { var s = new SerializedObject(o); var p = s.FindProperty(name); if (p == null) { Debug.LogWarning("Setelan URP tidak ditemukan: " + name); return; } p.boolValue = v; s.ApplyModifiedPropertiesWithoutUndo(); }
        static void FieldInt(Object o, string name, int v) { var s = new SerializedObject(o); var p = s.FindProperty(name); if (p == null) { Debug.LogWarning("Setelan URP tidak ditemukan: " + name); return; } p.intValue = v; s.ApplyModifiedPropertiesWithoutUndo(); }
        static void Player()
        {
            PlayerSettings.productName = "Tepok Bulu"; if (string.IsNullOrEmpty(PlayerSettings.companyName) || PlayerSettings.companyName == "DefaultCompany") PlayerSettings.companyName = "Tepok Bulu Studio"; PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation; PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false; PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
#if UNITY_2021_2_OR_NEWER
            var android = UnityEditor.Build.NamedBuildTarget.Android;
#else
            var android = BuildTargetGroup.Android;
#endif
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP); PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; if (!PlayerSettings.GetApplicationIdentifier(android).EndsWith("tepokbulu")) PlayerSettings.SetApplicationIdentifier(android, "com.tepokbulu.game");
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset"); if (ps.Length == 0) return; var so = new SerializedObject(ps[0]); var input = so.FindProperty("activeInputHandler"); if (input != null && input.intValue == 1) { input.intValue = 0; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.DisplayDialog("Tepok Bulu", "Setelan input sudah diubah. Tutup lalu buka lagi Unity satu kali sebelum menekan Play.", "Oke"); }
        }

        // ------------------------------------------------------------ materials
        static Material Mat(string name, Color c, float smooth, float metal = 0, string tex = null, string normal = null, float bump = 1, Vector2? tile = null, bool unlit = false)
        {
            var m = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); if (!unlit) { m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); } if (tex != null) m.SetTexture("_BaseMap", Load<Texture2D>(Art + tex)); if (tile.HasValue) { m.SetTextureScale("_BaseMap", tile.Value); }
            if (normal != null) { m.SetTexture("_BumpMap", Load<Texture2D>(Art + normal)); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); } return Store(m, Gen + "Materials/" + name + ".mat");
        }
        static void Emit(Material m, Color c) { m.SetColor("_EmissionColor", c); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; EditorUtility.SetDirty(m); }
        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        static Dictionary<string, Material> Materials()
        {
            var d = new Dictionary<string, Material>
            {
                ["Court"] = Mat("Court", Color.white, .42f, 0, "Arena/T_Court_Albedo.jpg"), ["Apron"] = Mat("Apron", Hex("#6d0d17"), .25f, 0, null, "Arena/T_Mat_Normal.png", .5f), ["Floor"] = Mat("Floor", Color.white, .6f, 0, "Arena/T_Wood_Albedo.jpg"), ["Net"] = Mat("Net", Color.white, .1f, 0, "Arena/T_Net_Albedo.png"), ["NetTape"] = Mat("WhiteCloth", Hex("#f4f4f1"), .15f), ["NetPosts"] = Mat("RedMetal", Hex("#b0121c"), .68f, .35f),
                ["LedFrame"] = Mat("DarkPlastic", Hex("#1a1517"), .45f), ["Led_"] = Mat("Led", new Color(.95f, .92f, .9f), 0, 0, "Arena/T_Led_Albedo.png", null, 1, null, true), ["Stands"] = Mat("Seats", Hex("#3a0f15"), .25f), ["Truss"] = Mat("Steel", Hex("#2b2628"), .4f, .5f), ["Lamps"] = Mat("Lamps", Color.white, 0), ["BannerRed"] = Mat("RedCloth", Hex("#b0121c"), .1f), ["BannerWhite"] = Mat("WhiteBanner", Hex("#dcd9d2"), .1f), ["UmpireChair"] = Mat("ChairSteel", Hex("#cfcdc8"), .6f, .6f), ["Crowd"] = Mat("Crowd", new Color(.55f, .55f, .55f), .08f, 0, "Arena/T_Crowd_Palette.png"),
                ["RacketFrame"] = Mat("RacketFrame", Hex("#c8101f"), .78f, .5f), ["RacketGrip"] = Mat("RacketGrip", Hex("#efefec"), .12f), ["RacketStrings"] = Mat("RacketStrings", Hex("#f6f6f2"), .5f), ["ShuttleCork"] = Mat("ShuttleCork", Hex("#f5f2ea"), .35f), ["ShuttleFeather"] = Mat("ShuttleFeather", Color.white, .3f), ["Marker"] = Mat("Marker", Color.white, 0, 0, null, null, 1, null, true), ["Trail"] = Mat("Trail", new Color(1, 1, 1, .5f), 0, 0, null, null, 1, null, true)
            };
            d["StandWalls"] = d["LedFrame"]; d["OfficialSeats"] = d["BannerRed"]; Emit(d["Lamps"], new Color(5f, 4.9f, 4.6f)); Emit(d["ShuttleFeather"], new Color(.3f, .3f, .3f));
            var net = d["Net"]; net.SetFloat("_AlphaClip", 1); net.SetFloat("_Cutoff", .4f); net.SetFloat("_Cull", 0); net.EnableKeyword("_ALPHATEST_ON"); net.SetFloat("_AlphaToMask", 1); net.renderQueue = (int)RenderQueue.AlphaTest; EditorUtility.SetDirty(net);
            var tr = d["Trail"]; tr.SetFloat("_Surface", 1); tr.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); tr.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); tr.SetFloat("_ZWrite", 0); tr.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); tr.SetOverrideTag("RenderType", "Transparent"); tr.renderQueue = (int)RenderQueue.Transparent; EditorUtility.SetDirty(tr); return d;
        }
        static Material Skin(string key, bool female)
        {
            string s = female ? "f" : "m"; var m = Mat("Athlete_" + key, Color.white, 1, 0, "Athletes/T_" + key + "_Albedo.jpg", "Athletes/T_" + s + "_Normal.png"); var mask = Load<Texture2D>(Art + "Athletes/T_" + s + "_Mask.png");
            m.SetTexture("_MetallicGlossMap", mask); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetTexture("_OcclusionMap", mask); m.EnableKeyword("_OCCLUSIONMAP"); m.SetFloat("_OcclusionStrength", .8f); EditorUtility.SetDirty(m); return m;
        }

        // ------------------------------------------------------------ athletes (all fictional)
        static List<AthleteDefinition> Athletes(Dictionary<string, Material> m, out AthleteDefinition umpire, out AthleteDefinition judge)
        {
            var male = Load<GameObject>(Art + "Athletes/AthleteMale.fbx"); var female = Load<GameObject>(Art + "Athletes/AthleteFemale.fbx");
            AthleteDefinition A(string name, string country, string style, bool f, bool rival, float h, int a, int b, int c, int s, string accent, string racket) { var key = name.Replace(" ", "").Replace("-", ""); var d = ScriptableObject.CreateInstance<AthleteDefinition>(); d.displayName = name; d.country = country; d.style = style; d.female = f; d.rival = rival; d.height = h; d.speed = a; d.power = b; d.control = c; d.stamina = s; d.accent = Hex(accent); d.racketColor = Hex(racket); d.model = f ? female : male; d.material = Skin(key, f); return Store(d, Gen + "Athletes/" + key + ".asset"); }
            umpire = A("Wasit", "", "", false, true, 1.76f, 50, 50, 50, 50, "#1e2a44", "#ffffff"); judge = A("Hakim Garis", "", "", false, true, 1.74f, 50, 50, 50, 50, "#c8101f", "#ffffff");
            return new List<AthleteDefinition>
            {
                A("Raka Wibisana", "INA", "Penyerang", false, false, 1.80f, 84, 92, 78, 80, "#c8101f", "#c8101f"), A("Bima Prasetya", "INA", "Pelari", false, false, 1.74f, 94, 76, 84, 88, "#c8101f", "#f2c230"), A("Damar Siregar", "INA", "Pengatur", false, false, 1.85f, 76, 88, 92, 78, "#17110f", "#ffffff"),
                A("Ayu Larasati", "INA", "Penyerang", true, false, 1.70f, 86, 88, 82, 80, "#c8101f", "#c8101f"), A("Sinta Maharani", "INA", "Pelari", true, false, 1.65f, 95, 74, 86, 90, "#c8101f", "#f2c230"), A("Kirana Dewanti", "INA", "Pengatur", true, false, 1.74f, 78, 84, 94, 79, "#17110f", "#ffffff"),
                A("Ren Hayasaka", "JPN", "", false, true, 1.73f, 90, 76, 84, 88, "#1b3f8f", "#3d7de0"), A("Mikkel Sandholt", "DEN", "", false, true, 1.90f, 80, 95, 84, 80, "#e4672a", "#e4672a"), A("Zhao Yunfei", "CHN", "", false, true, 1.83f, 92, 92, 92, 90, "#e8b81f", "#e8b81f"),
                A("Mio Tachibana", "JPN", "", true, true, 1.64f, 92, 74, 86, 90, "#1b3f8f", "#3d7de0"), A("Freja Lindholm", "DEN", "", true, true, 1.77f, 82, 92, 84, 80, "#e4672a", "#e4672a"), A("Han Seo-ah", "KOR", "", true, true, 1.70f, 93, 90, 93, 91, "#2b8fb8", "#2b8fb8")
            };
        }

        // ------------------------------------------------------------ scene
        static Light Sun(string n, Vector3 from, Color c, float power, bool shadows) { var l = new GameObject(n).AddComponent<Light>(); l.type = LightType.Directional; l.color = c; l.intensity = power; l.shadows = shadows ? LightShadows.Soft : LightShadows.None; l.shadowStrength = .85f; l.shadowBias = .02f; l.shadowNormalBias = .25f; l.transform.rotation = Quaternion.LookRotation(-from); return l; }
        static void Scene(Dictionary<string, Material> m, List<AthleteDefinition> athletes, AthleteDefinition umpire, AthleteDefinition judge)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var arena = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Art + "Arena/Arena.fbx")); arena.name = "Arena"; arena.transform.rotation = Quaternion.Euler(0, 180, 0);
            foreach (var r in arena.GetComponentsInChildren<Renderer>())
            {
                string best = null; foreach (var k in m.Keys) if (r.name.StartsWith(k) && (best == null || k.Length > best.Length)) best = k; if (best == null) Debug.LogWarning("Belum ada material untuk " + r.name); else r.sharedMaterial = m[best];
                bool near = r.name.StartsWith("Net") || r.name.StartsWith("Umpire") || r.name.StartsWith("Official"); r.shadowCastingMode = near && r.name != "Net" ? ShadowCastingMode.On : ShadowCastingMode.Off; if (!r.name.StartsWith("Crowd") && r.name != "Net" && r.name != "NetTape") GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
            }
            var life = arena.AddComponent<ArenaLife>();
            Sun("Key light", new Vector3(-5, 14, -5), Hex("#fff7ec"), 1.55f, true); Sun("Rim light", new Vector3(7, 9, 11), Hex("#cfe0ff"), .6f, false); Sun("Front fill", new Vector3(6, 7, -12), Hex("#ffd9c9"), .5f, false);
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(.34f, .33f, .33f); RenderSettings.ambientEquatorColor = new Color(.19f, .15f, .15f); RenderSettings.ambientGroundColor = new Color(.06f, .13f, .1f); RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = Hex("#150d10"); RenderSettings.fogStartDistance = 24; RenderSettings.fogEndDistance = 62; RenderSettings.skybox = null;
            var cube = Store(HallReflection(), Gen + "HallReflection.asset"); RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
#if UNITY_2022_1_OR_NEWER
            RenderSettings.customReflectionTexture = cube;
#else
            RenderSettings.customReflection = cube;
#endif
            RenderSettings.reflectionIntensity = .8f;
            var cg = new GameObject("Broadcast camera") { tag = "MainCamera" }; var cam = cg.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex("#0d0a0c"); cam.nearClipPlane = .1f; cam.farClipPlane = 90; cg.AddComponent<AudioListener>(); var extra = cg.AddComponent<UniversalAdditionalCameraData>(); extra.renderPostProcessing = true; var view = cg.AddComponent<BroadcastCamera>(); cg.transform.position = view.playPosition; cg.transform.LookAt(view.playTarget);
            var vol = new GameObject("Post processing").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = Grade();
            var hud = new GameObject("HUD").AddComponent<Hud>(); hud.titleFont = Load<Font>(Art + "Fonts/SofiaSansExtraCondensed-ExtraBold.ttf"); hud.bodyFont = Load<Font>(Art + "Fonts/SofiaSans-SemiBold.ttf"); hud.circle = Load<Sprite>(Art + "Fonts/UI_Circle.png");
            var g = new GameObject("Match"); var sound = g.AddComponent<SoundBank>(); var q = g.AddComponent<QualityTuner>(); q.arena = life; var d = g.AddComponent<MatchDirector>(); d.view = view; d.hud = hud; d.sound = sound; d.arena = life; d.athletes = athletes; d.umpire = umpire; d.lineJudge = judge; d.racketPrefab = Load<GameObject>(Art + "Props/Racket.fbx"); d.shuttlePrefab = Load<GameObject>(Art + "Props/Shuttle.fbx"); d.racketFrame = m["RacketFrame"]; d.racketGrip = m["RacketGrip"]; d.racketStrings = m["RacketStrings"]; d.shuttleCork = m["ShuttleCork"]; d.shuttleFeather = m["ShuttleFeather"]; d.trailMaterial = m["Trail"]; d.markerMaterial = m["Marker"];
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene, ScenePath); EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
        static VolumeProfile Grade()
        {
            string path = Gen + "BroadcastLook.asset"; var old = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path); if (old) return old; var p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path);
            T Add<T>() where T : VolumeComponent { var c = p.Add<T>(true); c.name = typeof(T).Name; c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(c, p); return c; }
            Add<Tonemapping>().mode.Override(TonemappingMode.ACES); var b = Add<Bloom>(); b.threshold.Override(1.1f); b.intensity.Override(.35f); b.scatter.Override(.6f); var c2 = Add<ColorAdjustments>(); c2.postExposure.Override(.25f); c2.contrast.Override(6f); c2.saturation.Override(6f); var v = Add<Vignette>(); v.intensity.Override(.22f); v.smoothness.Override(.5f); EditorUtility.SetDirty(p); return p;
        }
        /// <summary>Dark hall with rows of bright ceiling lamps, for reflections on skin, rackets and the floor.</summary>
        static Cubemap HallReflection()
        {
            const int n = 128; var c = new Cubemap(n, TextureFormat.RGBAHalf, true); for (int f = 0; f < 6; f++)
            {
                var px = new Color[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n * 2 - 1, v = 1 - (y + .5f) / n * 2; Vector3 d = f == 0 ? new Vector3(1, v, -u) : f == 1 ? new Vector3(-1, v, u) : f == 2 ? new Vector3(u, 1, -v) : f == 3 ? new Vector3(u, -1, v) : f == 4 ? new Vector3(u, v, 1) : new Vector3(-u, v, -1); d.Normalize(); Color k = Color.Lerp(new Color(.035f, .025f, .028f), new Color(.1f, .06f, .065f), 1 - Mathf.Abs(d.y)); if (d.y < -.15f) k = new Color(.02f, .1f, .07f);
                    if (d.y > .2f) { float hx = d.x / d.y * 9, hz = d.z / d.y * 9; if (Mathf.Abs(Mathf.Abs(hx) - 7) < 1.3f && Mathf.Repeat(hz + 2, 5) < 1.8f && Mathf.Abs(hz) < 16) k = new Color(7, 6.9f, 6.6f); } px[y * n + x] = k;
                } c.SetPixels(px, (CubemapFace)f);
            } c.Apply(true); return c;
        }

        // ------------------------------------------------------------ build
        [MenuItem("Tepok Bulu/Buat APK untuk dicoba")]
        static void BuildApk()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android && !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android)) { EditorUtility.DisplayDialog("Tepok Bulu", "Modul Android belum terpasang. Tambahkan lewat Unity Hub, di Installs, lalu Add modules.", "Oke"); return; }
            Directory.CreateDirectory("Builds"); EditorUserBuildSettings.buildAppBundle = false; var r = BuildPipeline.BuildPlayer(new[] { ScenePath }, "Builds/TepokBulu.apk", BuildTarget.Android, BuildOptions.Development); if (r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorUtility.RevealInFinder("Builds/TepokBulu.apk");
        }
    }
}
