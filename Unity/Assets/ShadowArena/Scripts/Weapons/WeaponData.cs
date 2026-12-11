using System.Collections.Generic;
using UnityEngine;

namespace ShadowArena
{
    public class WeaponData
    {
        public const int ModeSemi = 0;
        public const int ModeAuto = 1;
        public const int ModeBurst = 2;
        public const int ModeBolt = 3;
        public static readonly string[] ModeLabels = new string[] { "SEMI", "AUTO", "BURST", "BOLT" };

        public string Id = "";
        public string DisplayName = "";
        public string Style = "";
        public string Category = "ar";
        public string Slot = "primary";
        public float Damage = 20f;
        public float HeadshotMultiplier = 2f;
        public float Rpm = 600f;
        public int MagazineSize = 30;
        public float ReloadTime = 2f;
        public float FalloffStart = 30f;
        public float FalloffEnd = 80f;
        public float MinimumDamageMultiplier = 0.7f;
        public float MaxRange = 300f;
        public List<int> FireModes = new List<int>();
        public int Pellets = 1;
        public float HipSpread = 2f;
        public float AimSpread = 0.3f;
        public float Bloom = 0.1f;
        public float MoveSpread = 1f;
        public List<Vector2> RecoilPattern = new List<Vector2>();
        public float RecoilRandom = 0.1f;
        public float RecoilRecovery = 0.6f;
        public float AimFov = 55f;
        public float AimTime = 0.2f;
        public bool Projectile;
        public float BulletSpeed = 800f;
        public float DropScale = 1f;
        public float MoveMultiplier = 1f;
        public string Sound = "shot_rifle";
        public bool Suppressed;
        public List<string> AttachSlots = new List<string>();
        public Dictionary<string, object> Attachments = new Dictionary<string, object>();
        public string Model = "";
        public float ModelLength = 0.8f;
        public Color ModelColor = new Color(0.2f, 0.2f, 0.2f);

        static int ModeFromName(string name)
        {
            if (name == "semi")
            {
                return ModeSemi;
            }
            if (name == "burst")
            {
                return ModeBurst;
            }
            if (name == "bolt")
            {
                return ModeBolt;
            }
            return ModeAuto;
        }

        public static WeaponData FromRow(Dictionary<string, object> row)
        {
            WeaponData weapon = new WeaponData();
            weapon.Id = Json.Str(row["id"]);
            weapon.DisplayName = Json.Str(row["name"]);
            weapon.Style = Json.Str(Json.Get(row, "style"));
            weapon.Category = Json.Str(row["category"]);
            weapon.Slot = Json.Str(row["slot"]);
            weapon.Damage = Json.Float(row["damage"]);
            weapon.HeadshotMultiplier = Json.Float(row["headshot_mult"]);
            weapon.Rpm = Json.Float(row["rpm"]);
            weapon.MagazineSize = Json.Int(row["mag"]);
            weapon.ReloadTime = Json.Float(row["reload"]);
            weapon.FalloffStart = Json.Float(row["falloff_start"]);
            weapon.FalloffEnd = Json.Float(row["falloff_end"]);
            weapon.MinimumDamageMultiplier = Json.Float(row["min_damage_mult"]);
            weapon.MaxRange = Json.Float(row["max_range"]);
            foreach (object mode in Json.List(row["modes"]))
            {
                weapon.FireModes.Add(ModeFromName(Json.Str(mode)));
            }
            if (weapon.FireModes.Count == 0)
            {
                weapon.FireModes.Add(ModeAuto);
            }
            weapon.Pellets = Json.Int(row["pellets"]);
            weapon.HipSpread = Json.Float(row["hip_spread"]);
            weapon.AimSpread = Json.Float(row["ads_spread"]);
            weapon.Bloom = Json.Float(row["bloom"]);
            weapon.MoveSpread = Json.Float(row["move_spread"]);
            foreach (object pair in Json.List(row["recoil"]))
            {
                List<object> values = Json.List(pair);
                weapon.RecoilPattern.Add(new Vector2(Json.Float(values[0]), Json.Float(values[1])));
            }
            weapon.RecoilRandom = Json.Float(row["recoil_random"]);
            weapon.RecoilRecovery = Json.Float(row["recoil_recovery"]);
            weapon.AimFov = Json.Float(row["ads_fov"]);
            weapon.AimTime = Json.Float(row["ads_time"]);
            weapon.Projectile = Json.Bool(row["projectile"], false);
            weapon.BulletSpeed = Json.Float(row["bullet_speed"]);
            weapon.DropScale = Json.Float(row["drop"]);
            weapon.MoveMultiplier = Json.Float(row["move_mult"]);
            weapon.Sound = Json.Str(row["sound"]);
            foreach (object slotName in Json.List(row["attach"]))
            {
                weapon.AttachSlots.Add(Json.Str(slotName));
            }
            weapon.Model = Json.Str(Json.Get(row, "model"));
            weapon.ModelLength = Json.Float(row["length"]);
            List<object> color = Json.List(row["color"]);
            if (color.Count >= 3)
            {
                weapon.ModelColor = new Color(Json.Float(color[0]), Json.Float(color[1]), Json.Float(color[2]));
            }
            return weapon;
        }

