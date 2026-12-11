using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowArena
{
    public class LoadoutPanel : MonoBehaviour
    {
        static readonly string[] SlotNames = new string[] { "scope", "grip", "muzzle", "magazine" };
        static readonly string[] SlotTitles = new string[] { "Scope", "Grip", "Muzzle", "Magazine" };

        string editingSlot = "primary";
        RectTransform weaponList;
        RectTransform detail;
        readonly Dictionary<string, Button> slotButtons = new Dictionary<string, Button>();
        bool rebuildQueued;

        public void Build(Transform area)
        {
            UiKit.Size(UiKit.Label(area, "LOADOUT", 24, UiKit.Accent), -1f, 32f, -1f);
            RectTransform tabs = UiKit.HBox(area, 8f);
            tabs.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            foreach (string slot in new string[] { "primary", "secondary" })
            {
                string captured = slot;
                Button tab = UiKit.Button(tabs, slot.ToUpperInvariant(), 15, delegate { SelectSlot(captured); });
                UiKit.Size(tab, -1f, 38f, 1f);
                slotButtons[slot] = tab;
            }
            RectTransform columns = UiKit.HBox(area, 14f);
            columns.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            weaponList = UiKit.VBox(columns, 6f, 0);
            UiKit.Size(weaponList, 240f, -1f, 0f);
            detail = UiKit.VBox(columns, 6f, 0);
            UiKit.Size(detail, -1f, -1f, 1f);
            Refresh();
        }

        void SelectSlot(string slot)
        {
            editingSlot = slot;
            Refresh();
        }

        void SelectWeapon(string id)
        {
            Game.Loadout[editingSlot] = id;
            Game.SaveSettings();
            Refresh();
        }

        void Refresh()
        {
            foreach (KeyValuePair<string, Button> pair in slotButtons)
            {
                Color color = UiKit.TextColor;
                if (pair.Key == editingSlot)
                {
                    color = UiKit.Accent;
                }
                UiKit.ButtonText(pair.Value).color = color;
            }
            UiKit.Clear(weaponList);
            string selected = Json.Str(Game.Loadout[editingSlot]);
            foreach (string id in WeaponDB.WeaponIds(editingSlot))
            {
                Dictionary<string, object> row = WeaponDB.Weapons()[id];
                string captured = id;
                Button entry = UiKit.Button(weaponList, Json.Str(row["name"]) + "\n<size=12>" + Json.Str(row["category"]).ToUpperInvariant() + "</size>", 15, delegate { SelectWeapon(captured); });
                UiKit.Size(entry, -1f, 52f, -1f);
                Text label = UiKit.ButtonText(entry);
                label.alignment = TextAnchor.MiddleLeft;
                if (id == selected)
                {
                    label.color = UiKit.Accent;
                }
            }
            BuildDetail(selected);
        }

        void BuildDetail(string id)
        {
            UiKit.Clear(detail);
            WeaponData data = WeaponDB.Build(id, Game.GetAttachments(id));
            UiKit.Size(UiKit.Label(detail, data.DisplayName, 22, UiKit.TextColor), -1f, 28f, -1f);
            List<string> modes = new List<string>();
            foreach (int mode in data.FireModes)
            {
                modes.Add(WeaponData.ModeLabels[mode]);
            }
            UiKit.Label(detail, data.Style + "  |  " + string.Join(" / ", modes.ToArray()), 13, UiKit.Dim);
            Stat("Damage", data.Damage * data.Pellets, 110f, ((int)(data.Damage * data.Pellets)).ToString());
            Stat("Fire rate", data.Rpm, 1100f, ((int)data.Rpm) + " rpm");
            Stat("Range", data.FalloffStart, 200f, ((int)data.FalloffStart) + " m");
            Stat("Accuracy", 1f / (0.3f + data.HipSpread), 1f / 1.8f, data.HipSpread.ToString("0.0") + " deg");
            Stat("Recoil control", 1f / (0.3f + data.RecoilAt(0).x), 1f / 0.62f, data.RecoilAt(0).x.ToString("0.00") + " deg");
            Stat("Mobility", data.MoveMultiplier - 0.8f, 0.25f, ((int)(data.MoveMultiplier * 100f)) + "%");
            UiKit.Label(detail, "Magazine " + data.MagazineSize + "   Reload " + data.ReloadTime.ToString("0.0") + " s   Headshot x" + data.HeadshotMultiplier.ToString("0.00") + "   Zoom FOV " + (int)data.AimFov, 13, UiKit.Dim);
            UiKit.Size(UiKit.Label(detail, "Attachments", 17, UiKit.TextColor), -1f, 26f, -1f);
            for (int s = 0; s < SlotNames.Length; s++)
            {
                string slot = SlotNames[s];
                List<Dictionary<string, object>> options = WeaponDB.AttachmentsFor(id, slot);
                if (options.Count == 0)
                {
                    continue;
                }
                string[] names = new string[options.Count + 1];
                names[0] = "None";
                int current = 0;
                string chosen = Json.Str(Json.Get(Game.GetAttachments(id), slot));
                for (int i = 0; i < options.Count; i++)
                {
                    names[i + 1] = Json.Str(options[i]["name"]) + "  -  " + Json.Str(options[i]["desc"]);
                    if (Json.Str(options[i]["id"]) == chosen)
                    {
                        current = i + 1;
                    }
                }
                string capturedId = id;
                string capturedSlot = slot;
                UiKit.Choice(UiKit.Row(detail, SlotTitles[s]), names, current, delegate (int index)
                {
                    string attachment = "";
                    if (index > 0)
                    {
                        attachment = Json.Str(options[index - 1]["id"]);
                    }
                    Game.SetAttachment(capturedId, capturedSlot, attachment);
                    Game.SaveSettings();
                    rebuildQueued = true;
                });
            }
        }

        void LateUpdate()
        {
            if (rebuildQueued)
            {
                rebuildQueued = false;
                BuildDetail(Json.Str(Game.Loadout[editingSlot]));
            }
        }

        void Stat(string title, float value, float best, string text)
        {
            RectTransform row = UiKit.HBox(detail, 10f);
            UiKit.Size(UiKit.Label(row, title, 14, UiKit.Dim), 130f, 22f, 0f);
            Image fill = UiKit.Bar(row, value / best, UiKit.Accent);
            UiKit.Size(fill.transform.parent.GetComponent<Image>(), -1f, 12f, 1f);
            Text label = UiKit.Label(row, text, 14, UiKit.TextColor);
            label.alignment = TextAnchor.MiddleRight;
            UiKit.Size(label, 90f, 22f, 0f);
        }
    }
}
