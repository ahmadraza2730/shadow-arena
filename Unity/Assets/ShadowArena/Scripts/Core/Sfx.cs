using System.Collections.Generic;
using UnityEngine;

namespace ShadowArena
{
    public class Sfx : MonoBehaviour
    {
        public static Sfx Instance;

        const int MixRate = 22050;
        const int Pool3D = 24;
        const int Pool2D = 8;

        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly List<AudioClip> steps = new List<AudioClip>();
        readonly List<AudioSource> sources3D = new List<AudioSource>();
        readonly List<AudioSource> sources2D = new List<AudioSource>();
        int next3D;
        int next2D;
        System.Random random = new System.Random(1234);

        void Awake()
        {
            Instance = this;
            BuildClips();
            LoadRecordings();
            for (int i = 0; i < Pool3D; i++)
            {
                GameObject holder = new GameObject("Sfx3D");
                holder.transform.SetParent(transform, false);
                AudioSource source = holder.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = 5f;
                source.maxDistance = 120f;
                source.dopplerLevel = 0f;
                source.spread = 30f;
                sources3D.Add(source);
            }
            for (int i = 0; i < Pool2D; i++)
            {
                AudioSource source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                sources2D.Add(source);
            }
        }

        public static void Play(string sound)
        {
            Play(sound, false, Vector3.zero, 0f, 1f);
        }

        public static void Play2D(string sound, float volumeDb)
        {
            Play(sound, false, Vector3.zero, volumeDb, 1f);
        }

        public static void PlayAt(string sound, Vector3 position, float volumeDb)
        {
            Play(sound, true, position, volumeDb, 1f);
        }

        public static void PlayAt(string sound, Vector3 position, float volumeDb, float pitch)
        {
            Play(sound, true, position, volumeDb, pitch);
        }

        static void Play(string sound, bool positional, Vector3 position, float volumeDb, float pitch)
        {
            if (Instance == null)
            {
                return;
            }
            Instance.PlayInternal(sound, positional, position, volumeDb, pitch);
        }

        void PlayInternal(string sound, bool positional, Vector3 position, float volumeDb, float pitch)
        {
            AudioClip clip = null;
            if (sound == "step" && steps.Count > 0)
            {
                clip = steps[random.Next(steps.Count)];
            }
            else
            {
                clips.TryGetValue(sound, out clip);
            }
            if (clip == null)
            {
                return;
            }
            float volume = Mathf.Pow(10f, volumeDb / 20f);
            AudioSource source;
            if (positional)
            {
                source = sources3D[next3D];
                next3D = (next3D + 1) % sources3D.Count;
                source.transform.position = position;
            }
            else
            {
                source = sources2D[next2D];
                next2D = (next2D + 1) % sources2D.Count;
            }
            source.pitch = pitch;
            source.PlayOneShot(clip, volume);
        }

        void LoadRecordings()
        {
            foreach (string name in new List<string>(clips.Keys))
            {
                AudioClip recorded = Resources.Load<AudioClip>("Audio/" + name);
                if (recorded != null)
                {
                    clips[name] = recorded;
                }
            }
            for (int i = 1; i <= 6; i++)
            {
                AudioClip step = Resources.Load<AudioClip>("Audio/step_" + i);
                if (step != null)
                {
                    steps.Add(step);
                }
            }
        }

        float RandomRange(float low, float high)
        {
            return low + (float)random.NextDouble() * (high - low);
        }