        public void ApplyAttachment(Dictionary<string, object> attachment)
        {
            Attachments[Json.Str(attachment["slot"])] = Json.Str(attachment["id"]);
            Dictionary<string, object> mods = Json.Dict(attachment["mods"]);
            if (mods.ContainsKey("ads_fov"))
            {
                AimFov = Json.Float(mods["ads_fov"]);
            }
            AimTime *= Json.Float(Json.Get(mods, "ads_time_mult"), 1f);
            AimSpread *= Json.Float(Json.Get(mods, "ads_spread_mult"), 1f);
            float spreadMultiplier = Json.Float(Json.Get(mods, "spread_mult"), 1f);
            HipSpread *= spreadMultiplier;
            AimSpread *= spreadMultiplier;
            float verticalMultiplier = Json.Float(Json.Get(mods, "recoil_v_mult"), 1f);
            float horizontalMultiplier = Json.Float(Json.Get(mods, "recoil_h_mult"), 1f);
            for (int i = 0; i < RecoilPattern.Count; i++)
            {
                RecoilPattern[i] = new Vector2(RecoilPattern[i].x * verticalMultiplier, RecoilPattern[i].y * horizontalMultiplier);
            }
            RecoilRandom *= horizontalMultiplier;
            MagazineSize = Mathf.RoundToInt(MagazineSize * Json.Float(Json.Get(mods, "mag_mult"), 1f));
            ReloadTime *= Json.Float(Json.Get(mods, "reload_mult"), 1f);
            if (Json.Bool(Json.Get(mods, "suppressed"), false))
            {
                Suppressed = true;
            }
        }

        public float ShotInterval()
        {
            return 60f / Rpm;
        }

        public float DamageAt(float distance)
        {
            if (distance <= FalloffStart)
            {
                return Damage;
            }
            float amount = Mathf.Clamp01((distance - FalloffStart) / Mathf.Max(FalloffEnd - FalloffStart, 0.01f));
            return Damage * Mathf.Lerp(1f, MinimumDamageMultiplier, amount);
        }

        public Vector2 RecoilAt(int shotIndex)
        {
            if (RecoilPattern.Count == 0)
            {
                return Vector2.zero;
            }
            return RecoilPattern[shotIndex % RecoilPattern.Count];
        }

        public bool UsesScopeOverlay()
        {
            return AimFov <= 24f;
        }

        public string AttachmentIn(string slot)
        {
            object value;
            if (Attachments.TryGetValue(slot, out value))
            {
                return Json.Str(value);
            }
            return "";
        }
    }
}
