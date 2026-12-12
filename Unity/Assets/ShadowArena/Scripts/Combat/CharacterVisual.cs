using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShadowArena
{
    public class CharacterVisual : MonoBehaviour
    {
        const float HeadBoneHeight = 1.60f;
        const float BodyHeight = 1.8f;
        float airTime;
        bool isDriving;

        public WeaponVisual WeaponModel;

        Transform pivot;
        Transform model;
        Animation animator;
        Transform chest;
        Transform hips;
        readonly Dictionary<string, string> clipNames = new Dictionary<string, string>();
        readonly List<Renderer> renderers = new List<Renderer>();
        Material teamMaterial;
        string state = "";
        float aimBlend = 1f;
        float aimPitch;
        bool dead;
        ShadowCastingMode shadowMode = ShadowCastingMode.On;

        public void Build()
        {
            GameObject pivotObject = new GameObject("Pivot");
            pivotObject.transform.SetParent(transform, false);
            pivot = pivotObject.transform;
            teamMaterial = new Material(Look.Plain(Color.gray, 0f, 0.3f));
            GameObject prefab = Resources.Load<GameObject>("Models/Soldier");
            if (prefab == null)
            {
                BuildFallbackBody();
                return;
            }
            model = Instantiate(prefab, pivot).transform;
            model.name = "Soldier";
            animator = model.GetComponentInChildren<Animation>();
            if (animator != null)
            {
                animator.playAutomatically = false;
                animator.Stop();
                animator.cullingType = AnimationCullingType.AlwaysAnimate;
            }
            hips = FindBone("pelvis");
            chest = FindBone("spine_03");
            SetupClips();
            Orient();
            Dress();
            AttachWeapon();
            SetState("idle");
        }

        Transform FindBone(string name)
        {
            if (model == null)
            {
                return null;
            }
            foreach (Transform child in model.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }
            return null;
        }

        void Orient()
        {
            Transform head = FindBone("Head");
            Transform root = FindBone("root");
            Transform footLeft = FindBone("foot_l");
            Transform toeLeft = FindBone("ball_l");
            Transform footRight = FindBone("foot_r");
            Transform toeRight = FindBone("ball_r");
            if (head == null || hips == null || footLeft == null || toeLeft == null)
            {
                return;
            }
            PoseForMeasuring();
            Vector3 up = (head.position - hips.position).normalized;
            Vector3 forward = toeLeft.position - footLeft.position;
            if (footRight != null && toeRight != null)
            {
                forward += toeRight.position - footRight.position;
            }
            forward = Vector3.ProjectOnPlane(forward, up).normalized;
            Quaternion current = Quaternion.LookRotation(forward, up);
            model.rotation = pivot.rotation * Quaternion.Inverse(current) * model.rotation;
            float lowest;
            float highest;
            if (MeasureSkin(out lowest, out highest) && highest - lowest > 0.05f)
            {
                model.localScale *= BodyHeight / (highest - lowest);
                MeasureSkin(out lowest, out highest);
                model.localPosition -= new Vector3(0f, lowest, 0f);
                Vector3 centre = pivot.InverseTransformPoint(hips.position);
                model.localPosition -= new Vector3(centre.x, 0f, centre.z);
                return;
            }
            Transform feet = root;
            if (feet == null)
            {
                feet = footLeft;
            }
            float height = pivot.InverseTransformPoint(head.position).y - pivot.InverseTransformPoint(feet.position).y;
            if (height > 0.01f)
            {
                model.localScale *= HeadBoneHeight / height;
            }
            Vector3 offset = pivot.InverseTransformPoint(feet.position);
            model.localPosition -= new Vector3(offset.x, offset.y, offset.z);
        }

        void PoseForMeasuring()
        {
            string idleName;
            if (animator == null || !clipNames.TryGetValue("idle", out idleName))
            {
                return;
            }
            AnimationState idle = animator[idleName];
            idle.enabled = true;
            idle.weight = 1f;
            idle.time = 0f;
            animator.Sample();
            idle.enabled = false;
        }

        bool MeasureSkin(out float lowest, out float highest)
        {
            lowest = float.MaxValue;
            highest = float.MinValue;
            bool found = false;
            Mesh baked = new Mesh();
            foreach (SkinnedMeshRenderer skinned in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skinned.sharedMesh == null || skinned.name.ToLowerInvariant().Contains("eye"))
                {
                    continue;
                }
                skinned.BakeMesh(baked, true);
                Vector3[] vertices = baked.vertices;
                Transform source = skinned.transform;
                for (int i = 0; i < vertices.Length; i += 3)
                {
                    float y = pivot.InverseTransformPoint(source.position + source.rotation * vertices[i]).y;
                    lowest = Mathf.Min(lowest, y);
                    highest = Mathf.Max(highest, y);
                    found = true;
                }
            }
            Destroy(baked);
            return found;
        }

        void SetupClips()
        {
            if (animator == null)
            {
                return;
            }
            string[,] wanted = new string[,]
            {
                { "idle", "Idle_Loop" }, { "walk", "Walk_Loop" }, { "jog", "Jog_Fwd_Loop" }, { "sprint", "Sprint_Loop" },
                { "crouch_idle", "Crouch_Idle_Loop" }, { "crouch_walk", "Crouch_Fwd_Loop" }, { "jump", "Jump_Loop" },
                { "death", "Death01" }, { "aim", "Pistol_Aim_Neutral" }, { "drive", "Driving_Loop" },
            };
            List<string> available = new List<string>();
            foreach (AnimationState animationState in animator)
            {
                available.Add(animationState.name);
            }
            for (int i = 0; i < wanted.GetLength(0); i++)
            {
                foreach (string name in available)
                {
                    if (name == wanted[i, 1] || name.EndsWith("|" + wanted[i, 1]))
                    {
                        clipNames[wanted[i, 0]] = name;
                    }
                }
            }
            foreach (KeyValuePair<string, string> pair in clipNames)
            {
                AnimationState animationState = animator[pair.Value];
                if (pair.Key == "death")
                {
                    animationState.wrapMode = WrapMode.ClampForever;
                }
                else
                {
                    animationState.wrapMode = WrapMode.Loop;
                }
            }
            string aimName;
            if (clipNames.TryGetValue("aim", out aimName))
            {
                AnimationState aim = animator[aimName];
                Transform spine = FindBone("spine_02");
                if (spine != null)
                {
                    aim.AddMixingTransform(spine, true);
                }
                aim.layer = 1;
                aim.blendMode = AnimationBlendMode.Blend;
                aim.wrapMode = WrapMode.ClampForever;
            }
        }

        void AttachWeapon()
        {
            GameObject weaponObject = new GameObject("Weapon");
            WeaponModel = weaponObject.AddComponent<WeaponVisual>();
            Transform hand = FindBone("hand_r");
            string aimName;
            if (animator != null && clipNames.TryGetValue("aim", out aimName))
            {
                animator[aimName].clip.SampleAnimation(animator.gameObject, 0f);
            }
            if (hand == null)
            {
                weaponObject.transform.SetParent(pivot, false);
                weaponObject.transform.localPosition = new Vector3(0.2f, 1.35f, 0.35f);
                return;
            }
            Vector3 handLocal = pivot.InverseTransformPoint(hand.position);
            weaponObject.transform.position = pivot.TransformPoint(handLocal + new Vector3(0f, 0.07f, 0.04f));
            weaponObject.transform.rotation = pivot.rotation;
            weaponObject.transform.SetParent(hand, true);
        }

        public void SetTeamColor(Color color)
        {
            Color darker = Color.Lerp(color, Color.black, 0.15f);
            teamMaterial.SetColor("_BaseColor", darker);
        }

        public void SetWeapon(WeaponData data)
        {
            if (WeaponModel == null)
            {
                return;
            }
            WeaponModel.Build(data, true);
            WeaponModel.SetShadowMode(shadowMode);
        }

        public Vector3 MuzzlePosition()
        {
            if (WeaponModel == null)
            {
                return transform.position + Vector3.up * 1.4f + transform.forward * 0.6f;
            }
            return WeaponModel.MuzzleWorld();
        }

        public void SetShadowOnly(bool shadowOnly)
        {
            shadowMode = ShadowCastingMode.On;
            if (shadowOnly)
            {
                shadowMode = ShadowCastingMode.ShadowsOnly;
            }
            foreach (Renderer renderer in renderers)
            {
                if (renderer != null)
                {
                    renderer.shadowCastingMode = shadowMode;
                }
            }
            if (WeaponModel != null)
            {
                WeaponModel.SetShadowMode(shadowMode);
            }
        }

        public void SetVisible(bool visible)
        {
            foreach (Renderer renderer in renderers)
            {
                if (renderer != null)
                {
                    renderer.enabled = visible;
                }
            }
            if (WeaponModel != null)
            {
                WeaponModel.SetVisible(visible);
            }
        }

        public void Animate(float delta, float horizontalSpeed, float height, float pitch, bool onFloor)
        {
            if (isDriving)
            {
                return;
            }
            if (dead)
            {
                return;
            }
            bool crouched = height < 1.5f;
            string wanted = "idle";
            if (onFloor)
            {
                airTime = 0f;
            }
            else
            {
                airTime += delta;
            }
            if (airTime > 0.2f)
            {
                wanted = "jump";
            }
            else if (crouched)
            {
                if (horizontalSpeed > 0.4f)
                {
                    wanted = "crouch_walk";
                }
                else
                {
                    wanted = "crouch_idle";
                }
            }
            else if (horizontalSpeed > 6.2f)
            {
                wanted = "sprint";
            }
            else if (horizontalSpeed > 3.2f)
            {
                wanted = "jog";
            }
            else if (horizontalSpeed > 0.4f)
            {
                wanted = "walk";
            }
            SetState(wanted);
            float targetAim = 1f;
            if (wanted == "sprint")
            {
                targetAim = 0.25f;
            }
            aimBlend = Mathf.MoveTowards(aimBlend, targetAim, delta * 5f);
            aimPitch = pitch;
            ApplyAimWeight(aimBlend);
        }

        public void SetDriving(bool driving)
        {
            isDriving = driving;
            if (driving)
            {
                pivot.localPosition = new Vector3(0f, -0.36f, 0f);
                aimBlend = 0f;
                ApplyAimWeight(0f);
                SetState("drive");
                if (WeaponModel != null)
                {
                    WeaponModel.SetVisible(false);
                }
            }
            else
            {
                pivot.localPosition = Vector3.zero;
                state = "";
                SetState("idle");
                if (WeaponModel != null)
                {
                    WeaponModel.SetVisible(true);
                }
            }
        }

        void ApplyAimWeight(float weight)
        {
            string aimName;
            if (animator == null || !clipNames.TryGetValue("aim", out aimName))
            {
                return;
            }
            AnimationState aim = animator[aimName];
            aim.enabled = weight > 0.001f;
            aim.weight = weight;
        }

        void LateUpdate()
        {
            if (dead || chest == null || aimBlend <= 0.001f)
            {
                return;
            }
            Quaternion bend = Quaternion.AngleAxis(-aimPitch * Mathf.Rad2Deg * Mathf.Clamp01(aimBlend), pivot.right);
            chest.rotation = bend * chest.rotation;
        }

        public void PlayDeath()
        {
            dead = true;
            ApplyAimWeight(0f);
            SetState("death");
        }

        public void ResetPose()
        {
            dead = false;
            aimBlend = 1f;
            ApplyAimWeight(1f);
            state = "";
            SetState("idle");
        }

        void SetState(string wanted)
        {
            if (wanted == state)
            {
                return;
            }
            state = wanted;
            string clip;
            if (animator == null || !clipNames.TryGetValue(wanted, out clip))
            {
                return;
            }
            animator[clip].layer = 0;
            if (wanted == "death")
            {
                animator[clip].time = 0f;
                animator.CrossFade(clip, 0.12f, PlayMode.StopSameLayer);
            }
            else
            {
                animator.CrossFade(clip, 0.18f, PlayMode.StopSameLayer);
            }
        }

        void Dress()
        {
            Material body = Look.Map("soldier_body");
            Material hair = Look.Map("hair");
            Material eyes = Look.Map("eyes");
            Material gear = Look.Plain(new Color(0.12f, 0.13f, 0.1f), 0f, 0.15f);
            Material plate = Look.Plain(new Color(0.2f, 0.21f, 0.17f), 0.1f, 0.25f);
            Material boot = Look.Plain(new Color(0.18f, 0.13f, 0.09f), 0f, 0.4f);
            Material pouch = Look.Plain(new Color(0.32f, 0.3f, 0.22f), 0f, 0.08f);
            Material lens = Look.Plain(new Color(0.05f, 0.07f, 0.1f), 0.6f, 0.92f);
            bool beard = Random.value < 0.6f;
            foreach (SkinnedMeshRenderer skinned in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string meshName = skinned.name.ToLowerInvariant();
                Material chosen = body;
                if (meshName.Contains("eyes"))
                {
                    chosen = eyes;
                }
                else if (meshName.Contains("hair") || meshName.Contains("brow"))
                {
                    chosen = hair;
                }
                if (meshName.Contains("beard") && !beard)
                {
                    skinned.gameObject.SetActive(false);
                    continue;
                }
                int count = 1;
                if (skinned.sharedMesh != null)
                {
                    count = Mathf.Max(1, skinned.sharedMesh.subMeshCount);
                }
                Material[] materials = new Material[count];
                for (int i = 0; i < materials.Length; i++)
                {
                    materials[i] = chosen;
                }
                skinned.sharedMaterials = materials;
                skinned.updateWhenOffscreen = true;
                renderers.Add(skinned);
            }
            GearOnBone("Head", MeshKit.Sphere(0.127f, 20, 10, true), new Vector3(0f, 0.1f, 0.008f), teamMaterial, new Vector3(1f, 1f, 1.06f));
            GearOnBone("Head", MeshKit.Box(new Vector3(0.17f, 0.042f, 0.035f)), new Vector3(0f, 0.125f, 0.12f), lens, Vector3.one);
            GearOnBone("Head", MeshKit.Box(new Vector3(0.03f, 0.07f, 0.07f)), new Vector3(-0.105f, 0.05f, 0f), gear, Vector3.one);
            GearOnBone("Head", MeshKit.Box(new Vector3(0.03f, 0.07f, 0.07f)), new Vector3(0.105f, 0.05f, 0f), gear, Vector3.one);
            GearOnBone("spine_03", MeshKit.Box(new Vector3(0.42f, 0.33f, 0.33f)), new Vector3(0f, -0.01f, -0.02f), plate, Vector3.one);
            GearOnBone("spine_03", MeshKit.Box(new Vector3(0.28f, 0.36f, 0.13f)), new Vector3(0f, 0f, -0.25f), gear, Vector3.one);
            GearOnBone("spine_03", MeshKit.Box(new Vector3(0.09f, 0.3f, 0.08f)), new Vector3(0.09f, 0.02f, -0.34f), pouch, Vector3.one);
            GearOnBone("spine_03", MeshKit.Box(new Vector3(0.12f, 0.07f, 0.02f)), new Vector3(-0.11f, 0.09f, 0.15f), teamMaterial, Vector3.one);
            foreach (float x in new float[] { -0.12f, 0f, 0.12f })
            {
                GearOnBone("spine_03", MeshKit.Box(new Vector3(0.1f, 0.13f, 0.07f)), new Vector3(x, -0.14f, 0.15f), pouch, Vector3.one);
            }
            GearOnBone("pelvis", MeshKit.Box(new Vector3(0.36f, 0.065f, 0.27f)), new Vector3(0f, 0.03f, 0.017f), gear, Vector3.one);
            GearOnBone("thigh_r", MeshKit.Box(new Vector3(0.07f, 0.17f, 0.12f)), new Vector3(0.1f, -0.13f, 0f), gear, Vector3.one);
            foreach (string side in new string[] { "l", "r" })
            {
                GearOnBone("foot_" + side, MeshKit.Box(new Vector3(0.12f, 0.13f, 0.27f)), new Vector3(0f, -0.02f, 0.05f), boot, Vector3.one);
                GearOnBone("calf_" + side, MeshKit.Box(new Vector3(0.11f, 0.14f, 0.05f)), new Vector3(0f, -0.08f, 0.075f), plate, Vector3.one);
                Transform upperArm = FindBone("upperarm_" + side);
                Transform forearm = FindBone("lowerarm_" + side);
                if (upperArm != null && forearm != null)
                {
                    Vector3 along = forearm.position - upperArm.position;
                    GameObject band = MeshKit.MeshObject("Armband", null, MeshKit.Box(new Vector3(0.15f, 0.07f, 0.15f)), teamMaterial, true);
                    band.transform.position = upperArm.position + along * 0.3f;
                    band.transform.rotation = Quaternion.FromToRotation(pivot.up, along.normalized) * pivot.rotation;
                    band.transform.SetParent(upperArm, true);
                    renderers.Add(band.GetComponent<Renderer>());
                }
            }
        }

        void Gear(string boneName, Mesh mesh, Vector3 restPosition, Material material, Vector3 scale)
        {
            Transform bone = FindBone(boneName);
            if (bone == null)
            {
                return;
            }
            GameObject piece = MeshKit.MeshObject(boneName + "_gear", null, mesh, material, true);
            piece.transform.position = pivot.TransformPoint(restPosition);
            piece.transform.rotation = pivot.rotation;
            piece.transform.localScale = scale;
            piece.transform.SetParent(bone, true);
            renderers.Add(piece.GetComponent<Renderer>());
        }

        void GearOnBone(string boneName, Mesh mesh, Vector3 offset, Material material, Vector3 scale)
        {
            Transform bone = FindBone(boneName);
            if (bone == null)
            {
                return;
            }
            Vector3 rest = pivot.InverseTransformPoint(bone.position);
            Gear(boneName, mesh, rest + offset, material, scale);
        }

        void BuildFallbackBody()
        {
            Material body = Look.Plain(new Color(0.35f, 0.38f, 0.3f), 0f, 0.1f);
            GameObject torso = MeshKit.MeshObject("Body", pivot, MeshKit.Cylinder(0.3f, 1.7f, 12), body, true);
            torso.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            renderers.Add(torso.GetComponent<Renderer>());
            GameObject helmet = MeshKit.MeshObject("Helmet", pivot, MeshKit.Sphere(0.16f, 16, 8, true), teamMaterial, true);
            helmet.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            renderers.Add(helmet.GetComponent<Renderer>());
            GameObject weaponObject = new GameObject("Weapon");
            weaponObject.transform.SetParent(pivot, false);
            weaponObject.transform.localPosition = new Vector3(0.22f, 1.35f, 0.3f);
            WeaponModel = weaponObject.AddComponent<WeaponVisual>();
        }
    }
}
