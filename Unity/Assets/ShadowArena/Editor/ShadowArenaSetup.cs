using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ShadowArena.EditorTools
{
    [InitializeOnLoad]
    public static class ShadowArenaSetup
    {
        const string Root = "Assets/ShadowArena";
        const string MaterialFolder = Root + "/Resources/Materials";
        const string TextureFolder = Root + "/Resources/Textures";
        const string ScenePath = Root + "/Scenes/Main.unity";
        const string LatestMaterial = "soldier_body";
        const int SetupVersion = 3;

        class MaterialSpec
        {
            public string Name;
            public string Texture;
            public Color Color = Color.white;
            public float Metallic;
            public float NormalScale = 1f;
            public float Tiling = 1f;
            public float Smoothness = 1f;
            public bool NormalMap = true;
            public Color Emission = Color.black;
        }

        static ShadowArenaSetup()
        {
            EditorApplication.delayCall += AutoSetup;
        }

        static void AutoSetup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
            if (!File.Exists(ScenePath) || !File.Exists(MaterialFolder + "/" + LatestMaterial + ".mat") || EditorPrefs.GetInt("ShadowArenaSetupVersion", 0) < SetupVersion)
            {
                Setup();
            }
        }

        static List<MaterialSpec> Specs()
        {
            List<MaterialSpec> specs = new List<MaterialSpec>();
            specs.Add(new MaterialSpec { Name = "awning", Texture = "container", Color = new Color(0.55f, 0.5f, 0.45f), Metallic = 0.35f, NormalScale = 1.3f, Tiling = 0.4167f });
            specs.Add(new MaterialSpec { Name = "barrel_blue", Texture = "painted_metal", Color = new Color(0.15f, 0.36f, 0.66f), Metallic = 0.4f, Tiling = 0.6667f });
            specs.Add(new MaterialSpec { Name = "barrel_red", Texture = "painted_metal", Color = new Color(0.78f, 0.16f, 0.12f), Metallic = 0.4f, Tiling = 0.6667f });
            specs.Add(new MaterialSpec { Name = "brick", Texture = "brick", NormalScale = 1.2f, Tiling = 0.5f });
            specs.Add(new MaterialSpec { Name = "concrete", Texture = "concrete", Tiling = 0.3333f });
            specs.Add(new MaterialSpec { Name = "glass", Color = new Color(0.05f, 0.08f, 0.1f), Metallic = 0.6f, Smoothness = 0.92f, NormalMap = false });
            specs.Add(new MaterialSpec { Name = "ground", Texture = "ground", Color = new Color(0.7f, 0.65f, 0.56f), Tiling = 0.3f });
            specs.Add(new MaterialSpec { Name = "lamp", Color = new Color(1f, 0.9f, 0.7f), Smoothness = 0.5f, NormalMap = false, Emission = new Color(1f, 0.82f, 0.55f) * 3f });
            specs.Add(new MaterialSpec { Name = "metal_blue", Texture = "container", Color = new Color(0.2f, 0.42f, 0.7f), Metallic = 0.35f, NormalScale = 1.3f, Tiling = 0.4167f });
            specs.Add(new MaterialSpec { Name = "metal_green", Texture = "container", Color = new Color(0.26f, 0.5f, 0.34f), Metallic = 0.35f, NormalScale = 1.3f, Tiling = 0.4167f });
            specs.Add(new MaterialSpec { Name = "metal_red", Texture = "container", Color = new Color(0.72f, 0.2f, 0.15f), Metallic = 0.35f, NormalScale = 1.3f, Tiling = 0.4167f });
            specs.Add(new MaterialSpec { Name = "pipe", Texture = "painted_metal", Color = new Color(0.5f, 0.5f, 0.48f), Metallic = 0.6f, Tiling = 0.6667f });
            specs.Add(new MaterialSpec { Name = "plaster", Texture = "plaster", Color = new Color(0.98f, 0.9f, 0.7f), Tiling = 0.4f });
            specs.Add(new MaterialSpec { Name = "pole", Texture = "wood", Color = new Color(0.42f, 0.36f, 0.3f), Tiling = 0.8333f });
            specs.Add(new MaterialSpec { Name = "ramp", Texture = "tread_plate", Metallic = 0.6f, NormalScale = 1.2f, Tiling = 1f });
            specs.Add(new MaterialSpec { Name = "roof", Texture = "roof", Tiling = 0.3333f });
            specs.Add(new MaterialSpec { Name = "rubber", Color = new Color(0.06f, 0.06f, 0.065f), Smoothness = 0.1f, NormalMap = false });
            specs.Add(new MaterialSpec { Name = "truck_green", Texture = "painted_metal", Color = new Color(0.16f, 0.5f, 0.3f), Metallic = 0.4f, Tiling = 0.6667f });
            specs.Add(new MaterialSpec { Name = "wood", Texture = "wood", Tiling = 0.8333f });
            specs.Add(new MaterialSpec { Name = "camo", Texture = "camo", Color = new Color(0.85f, 0.85f, 0.8f), Tiling = 2f });
            foreach (string sign in new string[] { "sign_danger", "sign_godown", "sign_workshop", "truck_art" })
            {
                specs.Add(new MaterialSpec { Name = sign, Texture = sign, Metallic = 0.2f, Smoothness = 0.4f, NormalMap = false });
            }
            specs.Add(new MaterialSpec { Name = "plaster_pink", Texture = "plaster", Color = new Color(0.96f, 0.68f, 0.64f), Tiling = 0.4f });
            specs.Add(new MaterialSpec { Name = "plaster_blue", Texture = "plaster", Color = new Color(0.58f, 0.76f, 0.9f), Tiling = 0.4f });
            specs.Add(new MaterialSpec { Name = "plaster_green", Texture = "plaster", Color = new Color(0.7f, 0.88f, 0.68f), Tiling = 0.4f });
            specs.Add(new MaterialSpec { Name = "sandstone", Texture = "concrete", Color = new Color(0.86f, 0.46f, 0.32f), NormalScale = 1.1f, Tiling = 0.35f });
            specs.Add(new MaterialSpec { Name = "marble", Texture = "plaster", Color = new Color(1f, 0.99f, 0.96f), Tiling = 0.25f });
            specs.Add(new MaterialSpec { Name = "tank", Color = new Color(0.07f, 0.07f, 0.08f), Smoothness = 0.45f, NormalMap = false });
            specs.Add(new MaterialSpec { Name = "shutter", Texture = "container", Color = new Color(0.62f, 0.64f, 0.62f), Metallic = 0.5f, NormalScale = 1.4f, Tiling = 0.9f });
            specs.Add(new MaterialSpec { Name = "cloth_red", Color = new Color(0.72f, 0.1f, 0.08f), Smoothness = 0.12f, NormalMap = false });
            specs.Add(new MaterialSpec { Name = "cloth_green", Color = new Color(0.08f, 0.42f, 0.2f), Smoothness = 0.12f, NormalMap = false });
            specs.Add(new MaterialSpec { Name = "cloth_yellow", Color = new Color(0.9f, 0.68f, 0.08f), Smoothness = 0.12f, NormalMap = false });
            specs.Add(new MaterialSpec { Name = "cloth_blue", Color = new Color(0.1f, 0.28f, 0.68f), Smoothness = 0.12f, NormalMap = false });
            specs.Add(new MaterialSpec { Name = "rickshaw_green", Texture = "painted_metal", Color = new Color(0.1f, 0.55f, 0.25f), Metallic = 0.4f, Tiling = 0.6667f });
            specs.Add(new MaterialSpec { Name = "rickshaw_yellow", Texture = "painted_metal", Color = new Color(0.95f, 0.74f, 0.08f), Metallic = 0.4f, Tiling = 0.6667f });
            specs.Add(new MaterialSpec { Name = "fruit_orange", Color = new Color(0.95f, 0.48f, 0.05f), Smoothness = 0.55f, NormalMap = false });
            specs.Add(new MaterialSpec { Name = "fruit_green", Color = new Color(0.38f, 0.68f, 0.14f), Smoothness = 0.55f, NormalMap = false });
            foreach (string sign in new string[] { "sign_bazaar_0", "sign_bazaar_1", "sign_bazaar_2", "sign_bazaar_3", "sign_bazaar_4", "sign_bazaar_5", "sign_bazaar_mosque", "sign_bazaar_banner" })
            {
                specs.Add(new MaterialSpec { Name = sign, Texture = sign, Metallic = 0.1f, Smoothness = 0.35f, NormalMap = false });
            }
            specs.Add(new MaterialSpec { Name = "soldier_body", Texture = "Characters/soldier", NormalScale = 1f });
            specs.Add(new MaterialSpec { Name = "hair", Texture = "Characters/hair", Color = new Color(0.22f, 0.17f, 0.13f), Smoothness = 0.25f, NormalMap = false });
            specs.Add(new MaterialSpec { Name = "eyes", Texture = "Characters/eye", Smoothness = 0.85f, NormalMap = false });
            return specs;
        }

        [MenuItem("Shadow Arena/Setup Project")]
        public static void Setup()
        {
            EnsureFolder(Root + "/Resources");
            EnsureFolder(MaterialFolder);
            EnsureFolder(Root + "/Scenes");
            AssetDatabase.ImportAsset(TextureFolder, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceSynchronousImport);
            CreateMaterials();
            CreateScene();
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorPrefs.SetInt("ShadowArenaSetupVersion", SetupVersion);
            Debug.Log("Shadow Arena: project set up. Press Play, or use Shadow Arena > Build.");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static Shader Lit()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("Shadow Arena needs the Universal Render Pipeline (create the project from the Universal 3D template).");
                shader = Shader.Find("Standard");
            }
            return shader;
        }

        static void Save(Material material, string name)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.shader = material.shader;
                existing.CopyPropertiesFromMaterial(material);
                existing.shaderKeywords = material.shaderKeywords;
                EditorUtility.SetDirty(existing);
                return;
            }
            AssetDatabase.CreateAsset(material, path);
        }

        static void CreateMaterials()
        {
            foreach (MaterialSpec spec in Specs())
            {
                Material material = new Material(Lit());
                material.SetColor("_BaseColor", spec.Color);
                material.SetFloat("_Metallic", spec.Metallic);
                material.SetFloat("_Smoothness", spec.Smoothness);
                material.SetFloat("_WorkflowMode", 1f);
                if (!string.IsNullOrEmpty(spec.Texture))
                {
                    Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/" + AlbedoName(spec.Texture) + ".png");
                    material.SetTexture("_BaseMap", albedo);
                    material.SetTextureScale("_BaseMap", new Vector2(spec.Tiling, spec.Tiling));
                    if (spec.NormalMap)
                    {
                        material.SetFloat("_SmoothnessTextureChannel", 1f);
                        material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/" + spec.Texture + "_normal.png");
                        if (normal != null)
                        {
                            material.SetTexture("_BumpMap", normal);
                            material.SetFloat("_BumpScale", spec.NormalScale);
                            material.EnableKeyword("_NORMALMAP");
                        }
                    }
                }
                if (spec.Emission.maxColorComponent > 0f)
                {
                    material.SetColor("_EmissionColor", spec.Emission);
                    material.EnableKeyword("_EMISSION");
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
                }
                material.enableInstancing = true;
                Save(material, spec.Name);
            }
            Material plain = new Material(Lit());
            plain.SetColor("_BaseColor", Color.white);
            plain.SetFloat("_Smoothness", 0.4f);
            plain.enableInstancing = true;
            Save(plain, "plain");
            Save(UnlitMaterial("ShadowArena/UnlitOpaque"), "fx_unlit");
            Save(UnlitMaterial("ShadowArena/UnlitAdditive"), "fx_additive");
            Save(UnlitMaterial("ShadowArena/UnlitTransparent"), "fx_transparent");
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                Material sky = new Material(skyShader);
                sky.SetFloat("_SunDisk", 2f);
                sky.EnableKeyword("_SUNDISK_HIGH_QUALITY");
                Save(sky, "sky");
            }
        }

        static string AlbedoName(string texture)
        {
            if (texture.StartsWith("sign_") || texture == "truck_art")
            {
                return texture;
            }
            return texture + "_albedo";
        }

        static Material UnlitMaterial(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }
            Material material = new Material(shader);
            material.SetColor("_BaseColor", Color.white);
            return material;
        }

        static void CreateScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject boot = new GameObject("Boot");
            boot.AddComponent<Bootstrap>();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.003f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            Material sky = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/sky.mat");
            if (sky != null)
            {
                RenderSettings.skybox = sky;
            }
            Lightmapping.bakedGI = false;
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new EditorBuildSettingsScene[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.productName = "Shadow Arena";
            PlayerSettings.companyName = "Ahmad";
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
        }

        static string BuildFolder(string name)
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/" + name));
        }

        [MenuItem("Shadow Arena/Build Windows (.exe)")]
        public static void BuildWindows()
        {
            Build(BuildTarget.StandaloneWindows64, Path.Combine(BuildFolder("Windows"), "ShadowArena.exe"));
        }

        [MenuItem("Shadow Arena/Build Web (WebGL)")]
        public static void BuildWeb()
        {
            Build(BuildTarget.WebGL, BuildFolder("Web"));
        }

        static void Build(BuildTarget target, string location)
        {
            if (!File.Exists(ScenePath))
            {
                Setup();
            }
            BuildPlayerOptions options = new BuildPlayerOptions();
            options.scenes = new string[] { ScenePath };
            options.locationPathName = location;
            options.target = target;
            options.options = BuildOptions.None;
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log("Shadow Arena: build finished at " + location + " (" + (report.summary.totalSize / (1024 * 1024)) + " MB)");
                EditorUtility.RevealInFinder(location);
            }
            else
            {
                Debug.LogError("Shadow Arena: build failed (" + report.summary.result + ") - see the Console for errors.");
            }
        }
    }
}
