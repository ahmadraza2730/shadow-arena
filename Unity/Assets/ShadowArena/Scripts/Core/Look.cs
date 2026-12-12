using System.Collections.Generic;
using UnityEngine;

namespace ShadowArena
{
    public static class Look
    {
        static readonly Dictionary<string, Material> loaded = new Dictionary<string, Material>();
        static readonly Dictionary<string, Material> made = new Dictionary<string, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCaches()
        {
            loaded.Clear();
            made.Clear();
        }

        public static Material Map(string name)
        {
            Material material;
            if (loaded.TryGetValue(name, out material) && material != null)
            {
                return material;
            }
            material = Resources.Load<Material>("Materials/" + name);
            if (material == null)
            {
                Debug.LogWarning("Missing material " + name + " - run Shadow Arena > Setup Project");
                material = Plain(new Color(0.6f, 0.6f, 0.6f), 0f, 0.3f);
            }
            loaded[name] = material;
            return material;
        }

        static Material Base(string name)
        {
            Material material = Resources.Load<Material>("Materials/" + name);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (name.StartsWith("fx_"))
                {
                    shader = Shader.Find("ShadowArena/UnlitAdditive");
                }
                if (shader == null)
                {
                    shader = Shader.Find("Universal Render Pipeline/Unlit");
                }
                material = new Material(shader);
            }
            return material;
        }

        static string Key(string kind, Color color, float a, float b)
        {
            return kind + ColorUtility.ToHtmlStringRGBA(color) + a.ToString("F2") + b.ToString("F2");
        }

        public static Material Plain(Color color, float metallic, float smoothness)
        {
            string key = Key("plain", color, metallic, smoothness);
            Material material;
            if (made.TryGetValue(key, out material) && material != null)
            {
                return material;
            }
            material = new Material(Base("plain"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            made[key] = material;
            return material;
        }

        public static Material Unlit(Color color)
        {
            return Tinted("fx_unlit", color);
        }

        public static Material Additive(Color color)
        {
            return Tinted("fx_additive", color);
        }

        public static Material Transparent(Color color)
        {
            return Tinted("fx_transparent", color);
        }

        static Material Tinted(string baseName, Color color)
        {
            string key = Key(baseName, color, 0f, 0f);
            Material material;
            if (made.TryGetValue(key, out material) && material != null)
            {
                return material;
            }
            material = new Material(Base(baseName));
            material.SetColor("_BaseColor", color);
            made[key] = material;
            return material;
        }

        public static Material Textured(string baseName, Color color, Texture texture)
        {
            Material material = new Material(Base(baseName));
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", texture);
            return material;
        }

        public static Texture2D SoftDot(int size, Color color, float power)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - size * 0.5f + 0.5f;
                    float dy = y - size * 0.5f + 0.5f;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy) / (size * 0.5f);
                    float alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), power);
                    texture.SetPixel(x, y, new Color(color.r, color.g, color.b, alpha * color.a));
                }
            }
            texture.Apply();
            return texture;
        }
    }
}
