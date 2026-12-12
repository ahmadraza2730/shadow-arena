using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShadowArena
{
    public class QualityPreset
    {
        public string Name;
        public string UnityLevel;
        public float RenderScale;
        public int Msaa;
        public int Antialiasing;
        public bool Shadows;
        public float ShadowDistance;
        public int ShadowCascades;
        public bool SoftShadows;
        public bool Bloom;
        public bool AmbientOcclusion;
        public float Particles;
        public int Decals;
        public bool Casings;
        public bool Dust;
        public bool FlashLights;
        public bool ReflectionProbe;
        public int TextureLimit;
    }

    public static class Game
    {
        public const int LayerWorld = 0;
        public const int LayerIgnoreRaycast = 2;
        public const int LayerCharacter = 6;
        public const int MaskWorld = 1 << LayerWorld;
        public const int MaskCharacter = 1 << LayerCharacter;
        public const int MaskShots = MaskWorld | MaskCharacter;

        public static readonly string[] TeamNames = new string[] { "SHAHEEN", "MARKHOR" };
        public static readonly Color[] TeamColors = new Color[] { new Color(0.25f, 0.6f, 1f), new Color(1f, 0.42f, 0.25f) };
        public static readonly string[] QualityNames = new string[] { "Low", "Medium", "High", "Ultra" };
        public static readonly string[] DifficultyNames = new string[] { "Easy", "Normal", "Hard" };
        public static readonly string[] AimAssistNames = new string[] { "Off", "Low", "High" };
        public static readonly string[] TimeNames = new string[] { "Dusty Afternoon", "Golden Dusk", "Overcast Rain", "Random" };

        public static readonly QualityPreset[] Quality = new QualityPreset[]
        {
            new QualityPreset { Name = "Low", UnityLevel = "Mobile", RenderScale = 0.7f, Msaa = 1, Antialiasing = 0, Shadows = false, ShadowDistance = 30f, ShadowCascades = 1, SoftShadows = false, Bloom = false, AmbientOcclusion = false, Particles = 0.4f, Decals = 16, Casings = false, Dust = false, FlashLights = false, ReflectionProbe = false, TextureLimit = 1 },
            new QualityPreset { Name = "Medium", UnityLevel = "Mobile", RenderScale = 0.85f, Msaa = 1, Antialiasing = 1, Shadows = true, ShadowDistance = 55f, ShadowCascades = 2, SoftShadows = false, Bloom = true, AmbientOcclusion = false, Particles = 0.7f, Decals = 32, Casings = true, Dust = true, FlashLights = true, ReflectionProbe = true, TextureLimit = 0 },
            new QualityPreset { Name = "High", UnityLevel = "PC", RenderScale = 1f, Msaa = 2, Antialiasing = 2, Shadows = true, ShadowDistance = 90f, ShadowCascades = 3, SoftShadows = true, Bloom = true, AmbientOcclusion = true, Particles = 1f, Decals = 64, Casings = true, Dust = true, FlashLights = true, ReflectionProbe = true, TextureLimit = 0 },
            new QualityPreset { Name = "Ultra", UnityLevel = "PC", RenderScale = 1f, Msaa = 4, Antialiasing = 2, Shadows = true, ShadowDistance = 130f, ShadowCascades = 4, SoftShadows = true, Bloom = true, AmbientOcclusion = true, Particles = 1f, Decals = 96, Casings = true, Dust = true, FlashLights = true, ReflectionProbe = true, TextureLimit = 0 },
        };

        public static Dictionary<string, object> Settings = DefaultSettings();
        public static Dictionary<string, object> Loadout = DefaultLoadout();
        public static string MenuMessage = "";

        public static TdmMatch Match;
        public static BulletManager Bullets;
        public static Vfx Effects;
        public static Bootstrap Boot;

        public static event System.Action SettingsChanged;

        static UniversalRenderPipelineAsset runtimePipeline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Match = null;
            Bullets = null;
            Effects = null;
            Boot = null;
            SettingsChanged = null;
            runtimePipeline = null;
            MenuMessage = "";
        }

        static Dictionary<string, object> DefaultSettings()
        {
            Dictionary<string, object> settings = new Dictionary<string, object>();
            settings["quality"] = 1;
            settings["sensitivity"] = 1.0;
            settings["fov"] = 75.0;
            settings["volume"] = 0.8;
            settings["fullscreen"] = false;
            settings["vsync"] = true;
            settings["max_fps"] = 60;
            settings["show_fps"] = true;
            settings["difficulty"] = 1;
            settings["time_of_day"] = 0;
            settings["third_person"] = false;
            settings["aim_assist"] = 1;
            settings["music_volume"] = 0.5;
            settings["player_name"] = "";
            return settings;
        }

        static Dictionary<string, object> DefaultLoadout()
        {
            Dictionary<string, object> loadout = new Dictionary<string, object>();
            loadout["primary"] = "ar_kestrel";
            loadout["secondary"] = "pistol_wasp";
            loadout["attachments"] = new Dictionary<string, object>();
            return loadout;
        }

        public static float GetFloat(string key)
        {
            return Json.Float(Json.Get(Settings, key));
        }

        public static int GetInt(string key)
        {
            return Json.Int(Json.Get(Settings, key));
        }

        public static bool GetBool(string key)
        {
            return Json.Bool(Json.Get(Settings, key), false);
        }

        public static string GetString(string key)
        {
            return Json.Str(Json.Get(Settings, key));
        }

        public static QualityPreset CurrentQuality()
        {
            return Quality[Mathf.Clamp(GetInt("quality"), 0, Quality.Length - 1)];
        }

        public static bool IsWeb()
        {
            return Application.platform == RuntimePlatform.WebGLPlayer;
        }

        public static void LoadSettings()
        {
            Dictionary<string, object> saved = Json.Parse(PlayerPrefs.GetString("settings", "")) as Dictionary<string, object>;
            if (saved != null)
            {
                foreach (string key in new List<string>(Settings.Keys))
                {
                    if (saved.ContainsKey(key) && saved[key] != null)
                    {
                        Settings[key] = saved[key];
                    }
                }
            }
            else
            {
                AutoDetectQuality();
            }
            Dictionary<string, object> savedLoadout = Json.Parse(PlayerPrefs.GetString("loadout", "")) as Dictionary<string, object>;
            if (savedLoadout != null)
            {
                foreach (string key in new List<string>(Loadout.Keys))
                {
                    if (savedLoadout.ContainsKey(key) && savedLoadout[key] != null)
                    {
                        Loadout[key] = savedLoadout[key];
                    }
                }
            }
            if (!(Loadout["attachments"] is Dictionary<string, object>))
            {
                Loadout["attachments"] = new Dictionary<string, object>();
            }
            if (!WeaponDB.Weapons().ContainsKey(Json.Str(Loadout["primary"])))
            {
                Loadout["primary"] = "ar_kestrel";
            }
            if (!WeaponDB.Weapons().ContainsKey(Json.Str(Loadout["secondary"])))
            {
                Loadout["secondary"] = "pistol_wasp";
            }
        }

        static void AutoDetectQuality()
        {
            int memory = SystemInfo.graphicsMemorySize;
            int quality = 2;
            if (IsWeb())
            {
                quality = 0;
            }
            else if (memory < 1500)
            {
                quality = 0;
            }
            else if (memory < 3000)
            {
                quality = 1;
            }
            Settings["quality"] = quality;
        }

        public static void SaveSettings()
        {
            PlayerPrefs.SetString("settings", Json.Write(Settings));
            PlayerPrefs.SetString("loadout", Json.Write(Loadout));
            PlayerPrefs.Save();
        }

        public static void ApplySettings()
        {
            if (!IsWeb())
            {
                bool wantFullscreen = GetBool("fullscreen");
                if (Screen.fullScreen != wantFullscreen)
                {
                    if (wantFullscreen)
                    {
                        Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
                    }
                    else
                    {
                        Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
                    }
                }
            }
            if (GetBool("vsync"))
            {
                QualitySettings.vSyncCount = 1;
            }
            else
            {
                QualitySettings.vSyncCount = 0;
            }
            int maxFps = GetInt("max_fps");
            if (maxFps <= 0)
            {
                Application.targetFrameRate = -1;
            }
            else
            {
                Application.targetFrameRate = maxFps;
            }
            AudioListener.volume = Mathf.Clamp01(GetFloat("volume"));
            ApplyQuality();
            if (SettingsChanged != null)
            {
                SettingsChanged();
            }
        }

        public static void ApplyQuality()
        {
            QualityPreset preset = CurrentQuality();
            int level = -1;
            string[] names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i] == preset.UnityLevel)
                {
                    level = i;
                }
            }
            if (level < 0)
            {
                if (preset.UnityLevel == "PC")
                {
                    level = names.Length - 1;
                }
                else
                {
                    level = 0;
                }
            }
            if (QualitySettings.GetQualityLevel() != level)
            {
                QualitySettings.SetQualityLevel(level, true);
                runtimePipeline = null;
            }
            UniversalRenderPipelineAsset source = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (source == null)
            {
                source = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            }
            if (source != null)
            {
                if (runtimePipeline == null || QualitySettings.renderPipeline != runtimePipeline)
                {
                    runtimePipeline = Object.Instantiate(source);
                    runtimePipeline.name = source.name + " (Runtime)";
                    QualitySettings.renderPipeline = runtimePipeline;
                }
                runtimePipeline.renderScale = preset.RenderScale;
                runtimePipeline.msaaSampleCount = preset.Msaa;
                runtimePipeline.shadowDistance = preset.ShadowDistance;
                runtimePipeline.shadowCascadeCount = preset.ShadowCascades;
            }
            QualitySettings.shadows = UnityEngine.ShadowQuality.All;
            if (!preset.Shadows)
            {
                QualitySettings.shadows = UnityEngine.ShadowQuality.Disable;
            }
            QualitySettings.globalTextureMipmapLimit = preset.TextureLimit;
        }

        public static Dictionary<string, object> GetAttachments(string weaponId)
        {
            Dictionary<string, object> all = Loadout["attachments"] as Dictionary<string, object>;
            if (all == null)
            {
                all = new Dictionary<string, object>();
                Loadout["attachments"] = all;
            }
            Dictionary<string, object> slots = null;
            if (all.ContainsKey(weaponId))
            {
                slots = all[weaponId] as Dictionary<string, object>;
            }
            if (slots == null)
            {
                slots = new Dictionary<string, object>();
                all[weaponId] = slots;
            }
            return slots;
        }

        public static void SetAttachment(string weaponId, string slot, string attachmentId)
        {
            Dictionary<string, object> slots = GetAttachments(weaponId);
            if (string.IsNullOrEmpty(attachmentId))
            {
                slots.Remove(slot);
            }
            else
            {
                slots[slot] = attachmentId;
            }
        }

        public static WeaponData BuildLoadoutWeapon(string slot)
        {
            string id = Json.Str(Loadout[slot]);
            return WeaponDB.Build(id, GetAttachments(id));
        }

        public static void StartMatch()
        {
            Boot.StartMatch();
        }

        public static void GoToMenu()
        {
            if (Net.IsOnline())
            {
                Net.Instance.LeaveRoom("");
            }
            Boot.ShowMenu();
        }
    }
}
