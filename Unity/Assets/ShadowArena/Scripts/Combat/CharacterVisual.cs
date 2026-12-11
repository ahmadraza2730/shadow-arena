using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShadowArena
{
    public class CharacterVisual : MonoBehaviour
    {
        const float HeadBoneHeight = 1.57f;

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
        Quaternion chestReference = Quaternion.identity;
        ShadowCastingMode shadowMode = ShadowCastingMode.On;

        public void Build()
        {
            GameObject pivotObject = new GameObject("Pivot");
            pivotObject.transform.SetParent(transform, false);
            pivot = pivotObject.transform;
            teamMaterial = Look.Plain(Color.gray, 0f, 0.3f);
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
            hips = FindBone("DEF-hips");
            chest = FindBone("DEF-spine.003");
            Orient();
            Dress();
            SetupClips();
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
            Transform head = FindBone("DEF-head");
            Transform root = FindBone("root");
            Transform footLeft = FindBone("DEF-foot.L");
            Transform toeLeft = FindBone("DEF-toe.L");
            Transform footRight = FindBone("DEF-foot.R");
            Transform toeRight = FindBone("DEF-toe.R");
            if (head == null || hips == null || footLeft == null || toeLeft == null)
            {
                return;
            }
            Vector3 up = (head.position - hips.position).normalized;
            Vector3 forward = toeLeft.position - footLeft.position;
            if (footRight != null && toeRight != null)
            {
                forward += toeRight.position - footRight.position;
            }
            forward = Vector3.ProjectOnPlane(forward, up).normalized;
            Quaternion current = Quaternion.LookRotation(forward, up);
            model.rotation = pivot.rotation * Quaternion.Inverse(current) * model.rotation;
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
                { "death", "Death01" }, { "aim", "Pistol_Aim_Neutral" },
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
                Transform spine = FindBone("DEF-spine.002");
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
            Transform hand = FindBone("DEF-hand.R");
            string aimName;
            if (animator != null && clipNames.TryGetValue("aim", out aimName))
            {
                animator[aimName].clip.SampleAnimation(animator.gameObject, 0f);
            }
            if (chest != null)
            {
                chestReference = Quaternion.Inverse(pivot.rotation) * chest.rotation;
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
            if (dead)
            {
                return;
            }
            bool crouched = height < 1.5f;
            string wanted = "idle";
            if (!onFloor)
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
            Quaternion target = pivot.rotation * Quaternion.AngleAxis(-aimPitch * Mathf.Rad2Deg, Vector3.right) * chestReference;
            chest.rotation = Quaternion.Slerp(chest.rotation, target, Mathf.Clamp01(aimBlend));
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
            Material camo = Look.Map("camo");
            Material gear = Look.Plain(new Color(0.13f, 0.14f, 0.11f), 0f, 0.1f);
            Material balaclava = Look.Plain(new Color(0.07f, 0.075f, 0.07f), 0f, 0f);
            Material glove = Look.Plain(new Color(0.1f, 0.1f, 0.09f), 0f, 0.25f);
            Material boot = Look.Plain(new Color(0.2f, 0.15f, 0.1f), 0f, 0.35f);
            Material pouch = Look.Plain(new Color(0.3f, 0.29f, 0.21f), 0f, 0.05f);
            Material lens = Look.Plain(new Color(0.03f, 0.03f, 0.04f), 0.4f, 0.85f);
            foreach (SkinnedMeshRenderer skinned in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int count = 1;
                if (skinned.sharedMesh != null)
                {
                    count = Mathf.Max(1, skinned.sharedMesh.subMeshCount);
                }
                Material[] materials = new Material[count];
                for (int i = 0; i < materials.Length; i++)
                {
                    if (i == 0)
                    {
                        materials[i] = camo;
                    }
                    else
                    {
                        materials[i] = gear;
                    }
                }
                skinned.sharedMaterials = materials;
                skinned.updateWhenOffscreen = true;
                renderers.Add(skinned);
            }
            Gear("DEF-head", MeshKit.Sphere(0.138f, 18, 9, true), new Vector3(0f, 1.735f, -0.005f), teamMaterial, Vector3.one);
            Gear("DEF-head", MeshKit.Sphere(0.112f, 16, 10, false), new Vector3(0f, 1.665f, 0.004f), balaclava, new Vector3(1f, 0.25f / 0.224f, 1f));
            Gear("DEF-head", MeshKit.Box(new Vector3(0.17f, 0.05f, 0.04f)), new Vector3(0f, 1.69f, 0.105f), lens, Vector3.one);
            Gear("DEF-head", MeshKit.Box(new Vector3(0.2f, 0.025f, 0.025f)), new Vector3(0f, 1.69f, 0.085f), gear, Vector3.one);
            Gear("DEF-head", MeshKit.Box(new Vector3(0.05f, 0.05f, 0.05f)), new Vector3(-0.12f, 1.66f, 0f), gear, Vector3.one);
            Gear("DEF-spine.003", MeshKit.Box(new Vector3(0.33f, 0.31f, 0.23f)), new Vector3(0f, 1.3f, 0.01f), gear, Vector3.one);
            Gear("DEF-spine.003", MeshKit.Box(new Vector3(0.26f, 0.34f, 0.12f)), new Vector3(0f, 1.3f, -0.17f), gear, Vector3.one);
            Gear("DEF-spine.003", MeshKit.Box(new Vector3(0.08f, 0.3f, 0.09f)), new Vector3(0.08f, 1.32f, -0.26f), pouch, Vector3.one);
            foreach (float x in new float[] { -0.11f, 0f, 0.11f })
            {
                Gear("DEF-spine.002", MeshKit.Box(new Vector3(0.09f, 0.13f, 0.07f)), new Vector3(x, 1.17f, 0.15f), pouch, Vector3.one);
            }
            Gear("DEF-spine.002", MeshKit.Box(new Vector3(0.16f, 0.08f, 0.06f)), new Vector3(0f, 1.06f, 0.14f), gear, Vector3.one);
            Gear("DEF-hips", MeshKit.Box(new Vector3(0.38f, 0.07f, 0.25f)), new Vector3(0f, 0.99f, 0f), gear, Vector3.one);
            Gear("DEF-hips", MeshKit.Box(new Vector3(0.07f, 0.1f, 0.06f)), new Vector3(-0.2f, 0.95f, 0.03f), pouch, Vector3.one);
            Gear("DEF-thigh.R", MeshKit.Box(new Vector3(0.08f, 0.17f, 0.12f)), new Vector3(0.17f, 0.8f, 0f), gear, Vector3.one);
            foreach (string side in new string[] { "L", "R" })
            {
                float x = 1f;
                if (side == "L")
                {
                    x = -1f;
                }
                GearOnBone("DEF-hand." + side, MeshKit.Box(new Vector3(0.11f, 0.05f, 0.09f)), new Vector3(x * 0.045f, 0f, 0f), glove);
                GearOnBone("DEF-foot." + side, MeshKit.Box(new Vector3(0.1f, 0.1f, 0.24f)), new Vector3(0f, -0.05f, 0.07f), boot);
                GearOnBone("DEF-shin." + side, MeshKit.Box(new Vector3(0.1f, 0.09f, 0.05f)), new Vector3(0f, 0f, 0.065f), gear);
                Transform upperArm = FindBone("DEF-upper_arm." + side);
                Transform forearm = FindBone("DEF-forearm." + side);
                if (upperArm != null && forearm != null)
                {
                    Vector3 along = forearm.position - upperArm.position;
                    GameObject band = MeshKit.MeshObject("Armband", null, MeshKit.Box(new Vector3(0.125f, 0.07f, 0.125f)), teamMaterial, true);
                    band.transform.position = upperArm.position + along * 0.35f;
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

        void GearOnBone(string boneName, Mesh mesh, Vector3 offset, Material material)
        {
            Transform bone = FindBone(boneName);
            if (bone == null)
            {
                return;
            }
            Vector3 rest = pivot.InverseTransformPoint(bone.position);
            Gear(boneName, mesh, rest + offset, material, Vector3.one);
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
