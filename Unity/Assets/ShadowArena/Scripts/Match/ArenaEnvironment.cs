using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShadowArena
{
    public class ArenaEnvironment : MonoBehaviour
    {
        class Preset
        {
            public float SunPitch;
            public float SunYaw;
            public Color SunColor;
            public float SunIntensity;
            public Color SkyTint;
            public Color Ground;
            public float Atmosphere;
            public float Exposure;
            public float SunSize;
            public Color AmbientSky;
            public Color AmbientEquator;
            public Color AmbientGround;
            public Color FogColor;
            public float FogDensity;
            public float Saturation;
            public float Contrast;
            public float Temperature;
            public float PostExposure;
            public bool Rain;
            public float LampIntensity;
        }

        static readonly Preset[] Presets = new Preset[]
        {
            new Preset { SunPitch = -52f, SunYaw = 35f, SunColor = new Color(1f, 0.95f, 0.84f), SunIntensity = 1.7f, SkyTint = new Color(0.45f, 0.52f, 0.62f), Ground = new Color(0.52f, 0.47f, 0.4f), Atmosphere = 1.05f, Exposure = 1.2f, SunSize = 0.04f, AmbientSky = new Color(0.56f, 0.62f, 0.72f), AmbientEquator = new Color(0.58f, 0.54f, 0.48f), AmbientGround = new Color(0.32f, 0.29f, 0.25f), FogColor = new Color(0.78f, 0.72f, 0.62f), FogDensity = 0.0024f, Saturation = 10f, Contrast = 12f, Temperature = 4f, PostExposure = 0.15f, Rain = false, LampIntensity = 0f },
            new Preset { SunPitch = -11f, SunYaw = 80f, SunColor = new Color(1f, 0.6f, 0.32f), SunIntensity = 1.6f, SkyTint = new Color(0.55f, 0.42f, 0.42f), Ground = new Color(0.4f, 0.3f, 0.26f), Atmosphere = 2.2f, Exposure = 1.15f, SunSize = 0.06f, AmbientSky = new Color(0.42f, 0.4f, 0.55f), AmbientEquator = new Color(0.62f, 0.45f, 0.36f), AmbientGround = new Color(0.25f, 0.2f, 0.18f), FogColor = new Color(0.8f, 0.5f, 0.34f), FogDensity = 0.0042f, Saturation = 16f, Contrast = 14f, Temperature = 18f, PostExposure = 0.2f, Rain = false, LampIntensity = 2.5f },
            new Preset { SunPitch = -65f, SunYaw = 10f, SunColor = new Color(0.75f, 0.8f, 0.88f), SunIntensity = 0.8f, SkyTint = new Color(0.42f, 0.44f, 0.47f), Ground = new Color(0.36f, 0.37f, 0.38f), Atmosphere = 0.55f, Exposure = 0.95f, SunSize = 0f, AmbientSky = new Color(0.6f, 0.64f, 0.7f), AmbientEquator = new Color(0.5f, 0.53f, 0.56f), AmbientGround = new Color(0.27f, 0.28f, 0.29f), FogColor = new Color(0.52f, 0.55f, 0.58f), FogDensity = 0.008f, Saturation = -12f, Contrast = 6f, Temperature = -10f, PostExposure = 0.1f, Rain = true, LampIntensity = 1.6f },
        };

        public Light Sun;
        ParticleSystem dust;
        ParticleSystem rain;
        ReflectionProbe probe;
        VolumeProfile profile;
        Material skyMaterial;

        public void Build(int presetIndex, List<Vector3> lampPoints)
        {
            Preset preset = Presets[Mathf.Clamp(presetIndex, 0, Presets.Length - 1)];
            QualityPreset quality = Game.CurrentQuality();

            GameObject sunObject = new GameObject("Sun");
            sunObject.transform.SetParent(transform, false);
            Sun = sunObject.AddComponent<Light>();
            Sun.type = LightType.Directional;
            Sun.color = preset.SunColor;
            Sun.intensity = preset.SunIntensity;
            Sun.transform.rotation = Quaternion.LookRotation(SunDirection(preset.SunPitch, preset.SunYaw));
            if (quality.Shadows)
            {
                if (quality.SoftShadows)
                {
                    Sun.shadows = LightShadows.Soft;
                }
                else
                {
                    Sun.shadows = LightShadows.Hard;
                }
                Sun.shadowStrength = 0.92f;
                Sun.shadowBias = 0.04f;
                Sun.shadowNormalBias = 0.35f;
            }
            else
            {
                Sun.shadows = LightShadows.None;
            }
            RenderSettings.sun = Sun;

            Material skyBase = Resources.Load<Material>("Materials/sky");
            if (skyBase != null)
            {
                skyMaterial = new Material(skyBase);
                skyMaterial.SetColor("_SkyTint", preset.SkyTint);
                skyMaterial.SetColor("_GroundColor", preset.Ground);
                skyMaterial.SetFloat("_AtmosphereThickness", preset.Atmosphere);
                skyMaterial.SetFloat("_Exposure", preset.Exposure);
                skyMaterial.SetFloat("_SunSize", preset.SunSize);
                RenderSettings.skybox = skyMaterial;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = preset.AmbientSky;
            RenderSettings.ambientEquatorColor = preset.AmbientEquator;
            RenderSettings.ambientGroundColor = preset.AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = preset.FogColor;
            RenderSettings.fogDensity = preset.FogDensity;
            RenderSettings.reflectionIntensity = 0.8f;

            BuildVolume(preset, quality);

            if (quality.ReflectionProbe)
            {
                GameObject probeObject = new GameObject("ReflectionProbe");
                probeObject.transform.SetParent(transform, false);
                probeObject.transform.position = new Vector3(0f, 6f, 0f);
                probe = probeObject.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                probe.size = new Vector3(130f, 30f, 130f);
                probe.boxProjection = false;
                probe.resolution = 128;
                if (quality.AmbientOcclusion)
                {
                    probe.resolution = 256;
                }
                probe.intensity = 1f;
                probe.cullingMask = Game.MaskWorld;
            }

            if (preset.LampIntensity > 0f && quality.FlashLights)
            {
                foreach (Vector3 point in lampPoints)
                {
                    GameObject lampObject = new GameObject("LampLight");
                    lampObject.transform.SetParent(transform, false);
                    lampObject.transform.position = point + Vector3.down * 0.3f;
                    Light lamp = lampObject.AddComponent<Light>();
                    lamp.type = LightType.Point;
                    lamp.color = new Color(1f, 0.8f, 0.55f);
                    lamp.intensity = preset.LampIntensity;
                    lamp.range = 9f;
                    lamp.shadows = LightShadows.None;
                }
            }

            if (quality.Dust && !preset.Rain)
            {
                BuildDust(preset.FogColor, quality.Particles);
            }
            if (preset.Rain)
            {
                BuildRain(quality.Particles);
            }
        }

        public void RenderReflections()
        {
            if (probe != null)
            {
                probe.RenderProbe();
            }
        }

        static Vector3 SunDirection(float pitchDegrees, float yawDegrees)
        {
            float pitch = pitchDegrees * Mathf.Deg2Rad;
            float yaw = yawDegrees * Mathf.Deg2Rad;
            float y = Mathf.Sin(pitch);
            float flat = -Mathf.Cos(pitch);
            float x = flat * Mathf.Sin(yaw);
            float z = flat * Mathf.Cos(yaw);
            return new Vector3(x, y, -z).normalized;
        }

        void BuildVolume(Preset preset, QualityPreset quality)
        {
            GameObject volumeObject = new GameObject("PostProcessing");
            volumeObject.transform.SetParent(transform, false);
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;

            Tonemapping tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.value = TonemappingMode.ACES;

            ColorAdjustments color = profile.Add<ColorAdjustments>(true);
            color.postExposure.value = preset.PostExposure;
            color.contrast.value = preset.Contrast;
            color.saturation.value = preset.Saturation;
            color.colorFilter.value = Color.white;
            color.hueShift.value = 0f;

            WhiteBalance balance = profile.Add<WhiteBalance>(true);
            balance.temperature.value = preset.Temperature;
            balance.tint.value = 0f;

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = 0.24f;
            vignette.smoothness.value = 0.45f;
            vignette.color.value = Color.black;
            vignette.rounded.value = false;
            vignette.center.value = new Vector2(0.5f, 0.5f);

            if (quality.Bloom)
            {
                Bloom bloom = profile.Add<Bloom>(true);
                bloom.threshold.value = 1.05f;
                bloom.intensity.value = 0.55f;
                bloom.scatter.value = 0.65f;
                bloom.tint.value = Color.white;
                bloom.highQualityFiltering.value = quality.AmbientOcclusion;
            }

            ShadowsMidtonesHighlights tones = profile.Add<ShadowsMidtonesHighlights>(true);
            tones.shadows.value = new Vector4(0.98f, 1f, 1.04f, -0.04f);
            tones.midtones.value = new Vector4(1f, 1f, 1f, 0f);
            tones.highlights.value = new Vector4(1.03f, 1.01f, 0.97f, 0f);
        }

        public void Follow(Vector3 position)
        {
            if (dust != null)
            {
                dust.transform.position = position + Vector3.up * 2f;
            }
            if (rain != null)
            {
                rain.transform.position = position + Vector3.up * 9f;
            }
        }

        ParticleSystem MakeParticles(string name)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(transform, false);
            ParticleSystem particles = holder.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return particles;
        }

        void BuildDust(Color color, float amount)
        {
            dust = MakeParticles("Dust");
            ParticleSystem.MainModule main = dust.main;
            main.loop = true;
            main.duration = 7f;
            main.prewarm = true;
            main.startLifetime = 7f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f);
            main.startColor = new Color(color.r, color.g, color.b, 0.5f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            main.maxParticles = 200;
            ParticleSystem.EmissionModule emission = dust.emission;
            emission.rateOverTime = 90f * amount / 7f;
            ParticleSystem.ShapeModule shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(28f, 6f, 28f);
            ParticleSystemRenderer particleRenderer = dust.GetComponent<ParticleSystemRenderer>();
            particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            particleRenderer.sharedMaterial = Look.Textured("fx_transparent", Color.white, Look.SoftDot(16, Color.white, 1.5f));
            particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
            dust.Play();
        }

        void BuildRain(float amount)
        {
            rain = MakeParticles("Rain");
            ParticleSystem.MainModule main = rain.main;
            main.loop = true;
            main.duration = 1f;
            main.prewarm = true;
            main.startLifetime = 0.7f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(15f, 18f);
            main.startSize = 0.012f;
            main.startColor = new Color(0.8f, 0.85f, 0.9f, 0.35f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1200;
            ParticleSystem.EmissionModule emission = rain.emission;
            emission.rateOverTime = 500f * amount / 0.7f;
            ParticleSystem.ShapeModule shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(32f, 1f, 32f);
            shape.rotation = new Vector3(90f, 0f, 0f);
            ParticleSystemRenderer particleRenderer = rain.GetComponent<ParticleSystemRenderer>();
            particleRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            particleRenderer.velocityScale = 0.03f;
            particleRenderer.lengthScale = 1f;
            particleRenderer.sharedMaterial = Look.Transparent(Color.white);
            particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
            rain.Play();
        }
    }
}
