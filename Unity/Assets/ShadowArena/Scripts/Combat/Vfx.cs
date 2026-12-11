using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShadowArena
{
    public class Vfx : MonoBehaviour
    {
        const int EmittersPerKind = 5;
        const int TracerCount = 28;
        const int FlashCount = 6;
        const int CasingCount = 14;

        class ImpactKind
        {
            public Color Tint;
            public int Count;
            public float Speed;
            public float Gravity;
            public float Size;
            public string Sound;
            public bool Glow;
        }

        readonly Dictionary<string, ImpactKind> kinds = new Dictionary<string, ImpactKind>();
        readonly Dictionary<string, List<ParticleSystem>> emitters = new Dictionary<string, List<ParticleSystem>>();
        readonly Dictionary<string, int> emitterNext = new Dictionary<string, int>();
        readonly List<Transform> decals = new List<Transform>();
        int decalNext;
        readonly List<Transform> tracers = new List<Transform>();
        float[] tracerLife;
        int tracerNext;
        readonly List<Transform> flashes = new List<Transform>();
        float[] flashLife;
        int flashNext;
        readonly List<Transform> casings = new List<Transform>();
        Vector3[] casingVelocity;
        float[] casingLife;
        int casingNext;
        QualityPreset quality;

        void Awake()
        {
            quality = Game.CurrentQuality();
            kinds["concrete"] = new ImpactKind { Tint = new Color(0.72f, 0.68f, 0.6f), Count = 10, Speed = 3f, Gravity = 6f, Size = 0.05f, Sound = "impact" };
            kinds["brick"] = new ImpactKind { Tint = new Color(0.6f, 0.32f, 0.24f), Count = 10, Speed = 3f, Gravity = 6f, Size = 0.05f, Sound = "impact" };
            kinds["metal"] = new ImpactKind { Tint = new Color(1f, 0.8f, 0.35f), Count = 8, Speed = 7f, Gravity = 9f, Size = 0.025f, Sound = "ricochet", Glow = true };
            kinds["wood"] = new ImpactKind { Tint = new Color(0.55f, 0.4f, 0.22f), Count = 9, Speed = 3.5f, Gravity = 8f, Size = 0.045f, Sound = "impact" };
            kinds["blood"] = new ImpactKind { Tint = new Color(0.6f, 0.03f, 0.03f), Count = 9, Speed = 2.5f, Gravity = 8f, Size = 0.04f, Sound = "" };
            BuildEmitters();
            BuildDecals();
            BuildTracers();
            BuildFlashes();
            BuildCasings();
        }

        public void Impact(string kind, Vector3 position, Vector3 normal, bool withDecal)
        {
            if (!emitters.ContainsKey(kind))
            {
                kind = "concrete";
            }
            List<ParticleSystem> list = emitters[kind];
            int index = emitterNext[kind];
            emitterNext[kind] = (index + 1) % list.Count;
            ParticleSystem emitter = list[index];
            emitter.transform.position = position + normal * 0.02f;
            emitter.transform.rotation = Quaternion.LookRotation(normal);
            emitter.Play(true);
            string sound = kinds[kind].Sound;
            if (sound != "" && Random.value < 0.5f)
            {
                Sfx.PlayAt(sound, position, -10f, Random.Range(0.8f, 1.2f));
            }
            if (withDecal && decals.Count > 0)
            {
                Transform decal = decals[decalNext];
                decalNext = (decalNext + 1) % decals.Count;
                decal.gameObject.SetActive(true);
                decal.position = position + normal * 0.012f;
                decal.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.value * 360f);
            }
        }

        public void Tracer(Vector3 from, Vector3 to)
        {
            float length = Vector3.Distance(from, to);
            if (length < 1.5f)
            {
                return;
            }
            Transform tracer = tracers[tracerNext];
            tracerLife[tracerNext] = 0.05f;
            tracerNext = (tracerNext + 1) % TracerCount;
            float streak = Mathf.Min(length, 30f);
            Vector3 direction = (to - from) / length;
            tracer.position = to - direction * streak * 0.5f;
            tracer.rotation = Quaternion.LookRotation(direction);
            tracer.localScale = new Vector3(1f, 1f, streak);
            tracer.gameObject.SetActive(true);
        }

        public void MuzzleFlash(Vector3 position, Vector3 direction)
        {
            Transform flash = flashes[flashNext];
            flashLife[flashNext] = 0.045f;
            flashNext = (flashNext + 1) % FlashCount;
            flash.position = position;
            flash.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 0f, Random.value * 360f);
            flash.gameObject.SetActive(true);
        }

        public void EjectCasing(Vector3 position, Vector3 aim)
        {
            if (casings.Count == 0)
            {
                return;
            }
            Transform casing = casings[casingNext];
            Vector3 right = Vector3.Cross(Vector3.up, aim).normalized;
            casingVelocity[casingNext] = right * Random.Range(1.5f, 2.5f) + Vector3.up * Random.Range(1.5f, 2.5f);
            casingLife[casingNext] = 2.5f;
            casingNext = (casingNext + 1) % casings.Count;
            casing.position = position;
            casing.rotation = Random.rotation;
            casing.gameObject.SetActive(true);
        }

        void Update()
        {
            float delta = Time.deltaTime;
            for (int i = 0; i < TracerCount; i++)
            {
                if (tracerLife[i] > 0f)
                {
                    tracerLife[i] -= delta;
                    if (tracerLife[i] <= 0f)
                    {
                        tracers[i].gameObject.SetActive(false);
                    }
                }
            }
            for (int i = 0; i < FlashCount; i++)
            {
                if (flashLife[i] > 0f)
                {
                    flashLife[i] -= delta;
                    if (flashLife[i] <= 0f)
                    {
                        flashes[i].gameObject.SetActive(false);
                    }
                }
            }
            for (int i = 0; i < casings.Count; i++)
            {
                if (casingLife[i] <= 0f)
                {
                    continue;
                }
                casingLife[i] -= delta;
                Transform casing = casings[i];
                if (casingLife[i] <= 0f)
                {
                    casing.gameObject.SetActive(false);
                }
                else if (casingLife[i] > 1.9f)
                {
                    casingVelocity[i].y -= 9.8f * delta;
                    casing.position += casingVelocity[i] * delta;
                    casing.Rotate(Vector3.right, 690f * delta, Space.Self);
                }
            }
        }

        void BuildEmitters()
        {
            foreach (KeyValuePair<string, ImpactKind> pair in kinds)
            {
                ImpactKind kind = pair.Value;
                List<ParticleSystem> list = new List<ParticleSystem>();
                Material material;
                if (kind.Glow)
                {
                    material = Look.Additive(kind.Tint * 1.6f);
                }
                else
                {
                    material = Look.Plain(kind.Tint, 0f, 0f);
                }
                for (int i = 0; i < EmittersPerKind; i++)
                {
                    GameObject holder = new GameObject("Impact_" + pair.Key);
                    holder.transform.SetParent(transform, false);
                    ParticleSystem particles = holder.AddComponent<ParticleSystem>();
                    particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ParticleSystem.MainModule main = particles.main;
                    main.playOnAwake = false;
                    main.loop = false;
                    main.duration = 0.1f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(kind.Speed * 0.4f, kind.Speed);
                    main.startSize = new ParticleSystem.MinMaxCurve(kind.Size * 0.6f, kind.Size * 1.4f);
                    main.gravityModifier = kind.Gravity / 9.81f;
                    main.simulationSpace = ParticleSystemSimulationSpace.World;
                    main.maxParticles = 32;
                    ParticleSystem.EmissionModule emission = particles.emission;
                    emission.rateOverTime = 0f;
                    int count = Mathf.Max(3, (int)(kind.Count * quality.Particles));
                    emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)count) });
                    ParticleSystem.ShapeModule shape = particles.shape;
                    shape.shapeType = ParticleSystemShapeType.Cone;
                    shape.angle = 40f;
                    shape.radius = 0.01f;
                    ParticleSystemRenderer particleRenderer = holder.GetComponent<ParticleSystemRenderer>();
                    particleRenderer.renderMode = ParticleSystemRenderMode.Mesh;
                    particleRenderer.mesh = MeshKit.Box(Vector3.one);
                    particleRenderer.sharedMaterial = material;
                    particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    particleRenderer.receiveShadows = false;
                    list.Add(particles);
                }
                emitters[pair.Key] = list;
                emitterNext[pair.Key] = 0;
            }
        }

        void BuildDecals()
        {
            Texture2D texture = Look.SoftDot(32, new Color(0.03f, 0.03f, 0.03f, 1f), 0.6f);
            Material material = Look.Textured("fx_transparent", Color.white, texture);
            Mesh quad = MeshKit.Quad(0.14f, 0.14f);
            for (int i = 0; i < quality.Decals; i++)
            {
                GameObject decal = MeshKit.MeshObject("Decal", transform, quad, material, false);
                decal.GetComponent<Renderer>().receiveShadows = false;
                decal.SetActive(false);
                decals.Add(decal.transform);
            }
        }

        void BuildTracers()
        {
            Mesh mesh = MeshKit.Box(new Vector3(0.025f, 0.025f, 1f));
            Material material = Look.Additive(new Color(1f, 0.85f, 0.5f, 0.55f) * 2f);
            tracerLife = new float[TracerCount];
            for (int i = 0; i < TracerCount; i++)
            {
                GameObject tracer = MeshKit.MeshObject("Tracer", transform, mesh, material, false);
                tracer.SetActive(false);
                tracers.Add(tracer.transform);
            }
        }

        void BuildFlashes()
        {
            Texture2D texture = Look.SoftDot(64, new Color(1f, 0.75f, 0.35f, 1f), 1.4f);
            Material material = Look.Textured("fx_additive", new Color(2.2f, 1.6f, 0.9f, 1f), texture);
            Mesh quad = MeshKit.Quad(0.36f, 0.36f);
            flashLife = new float[FlashCount];
            for (int i = 0; i < FlashCount; i++)
            {
                GameObject root = new GameObject("Flash");
                root.transform.SetParent(transform, false);
                GameObject front = MeshKit.MeshObject("Front", root.transform, quad, material, false);
                front.transform.localPosition = new Vector3(0f, 0f, 0.12f);
                GameObject side = MeshKit.MeshObject("Side", root.transform, MeshKit.Quad(0.5f, 0.22f), material, false);
                side.transform.localPosition = new Vector3(0f, 0f, 0.2f);
                side.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                if (quality.FlashLights)
                {
                    Light light = root.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = new Color(1f, 0.75f, 0.4f);
                    light.intensity = 3f;
                    light.range = 6f;
                    light.shadows = LightShadows.None;
                }
                root.SetActive(false);
                flashes.Add(root.transform);
            }
        }

        void BuildCasings()
        {
            casingVelocity = new Vector3[CasingCount];
            casingLife = new float[CasingCount];
            if (!quality.Casings)
            {
                return;
            }
            Mesh mesh = MeshKit.Cylinder(0.006f, 0.03f, 6);
            Material material = Look.Plain(new Color(0.8f, 0.62f, 0.25f), 0.9f, 0.65f);
            for (int i = 0; i < CasingCount; i++)
            {
                GameObject casing = MeshKit.MeshObject("Casing", transform, mesh, material, false);
                casing.SetActive(false);
                casings.Add(casing.transform);
            }
        }
    }
}
