using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ShadowArena
{
    public class Vehicle : MonoBehaviour
    {
        public static readonly List<Vehicle> All = new List<Vehicle>();

        public const float EnterDistance = 3.4f;
        const float MaxForwardSpeed = 26f;
        const float MaxReverseSpeed = 8f;
        const float Acceleration = 9f;
        const float BrakeDeceleration = 22f;
        const float CoastDeceleration = 3.5f;
        const float MaxSteerAngle = 32f;
        const float WheelBase = 2.7f;
        const float WheelRadius = 0.33f;
        const float RunOverSpeed = 5f;

        public string DisplayName = "Car";
        public Combatant Driver;
        public float Speed;

        Rigidbody body;
        readonly List<Collider> colliders = new List<Collider>();
        readonly List<Transform> frontWheels = new List<Transform>();
        readonly List<Transform> rearWheels = new List<Transform>();
        readonly Dictionary<Transform, Quaternion> wheelRest = new Dictionary<Transform, Quaternion>();
        NavMeshObstacle obstacle;
        AudioSource engine;
        float throttle;
        float steer;
        bool braking;
        float steerAngle;
        float wheelSpin;
        bool passThrough;
        readonly HashSet<Combatant> recentlyHit = new HashSet<Combatant>();
        float hitClear;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
        }

        public static Vehicle Create(Transform parent, string modelName, string displayName, Color paint, string plate, Vector3 position, float yawDegrees)
        {
            GameObject root = new GameObject(displayName);
            root.transform.SetParent(parent, false);
            root.transform.position = position + Vector3.up * 0.05f;
            root.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            Vehicle vehicle = root.AddComponent<Vehicle>();
            vehicle.DisplayName = displayName;
            vehicle.Build(modelName, paint, plate);
            return vehicle;
        }

        void Build(string modelName, Color paint, string plate)
        {
            GameObject prefab = Resources.Load<GameObject>("Models/Cars/" + modelName);
            if (prefab != null)
            {
                GameObject model = Instantiate(prefab, transform);
                model.name = "Model";
                model.transform.localPosition = Vector3.zero;
                Restyle(model, paint, plate);
                foreach (Transform child in model.GetComponentsInChildren<Transform>())
                {
                    if (child.name.StartsWith("WheelF"))
                    {
                        frontWheels.Add(child);
                        wheelRest[child] = child.localRotation;
                    }
                    else if (child.name.StartsWith("WheelR"))
                    {
                        rearWheels.Add(child);
                        wheelRest[child] = child.localRotation;
                    }
                }
            }
            else
            {
                GameObject fallback = MeshKit.MeshObject("Fallback", transform, MeshKit.Box(new Vector3(1.8f, 1.2f, 4.5f)), Look.Plain(paint, 0.5f, 0.6f), true);
                fallback.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            }
            gameObject.layer = Game.LayerWorld;
            PhysicsMaterial slick = new PhysicsMaterial("CarBody");
            slick.dynamicFriction = 0f;
            slick.staticFriction = 0f;
            slick.frictionCombine = PhysicsMaterialCombine.Minimum;
            slick.bounciness = 0f;
            AddBox(new Vector3(1.8f, 0.92f, 4.55f), new Vector3(0f, 0.5f, 0f), slick);
            AddBox(new Vector3(1.4f, 0.52f, 2.1f), new Vector3(0f, 1.18f, -0.05f), slick);
            gameObject.AddComponent<SurfaceTag>().Surface = "metal";
            body = gameObject.AddComponent<Rigidbody>();
            body.mass = 1300f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            body.centerOfMass = new Vector3(0f, 0.45f, 0f);
            body.linearDamping = 0.05f;
            body.angularDamping = 4f;
            obstacle = gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = new Vector3(1.9f, 1.4f, 4.6f);
            obstacle.center = new Vector3(0f, 0.7f, 0f);
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            engine = gameObject.AddComponent<AudioSource>();
            engine.clip = EngineClip();
            engine.loop = true;
            engine.spatialBlend = 1f;
            engine.minDistance = 4f;
            engine.maxDistance = 60f;
            engine.rolloffMode = AudioRolloffMode.Linear;
            engine.volume = 0f;
            engine.Play();
            All.Add(this);
        }

        void AddBox(Vector3 size, Vector3 centre, PhysicsMaterial material)
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            box.size = size;
            box.center = centre;
            box.sharedMaterial = material;
            colliders.Add(box);
        }

        static void Restyle(GameObject model, Color paint, string plate)
        {
            Material paintMaterial = Look.Plain(paint, 0.55f, 0.82f);
            Material glass = Look.Plain(new Color(0.04f, 0.05f, 0.06f), 0.4f, 0.95f);
            Material chrome = Look.Plain(new Color(0.78f, 0.78f, 0.8f), 1f, 0.88f);
            Material rubber = Look.Plain(new Color(0.035f, 0.035f, 0.035f), 0f, 0.25f);
            Material rim = Look.Plain(new Color(0.55f, 0.57f, 0.6f), 0.9f, 0.7f);
            Material headlight = Look.Plain(new Color(0.95f, 0.95f, 1f), 0.2f, 0.95f);
            Material taillight = Look.Plain(new Color(0.55f, 0.02f, 0.02f), 0.1f, 0.9f);
            Material grille = Look.Plain(new Color(0.04f, 0.04f, 0.045f), 0.3f, 0.45f);
            Material trim = Look.Plain(new Color(0.05f, 0.05f, 0.055f), 0.1f, 0.35f);
            Material plateMaterial = Look.Plain(Color.white, 0f, 0.5f);
            Texture2D plateTexture = Resources.Load<Texture2D>("Textures/Cars/" + plate);
            if (plateTexture != null)
            {
                plateMaterial = new Material(plateMaterial);
                plateMaterial.SetTexture("_BaseMap", plateTexture);
            }
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                Material[] source = renderer.sharedMaterials;
                Material[] styled = new Material[source.Length];
                for (int i = 0; i < source.Length; i++)
                {
                    string name = "";
                    if (source[i] != null)
                    {
                        name = source[i].name.ToLowerInvariant();
                    }
                    Material chosen = paintMaterial;
                    if (name.StartsWith("glass"))
                    {
                        chosen = glass;
                    }
                    else if (name.StartsWith("chrome"))
                    {
                        chosen = chrome;
                    }
                    else if (name.StartsWith("rubber"))
                    {
                        chosen = rubber;
                    }
                    else if (name.StartsWith("rim"))
                    {
                        chosen = rim;
                    }
                    else if (name.StartsWith("headlight"))
                    {
                        chosen = headlight;
                    }
                    else if (name.StartsWith("taillight"))
                    {
                        chosen = taillight;
                    }
                    else if (name.StartsWith("grille") || name.StartsWith("liner"))
                    {
                        chosen = grille;
                    }
                    else if (name.StartsWith("trim"))
                    {
                        chosen = trim;
                    }
                    else if (name.StartsWith("plate"))
                    {
                        chosen = plateMaterial;
                    }
                    styled[i] = chosen;
                }
                renderer.sharedMaterials = styled;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        static AudioClip EngineClip()
        {
            int rate = 22050;
            int length = rate;
            float[] samples = new float[length];
            float phase = 0f;
            System.Random random = new System.Random(7);
            float noise = 0f;
            for (int i = 0; i < length; i++)
            {
                float frequency = 46f;
                phase += frequency / rate;
                float firing = Mathf.Sin(phase * Mathf.PI * 2f) * 0.5f + Mathf.Sin(phase * Mathf.PI * 4f) * 0.3f + Mathf.Sin(phase * Mathf.PI * 6f + 0.5f) * 0.15f;
                noise = noise * 0.92f + ((float)random.NextDouble() - 0.5f) * 0.08f;
                float pulse = 0.75f + 0.25f * Mathf.Sin(phase * Mathf.PI * 0.5f);
                samples[i] = (firing * pulse + noise) * 0.55f;
            }
            AudioClip clip = AudioClip.Create("engine", length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public Vector3 SeatPosition()
        {
            return transform.TransformPoint(new Vector3(0.38f, 0.12f, 0.05f));
        }

        public Vector3 ExitPosition(Vector3 fallback)
        {
            float[] sides = new float[] { 1f, -1f };
            foreach (float side in sides)
            {
                Vector3 candidate = transform.TransformPoint(new Vector3(side * 1.75f, 0.1f, 0.2f));
                if (!Physics.CheckCapsule(candidate + Vector3.up * 0.4f, candidate + Vector3.up * 1.5f, 0.36f, Game.MaskWorld, QueryTriggerInteraction.Ignore))
                {
                    return candidate;
                }
            }
            Vector3 over = transform.TransformPoint(new Vector3(0f, 1.6f, 0f));
            return over;
        }

        public bool CanEnter(Combatant who)
        {
            return Driver == null && who != null && who.Alive && Vector3.Distance(who.transform.position, transform.position) < EnterDistance;
        }

        public void IgnoreCollider(Collider other, bool ignore)
        {
            if (other == null)
            {
                return;
            }
            foreach (Collider collider in colliders)
            {
                Physics.IgnoreCollision(collider, other, ignore);
            }
        }

        public void Enter(Combatant who)
        {
            Driver = who;
            obstacle.enabled = false;
            body.isKinematic = false;
            Sfx.PlayAt("ui_click", transform.position, -6f);
        }

        public void Exit()
        {
            Driver = null;
            throttle = 0f;
            steer = 0f;
            braking = true;
        }

        public void SetInput(float throttleInput, float steerInput, bool handbrake)
        {
            throttle = Mathf.Clamp(throttleInput, -1f, 1f);
            steer = Mathf.Clamp(steerInput, -1f, 1f);
            braking = handbrake;
        }

        void FixedUpdate()
        {
            float delta = Time.fixedDeltaTime;
            Vector3 forward = transform.forward;
            Vector3 velocity = body.linearVelocity;
            Speed = Vector3.Dot(velocity, forward);
            if (Driver != null && !Driver.Alive)
            {
                Exit();
            }
            float target = 0f;
            if (Driver != null && !braking)
            {
                if (throttle > 0.05f)
                {
                    target = MaxForwardSpeed * throttle;
                }
                else if (throttle < -0.05f)
                {
                    target = -MaxReverseSpeed * -throttle;
                }
            }
            float rate = CoastDeceleration;
            if (braking || (Mathf.Abs(throttle) > 0.05f && Mathf.Sign(target) != Mathf.Sign(Speed) && Mathf.Abs(Speed) > 0.5f))
            {
                rate = BrakeDeceleration;
            }
            else if (Mathf.Abs(throttle) > 0.05f)
            {
                rate = Acceleration * Mathf.Lerp(1f, 0.45f, Mathf.Abs(Speed) / MaxForwardSpeed);
            }
            Speed = Mathf.MoveTowards(Speed, target, rate * delta);
            float speedFactor = Mathf.Lerp(1f, 0.35f, Mathf.Abs(Speed) / MaxForwardSpeed);
            steerAngle = Mathf.MoveTowards(steerAngle, steer * MaxSteerAngle * speedFactor, 140f * delta);
            float yawRate = 0f;
            if (Mathf.Abs(steerAngle) > 0.01f)
            {
                yawRate = Speed / WheelBase * Mathf.Tan(steerAngle * Mathf.Deg2Rad) * Mathf.Rad2Deg;
            }
            Quaternion turn = Quaternion.Euler(0f, yawRate * delta, 0f);
            body.MoveRotation(turn * body.rotation);
            Vector3 heading = turn * forward;
            Vector3 lateral = Vector3.Project(velocity, transform.right);
            Vector3 newVelocity = heading * Speed + lateral * 0.2f;
            newVelocity.y = velocity.y;
            body.linearVelocity = newVelocity;
            bool moving = Mathf.Abs(Speed) > 2.5f;
            if (moving != passThrough)
            {
                passThrough = moving;
                SetPassThrough(moving);
            }
            if (Mathf.Abs(Speed) > RunOverSpeed)
            {
                RunOver();
            }
            hitClear -= delta;
            if (hitClear <= 0f)
            {
                recentlyHit.Clear();
                hitClear = 0.6f;
            }
            bool stationary = Driver == null && Mathf.Abs(Speed) < 0.2f;
            if (obstacle.enabled != stationary)
            {
                obstacle.enabled = stationary;
            }
        }

        void SetPassThrough(bool ignore)
        {
            if (Game.Match == null)
            {
                return;
            }
            foreach (Combatant fighter in Game.Match.Combatants)
            {
                if (fighter == null || fighter.Controller == null || fighter == Driver)
                {
                    continue;
                }
                foreach (Collider collider in colliders)
                {
                    Physics.IgnoreCollision(collider, fighter.Controller, ignore);
                }
            }
        }

        void RunOver()
        {
            if (Game.Match == null)
            {
                return;
            }
            Vector3 front = transform.TransformPoint(new Vector3(0f, 0.9f, Mathf.Sign(Speed) * 1.6f));
            Collider[] hits = Physics.OverlapBox(front, new Vector3(1.05f, 0.9f, 1.4f), transform.rotation, Game.MaskCharacter, QueryTriggerInteraction.Ignore);
            foreach (Collider hit in hits)
            {
                Combatant victim = hit.GetComponent<Combatant>();
                if (victim == null || !victim.Alive || victim == Driver || recentlyHit.Contains(victim))
                {
                    continue;
                }
                if (Driver != null && victim.Team == Driver.Team)
                {
                    continue;
                }
                recentlyHit.Add(victim);
                float damage = Mathf.Abs(Speed) * 9f;
                victim.ApplyDamage(damage, Driver, null, false);
                Sfx.PlayAt("hurt", victim.transform.position, 0f);
            }
        }

        void Update()
        {
            float delta = Time.deltaTime;
            wheelSpin += Speed * delta / WheelRadius * Mathf.Rad2Deg;
            wheelSpin = Mathf.Repeat(wheelSpin, 360f);
            foreach (Transform wheel in frontWheels)
            {
                wheel.localRotation = Quaternion.Euler(0f, steerAngle, 0f) * wheelRest[wheel] * Quaternion.Euler(wheelSpin, 0f, 0f);
            }
            foreach (Transform wheel in rearWheels)
            {
                wheel.localRotation = wheelRest[wheel] * Quaternion.Euler(wheelSpin, 0f, 0f);
            }
            float load = Mathf.Abs(Speed) / MaxForwardSpeed;
            float targetVolume = 0.12f;
            if (Driver != null)
            {
                targetVolume = 0.5f + 0.3f * Mathf.Abs(throttle);
            }
            if (Driver == null && Mathf.Abs(Speed) < 0.3f)
            {
                targetVolume = 0f;
            }
            engine.volume = Mathf.MoveTowards(engine.volume, targetVolume, delta * 2f);
            engine.pitch = 0.75f + load * 1.6f + Mathf.Abs(throttle) * 0.15f;
        }

        void OnDestroy()
        {
            All.Remove(this);
        }
    }
}
