using System.Collections.Generic;
using UnityEngine;

namespace ShadowArena
{
    public static class WeaponDB
    {
        static Dictionary<string, Dictionary<string, object>> weapons;
        static Dictionary<string, Dictionary<string, object>> attachments;
        static List<string> weaponOrder;

        static void Load()
        {
            if (weapons != null)
            {
                return;
            }
            weapons = new Dictionary<string, Dictionary<string, object>>();
            attachments = new Dictionary<string, Dictionary<string, object>>();
            weaponOrder = new List<string>();
            foreach (object row in ReadRows("Data/weapons"))
            {
                Dictionary<string, object> weapon = Json.Dict(row);
                string id = Json.Str(weapon["id"]);
                weapons[id] = weapon;
                weaponOrder.Add(id);
            }
            foreach (object row in ReadRows("Data/attachments"))
            {
                Dictionary<string, object> attachment = Json.Dict(row);
                attachments[Json.Str(attachment["id"])] = attachment;
            }
        }

        static List<object> ReadRows(string path)
        {
            TextAsset asset = Resources.Load<TextAsset>(path);
            if (asset == null)
            {
                Debug.LogError("WeaponDB: missing " + path);
                return new List<object>();
            }
            return Json.List(Json.Parse(asset.text));
        }

        public static Dictionary<string, Dictionary<string, object>> Weapons()
        {
            Load();
            return weapons;
        }

        public static Dictionary<string, Dictionary<string, object>> Attachments()
        {
            Load();
            return attachments;
        }

        public static List<string> WeaponIds(string slot)
        {
            Load();
            List<string> ids = new List<string>();
            foreach (string id in weaponOrder)
            {
                if (slot == "" || Json.Str(weapons[id]["slot"]) == slot)
                {
                    ids.Add(id);
                }
            }
            return ids;
        }

        public static List<Dictionary<string, object>> AttachmentsFor(string weaponId, string slot)
        {
            Load();
            List<Dictionary<string, object>> result = new List<Dictionary<string, object>>();
            if (!weapons.ContainsKey(weaponId))
            {
                return result;
            }
            Dictionary<string, object> weapon = weapons[weaponId];
            if (!ContainsText(Json.List(weapon["attach"]), slot))
            {
                return result;
            }
            string category = Json.Str(weapon["category"]);
            foreach (Dictionary<string, object> attachment in attachments.Values)
            {
                if (Json.Str(attachment["slot"]) == slot && ContainsText(Json.List(attachment["categories"]), category))
                {
                    result.Add(attachment);
                }
            }
            return result;
        }

        static bool ContainsText(List<object> list, string text)
        {
            foreach (object item in list)
            {
                if (Json.Str(item) == text)
                {
                    return true;
                }
            }
            return false;
        }

        public static WeaponData Build(string weaponId, Dictionary<string, object> chosen)
        {
            Load();
            if (!weapons.ContainsKey(weaponId))
            {
                weaponId = "ar_kestrel";
            }
            WeaponData data = WeaponData.FromRow(weapons[weaponId]);
            if (chosen == null)
            {
                return data;
            }
            foreach (KeyValuePair<string, object> pair in chosen)
            {
                string attachmentId = Json.Str(pair.Value);
                if (!attachments.ContainsKey(attachmentId))
                {
                    continue;
                }
                Dictionary<string, object> attachment = attachments[attachmentId];
                string attachmentSlot = Json.Str(attachment["slot"]);
                if (data.AttachSlots.Contains(attachmentSlot) && ContainsText(Json.List(attachment["categories"]), data.Category))
                {
                    data.ApplyAttachment(attachment);
                }
            }
            return data;
        }
    }
}