        void BuildClips()
        {
            clips["shot_rifle"] = Gunshot("shot_rifle", 0.22f, 22f, 0.55f, 110f, 0.7f);
            clips["shot_rifle_heavy"] = Gunshot("shot_rifle_heavy", 0.28f, 17f, 0.4f, 85f, 0.9f);
            clips["shot_smg"] = Gunshot("shot_smg", 0.14f, 34f, 0.7f, 150f, 0.45f);
            clips["shot_pistol"] = Gunshot("shot_pistol", 0.13f, 38f, 0.75f, 170f, 0.4f);
            clips["shot_pistol_heavy"] = Gunshot("shot_pistol_heavy", 0.26f, 18f, 0.5f, 95f, 0.9f);
            clips["shot_shotgun"] = Gunshot("shot_shotgun", 0.4f, 11f, 0.3f, 70f, 1f);
            clips["shot_sniper"] = Gunshot("shot_sniper", 0.6f, 7.5f, 0.35f, 60f, 1f);
            clips["shot_sniper_heavy"] = Gunshot("shot_sniper_heavy", 0.7f, 6.5f, 0.3f, 50f, 1f);
            clips["shot_suppressed"] = Gunshot("shot_suppressed", 0.1f, 45f, 0.12f, 200f, 0.15f);
            clips["reload"] = Clicks("reload", new float[] { 0f, 0.16f, 0.34f }, 0.42f, 1500f);
            clips["bolt"] = Clicks("bolt", new float[] { 0f, 0.12f, 0.26f, 0.36f }, 0.45f, 1100f);
            clips["empty"] = Clicks("empty", new float[] { 0f }, 0.06f, 2400f);
            clips["switch"] = Clicks("switch", new float[] { 0f, 0.07f }, 0.14f, 900f);
            clips["hit"] = Tone("hit", 0.05f, 1900f, 1900f, 60f, 0.5f);
            clips["headshot"] = Tone("headshot", 0.16f, 2600f, 3100f, 18f, 0.6f);
            clips["kill"] = Tone("kill", 0.22f, 880f, 1320f, 10f, 0.6f);
            clips["hurt"] = Tone("hurt", 0.14f, 150f, 70f, 16f, 0.9f);
            clips["ui_click"] = Tone("ui_click", 0.04f, 900f, 700f, 70f, 0.4f);
            clips["ui_start"] = Tone("ui_start", 0.35f, 440f, 880f, 6f, 0.5f);
            clips["step"] = Gunshot("step", 0.07f, 60f, 0.1f, 90f, 0.5f);
            clips["impact"] = Gunshot("impact", 0.05f, 90f, 0.8f, 400f, 0.1f);
            clips["ricochet"] = Tone("ricochet", 0.12f, 3200f, 1800f, 25f, 0.35f);
            clips["death"] = Gunshot("death", 0.25f, 14f, 0.08f, 60f, 1f);
        }

        AudioClip ToClip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, MixRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        AudioClip Gunshot(string name, float length, float decay, float lowpass, float thumpHz, float thumpAmount)
        {
            int count = (int)(length * MixRate);
            float[] samples = new float[count];
            float filtered = 0f;
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float time = (float)i / MixRate;
                float noise = RandomRange(-1f, 1f);
                filtered += (noise - filtered) * lowpass;
                float envelope = Mathf.Exp(-decay * time);
                phase += Mathf.PI * 2f * thumpHz * (1f - 0.5f * time / length) / MixRate;
                float thump = Mathf.Sin(phase) * Mathf.Exp(-decay * 0.6f * time) * thumpAmount;
                samples[i] = Mathf.Clamp((filtered * envelope + thump) * 0.8f, -1f, 1f);
            }
            return ToClip(name, samples);
        }

        AudioClip Tone(string name, float length, float fromHz, float toHz, float decay, float volume)
        {
            int count = (int)(length * MixRate);
            float[] samples = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float time = (float)i / MixRate;
                phase += Mathf.PI * 2f * Mathf.Lerp(fromHz, toHz, time / length) / MixRate;
                samples[i] = Mathf.Sin(phase) * Mathf.Exp(-decay * time) * volume;
            }
            return ToClip(name, samples);
        }

        AudioClip Clicks(string name, float[] times, float length, float hz)
        {
            int count = (int)(length * MixRate);
            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float time = (float)i / MixRate;
                float value = 0f;
                foreach (float start in times)
                {
                    float local = time - start;
                    if (local >= 0f && local < 0.05f)
                    {
                        value += (Mathf.Sin(Mathf.PI * 2f * hz * local) * 0.6f + RandomRange(-0.4f, 0.4f)) * Mathf.Exp(-90f * local);
                    }
                }
                samples[i] = Mathf.Clamp(value * 0.6f, -1f, 1f);
            }
            return ToClip(name, samples);
        }
    }
}
