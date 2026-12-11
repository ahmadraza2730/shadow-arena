using UnityEngine;

namespace ShadowArena
{
    public static class SettingsPanel
    {
        static readonly int[] FpsValues = new int[] { 30, 60, 120, 144, 0 };
        static readonly string[] FpsNames = new string[] { "30", "60", "120", "144", "Unlimited" };
        static readonly string[] OffOn = new string[] { "Off", "On" };

        public static void Build(Transform area)
        {
            UiKit.Size(UiKit.Label(area, "SETTINGS", 24, UiKit.Accent), -1f, 32f, -1f);
            Section(area, "Graphics");
            Choice(area, "Quality preset", Game.QualityNames, "quality");
            int fpsIndex = 1;
            for (int i = 0; i < FpsValues.Length; i++)
            {
                if (FpsValues[i] == Game.GetInt("max_fps"))
                {
                    fpsIndex = i;
                }
            }
            UiKit.Choice(UiKit.Row(area, "Max FPS"), FpsNames, fpsIndex, delegate (int index) { Changed("max_fps", FpsValues[index]); });
            if (!Game.IsWeb())
            {
                Toggle(area, "Fullscreen", "fullscreen");
            }
            Toggle(area, "VSync", "vsync");
            Toggle(area, "Show FPS", "show_fps");
            Choice(area, "Time of day", Game.TimeNames, "time_of_day");
            Section(area, "Gameplay");
            Choice(area, "Bot difficulty", Game.DifficultyNames, "difficulty");
            Slider(area, "Mouse sensitivity", "sensitivity", 0.2f, 3f);
            Slider(area, "Field of view", "fov", 60f, 100f);
            Toggle(area, "Start in third person", "third_person");
            Choice(area, "Aim assist", Game.AimAssistNames, "aim_assist");
            Section(area, "Audio");
            Slider(area, "Master volume", "volume", 0f, 1f);
            Slider(area, "Music volume", "music_volume", 0f, 1f);
            UiKit.Label(area, "Quality and time of day apply to the next match. Low is best for laptops and the browser.", 13, UiKit.Dim);
        }

        static void Section(Transform area, string title)
        {
            UiKit.Size(UiKit.Label(area, title, 17, UiKit.TextColor), -1f, 26f, -1f);
        }

        static void Changed(string key, object value)
        {
            Game.Settings[key] = value;
            Game.ApplySettings();
            Game.SaveSettings();
        }

        static void Choice(Transform area, string title, string[] names, string key)
        {
            UiKit.Choice(UiKit.Row(area, title), names, Game.GetInt(key), delegate (int index) { Changed(key, index); });
        }

        static void Toggle(Transform area, string title, string key)
        {
            int current = 0;
            if (Game.GetBool(key))
            {
                current = 1;
            }
            UiKit.Choice(UiKit.Row(area, title), OffOn, current, delegate (int index) { Changed(key, index == 1); });
        }

        static void Slider(Transform area, string title, string key, float low, float high)
        {
            UiKit.SliderControl(UiKit.Row(area, title), low, high, Game.GetFloat(key), delegate (float value) { Changed(key, (double)value); });
        }
    }
}
