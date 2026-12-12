using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ShadowArena
{
    public class PlayerController : Combatant
    {
        const float BaseSensitivity = 0.0022f;
        const float PitchLimit = 1.48f;
        const float ThirdPersonDistance = 2.8f;
        const float ThirdPersonAimDistance = 1.3f;
        const float AimAssistRange = 80f;
        static readonly Vector3 HipPosition = new Vector3(0.2f, -0.19f, 0.42f);
        static readonly Vector3 ShoulderOffset = new Vector3(0.55f, 0.1f, 0f);
        static readonly float[] AssistCone = new float[] { 0f, 5f, 8f };
        static readonly float[] AssistSlow = new float[] { 0f, 0.3f, 0.5f };
        static readonly float[] AssistPull = new float[] { 0f, 5f, 11f };
        static readonly float[] AssistSnap = new float[] { 0f, 0.35f, 0.6f };

        public bool IsThirdPerson;
        public bool ControlsEnabled = true;
        public bool RequireMouseCapture = true;
        public Camera ViewCamera;
        public Vehicle CurrentVehicle;
        CapsuleCollider seatCollider;

        float pitch;
        float yaw;
        Transform head;
        Transform arm;
        WeaponVisual viewmodel;
        Vector2 recoilPending;
        float recoilClimb;
        float kickBack;
        Vector2 sway;
        float bobPhase;
        float sprintFov;
        bool shadowOnly;
        bool deadView;
        float armLength;
        Combatant assistTarget;
        float assistAngle;
        float assistScan;
        bool wasAiming;
        Vector3 viewmodelEuler;

        protected override void Awake()
        {
            base.Awake();
            GameObject headObject = new GameObject("Head");
            headObject.transform.SetParent(transform, false);
            headObject.transform.localPosition = new Vector3(0f, StandHeight - EyeOffset, 0f);
            head = headObject.transform;
            GameObject armObject = new GameObject("Arm");
            armObject.transform.SetParent(head, false);
            arm = armObject.transform;
            GameObject cameraObject = new GameObject("PlayerCamera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(arm, false);
            ViewCamera = cameraObject.AddComponent<Camera>();
            ViewCamera.nearClipPlane = 0.03f;
            ViewCamera.farClipPlane = 450f;
            ViewCamera.fieldOfView = Game.GetFloat("fov");
            cameraObject.AddComponent<AudioListener>();
            UniversalAdditionalCameraData cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            QualityPreset quality = Game.CurrentQuality();
            if (quality.Antialiasing == 2)
            {
                cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                cameraData.antialiasingQuality = AntialiasingQuality.High;
            }
            else if (quality.Antialiasing == 1)
            {
                cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }
            else
            {
                cameraData.antialiasing = AntialiasingMode.None;
            }
            cameraData.renderShadows = quality.Shadows;
            cameraData.requiresDepthTexture = quality.AmbientOcclusion;
            GameObject viewmodelObject = new GameObject("Viewmodel");
            viewmodelObject.transform.SetParent(cameraObject.transform, false);
            viewmodel = viewmodelObject.AddComponent<WeaponVisual>();
            IsThirdPerson = Game.GetBool("third_person");
            seatCollider = gameObject.AddComponent<CapsuleCollider>();
            seatCollider.radius = Radius;
            seatCollider.height = CrouchHeight;
            seatCollider.center = new Vector3(0f, CrouchHeight * 0.5f, 0f);
            seatCollider.enabled = false;
            Died += OnDied;
            Respawned += OnRespawned;
            WeaponChanged += OnWeaponChanged;
        }

        public override void SetWeapons(WeaponData primary, WeaponData secondary)
        {
            base.SetWeapons(primary, secondary);
            foreach (Weapon weapon in Weapons)
            {
                weapon.RecoilKick = OnRecoilKick;
            }
        }

        public override float AimPitch()
        {
            return pitch;
        }

        public override float AimYaw()
        {
            return yaw * Mathf.Deg2Rad;
        }

        public bool IsScoped()
        {
            return Alive && CurrentWeapon().Data.UsesScopeOverlay() && AimAmount > 0.85f;
        }

        bool CanControl()
        {
            return Alive && ControlsEnabled && (!RequireMouseCapture || GameInput.MouseCaptured());
        }

        void ReadLookInput()
        {
            Vector2 mouse = GameInput.MouseDelta();
            float sensitivity = BaseSensitivity * Game.GetFloat("sensitivity") * (ViewCamera.fieldOfView / Mathf.Max(Game.GetFloat("fov"), 1f)) * AssistSlowdown();
            yaw += mouse.x * sensitivity * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(pitch + mouse.y * sensitivity, -PitchLimit, PitchLimit);
            float scroll = GameInput.Scroll();
            if (Mathf.Abs(scroll) > 0.01f)
            {
                Equip(1 - WeaponIndex);
            }
            if (GameInput.Pressed(GameInput.KeyPrimary))
            {
                Equip(0);
            }
            if (GameInput.Pressed(GameInput.KeySecondary))
            {
                Equip(1);
            }
            if (GameInput.Pressed(GameInput.KeySwap))
            {
                Equip(1 - WeaponIndex);
            }
            if (GameInput.Pressed(GameInput.KeyFireMode))
            {
                CurrentWeapon().CycleFireMode();
            }
            if (GameInput.Pressed(GameInput.KeyToggleView))
            {
                IsThirdPerson = !IsThirdPerson;
                Game.Settings["third_person"] = IsThirdPerson;
            }
        }

        void Update()
        {
            if (Weapons.Count == 0)
            {
                return;
            }
            float delta = Time.deltaTime;
            if (delta <= 0f)
            {
                return;
            }
            UpdateCommon(delta);
            head.localPosition = new Vector3(0f, CurrentHeight - EyeOffset, 0f);
            if (Alive && CanControl() && GameInput.Pressed(GameInput.KeyInteract))
            {
                if (CurrentVehicle != null)
                {
                    ExitVehicle();
                }
                else
                {
                    Vehicle nearby = NearbyVehicle();
                    if (nearby != null)
                    {
                        EnterVehicle(nearby);
                    }
                }
            }
            if (CurrentVehicle != null && Alive)
            {
                UpdateDriving(delta);
                return;
            }
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
            if (Alive && UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f8Key.wasPressedThisFrame && Vehicle.All.Count > 0)
            {
                Vehicle target = Vehicle.All[0];
                Teleport(target.transform.TransformPoint(new Vector3(-2.2f, 0.1f, 0f)));
                yaw = target.transform.eulerAngles.y;
            }
#endif
            if (!Alive)
            {
                MoveCharacter(delta, Vector3.zero, false);
                UpdateCamera(delta);
                return;
            }
            bool active = CanControl();
            if (active)
            {
                ReadLookInput();
            }
            Vector2 input = Vector2.zero;
            if (active)
            {
                input = GameInput.MoveVector();
            }
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            Vector3 direction = facing * new Vector3(input.x, 0f, input.y);
            if (direction.sqrMagnitude > 1f)
            {
                direction.Normalize();
            }
            bool trigger = active && GameInput.FireHeld();
            IsAiming = active && GameInput.AimHeld();
            if (active && GameInput.Held(GameInput.KeyCrouch))
            {
                IsCrouching = true;
            }
            else if (IsCrouching && CanStand())
            {
                IsCrouching = false;
            }
            IsSprinting = active && GameInput.Held(GameInput.KeySprint) && input.y > 0.1f && grounded && !IsCrouching && !IsAiming && !trigger;
            MoveCharacter(delta, direction, active && GameInput.Pressed(GameInput.KeyJump));
            Weapon weapon = CurrentWeapon();
            if (active && GameInput.Pressed(GameInput.KeyReload))
            {
                weapon.StartReload();
            }
            weapon.Tick(delta, trigger);
            ApplyRecoil(delta);
            UpdateAimAssist(delta, trigger);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            UpdateCamera(delta);
            UpdateViewmodel(delta, input);
            Visual.Animate(delta, HorizontalSpeed(), CurrentHeight, pitch, grounded);
        }

        public Vehicle NearbyVehicle()
        {
            Vehicle best = null;
            float bestDistance = Vehicle.EnterDistance;
            foreach (Vehicle vehicle in Vehicle.All)
            {
                if (vehicle == null || !vehicle.CanEnter(this))
                {
                    continue;
                }
                float distance = Vector3.Distance(vehicle.transform.position, transform.position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = vehicle;
                }
            }
            return best;
        }

        public string VehicleHint()
        {
            if (!Alive)
            {
                return "";
            }
            if (CurrentVehicle != null)
            {
                int kmh = Mathf.RoundToInt(Mathf.Abs(CurrentVehicle.Speed) * 3.6f);
                return kmh + " km/h      W/S drive   A/D steer   SPACE brake   F get out";
            }
            Vehicle nearby = NearbyVehicle();
            if (nearby != null)
            {
                return "Press F to drive the " + nearby.DisplayName;
            }
            return "";
        }

        void EnterVehicle(Vehicle vehicle)
        {
            CurrentVehicle = vehicle;
            vehicle.Enter(this);
            IsAiming = false;
            IsSprinting = false;
            IsCrouching = true;
            CurrentHeight = CrouchHeight;
            ApplyHeight();
            yaw = vehicle.transform.eulerAngles.y;
            pitch = -0.12f;
            Visual.SetDriving(true);
            Controller.enabled = false;
            transform.position = vehicle.SeatPosition();
            seatCollider.enabled = true;
            vehicle.IgnoreCollider(seatCollider, true);
        }

        void LeaveSeat()
        {
            if (CurrentVehicle != null)
            {
                CurrentVehicle.IgnoreCollider(seatCollider, false);
                CurrentVehicle.Exit();
            }
            CurrentVehicle = null;
            seatCollider.enabled = false;
            Controller.enabled = true;
            Visual.SetDriving(false);
            IsCrouching = false;
        }

        void ExitVehicle()
        {
            Vector3 exit = CurrentVehicle.ExitPosition(transform.position);
            LeaveSeat();
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Teleport(exit);
            Velocity = Vector3.zero;
        }

        void UpdateDriving(float delta)
        {
            bool active = CanControl();
            if (active)
            {
                ReadLookInput();
            }
            Vector2 input = Vector2.zero;
            if (active)
            {
                input = GameInput.MoveVector();
            }
            CurrentVehicle.SetInput(input.y, input.x, active && GameInput.Held(GameInput.KeyJump));
            IsAiming = false;
            IsSprinting = false;
            CurrentWeapon().Tick(delta, false);
            UpdateCamera(delta);
        }

        void LateUpdate()
        {
            if (CurrentVehicle == null)
            {
                return;
            }
            transform.position = CurrentVehicle.SeatPosition();
            transform.rotation = Quaternion.Euler(0f, CurrentVehicle.transform.eulerAngles.y, 0f);
            head.rotation = Quaternion.Euler(-pitch * Mathf.Rad2Deg, yaw, 0f);
        }

        public override Vector3 ShotDirection()
        {
            Vector3 forward = ViewCamera.transform.forward;
            if (armLength < 0.2f)
            {
                return forward;
            }
            Vector3 start = ViewCamera.transform.position + forward * (armLength + 0.6f);
            Vector3 end = start + forward * 300f;
            BulletManager.ShotHit hit = BulletManager.Cast(start, end, this);
            Vector3 aimPoint = end;
            if (hit.Hit)
            {
                aimPoint = hit.Point;
            }
            return (aimPoint - EyePosition()).normalized;
        }

        public override Vector3 MuzzlePosition()
        {
            if (viewmodel != null && viewmodel.gameObject.activeSelf)
            {
                return viewmodel.MuzzleWorld();
            }
            return Visual.MuzzlePosition();
        }

        float AssistSlowdown()
        {
            int level = Mathf.Clamp(Game.GetInt("aim_assist"), 0, 2);
            if (level == 0 || assistTarget == null)
            {
                return 1f;
            }
            float closeness = 1f - Mathf.Clamp01(assistAngle / AssistCone[level]);
            return 1f - AssistSlow[level] * closeness;
        }

        void UpdateAimAssist(float delta, bool trigger)
        {
            int level = Mathf.Clamp(Game.GetInt("aim_assist"), 0, 2);
            bool aiming = IsAiming && AimAmount > 0.1f;
            bool freshAim = IsAiming && !wasAiming;
            wasAiming = IsAiming;
            if (level == 0)
            {
                assistTarget = null;
                return;
            }
            assistScan -= delta;
            if (assistScan <= 0f || (assistTarget != null && !assistTarget.Alive))
            {
                assistScan = 0.1f;
                float cone = AssistCone[level];
                if (freshAim)
                {
                    cone *= 1.5f;
                }
                assistTarget = FindAssistTarget(cone);
            }
            if (assistTarget == null)
            {
                return;
            }
            Vector3 toTarget = (assistTarget.ChestPosition() - ViewCamera.transform.position).normalized;
            Vector3 forward = ViewCamera.transform.forward;
            assistAngle = Vector3.Angle(forward, toTarget);
            if (assistAngle > AssistCone[level] * 1.6f)
            {
                assistTarget = null;
                return;
            }
            if (!(aiming || trigger || freshAim))
            {
                return;
            }
            float step = 0f;
            if (freshAim)
            {
                step = AssistSnap[level];
            }
            else if (assistAngle > 0.05f)
            {
                step = Mathf.Clamp01(AssistPull[level] * delta / assistAngle);
            }
            if (step <= 0f)
            {
                return;
            }
            float targetYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            yaw += Mathf.DeltaAngle(yaw, targetYaw) * step;
            float targetPitch = Mathf.Asin(Mathf.Clamp(toTarget.y, -1f, 1f));
            pitch = Mathf.Clamp(Mathf.Lerp(pitch, targetPitch, step), -PitchLimit, PitchLimit);
        }

        Combatant FindAssistTarget(float coneDegrees)
        {
            if (Game.Match == null)
            {
                return null;
            }
            Vector3 origin = ViewCamera.transform.position;
            Vector3 forward = ViewCamera.transform.forward;
            Combatant best = null;
            float bestAngle = coneDegrees;
            foreach (Combatant enemy in Game.Match.EnemiesOf(Team))
            {
                if (!enemy.Alive)
                {
                    continue;
                }
                Vector3 offset = enemy.ChestPosition() - origin;
                float distance = offset.magnitude;
                if (distance > AimAssistRange || distance < 0.5f)
                {
                    continue;
                }
                float angle = Vector3.Angle(forward, offset / distance);
                if (angle >= bestAngle)
                {
                    continue;
                }
                if (Physics.Linecast(origin, enemy.ChestPosition(), Game.MaskWorld, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }
                best = enemy;
                bestAngle = angle;
            }
            return best;
        }

        void OnRecoilKick(Vector2 kick)
        {
            recoilPending += kick;
        }

        void ApplyRecoil(float delta)
        {
            Weapon weapon = CurrentWeapon();
            if (recoilPending.sqrMagnitude > 0.000001f)
            {
                Vector2 step = recoilPending * Mathf.Min(1f, 30f * delta);
                recoilPending -= step;
                pitch += step.x * Mathf.Deg2Rad;
                yaw += step.y;
                recoilClimb += step.x;
                kickBack = Mathf.Min(kickBack + step.x * 0.012f, 0.07f);
            }
            else if (recoilClimb > 0.001f && weapon.TimeSinceShot() > 0.12f)
            {
                float back = recoilClimb * Mathf.Min(1f, 8f * delta);
                recoilClimb -= back;
                pitch -= back * weapon.Data.RecoilRecovery * Mathf.Deg2Rad;
            }
            pitch = Mathf.Clamp(pitch, -PitchLimit, PitchLimit);
        }

        void UpdateCamera(float delta)
        {
            float blend = 1f - Mathf.Exp(-12f * delta);
            Weapon weapon = CurrentWeapon();
            float baseFov = Game.GetFloat("fov");
            float sprintTarget = 0f;
            if (IsSprinting)
            {
                sprintTarget = 6f;
            }
            sprintFov = Mathf.Lerp(sprintFov, sprintTarget, blend);
            ViewCamera.fieldOfView = Mathf.Lerp(baseFov, weapon.Data.AimFov, Mathf.SmoothStep(0f, 1f, AimAmount)) + sprintFov;
            bool wantThird = IsThirdPerson && !(weapon.Data.UsesScopeOverlay() && AimAmount > 0.05f);
            float targetLength = 0f;
            Vector3 targetOffset = Vector3.zero;
            if (deadView)
            {
                targetLength = 4f;
            }
            else if (CurrentVehicle != null)
            {
                targetLength = 6.5f;
                targetOffset = new Vector3(0f, 1.1f, 0f);
            }
            else if (wantThird)
            {
                targetLength = Mathf.Lerp(ThirdPersonDistance, ThirdPersonAimDistance, AimAmount);
                targetOffset = ShoulderOffset;
            }
            if (deadView)
            {
                pitch = Mathf.Lerp(pitch, -0.7f, blend * 0.5f);
            }
            head.localRotation = Quaternion.Euler(-pitch * Mathf.Rad2Deg, 0f, 0f);
            if (!Alive || CurrentVehicle != null)
            {
                head.rotation = Quaternion.Euler(-pitch * Mathf.Rad2Deg, yaw, 0f);
            }
            arm.localPosition = Vector3.Lerp(arm.localPosition, targetOffset, blend);
            armLength = Mathf.Lerp(armLength, targetLength, blend);
            float allowed = armLength;
            if (armLength > 0.01f)
            {
                Vector3 back = -arm.forward;
                RaycastHit[] hits = Physics.SphereCastAll(arm.position, 0.15f, back, armLength, Game.MaskWorld, QueryTriggerInteraction.Ignore);
                foreach (RaycastHit hit in hits)
                {
                    if (CurrentVehicle != null && hit.collider.transform.IsChildOf(CurrentVehicle.transform))
                    {
                        continue;
                    }
                    if (hit.distance < 0.001f && hit.point == Vector3.zero)
                    {
                        continue;
                    }
                    allowed = Mathf.Min(allowed, Mathf.Max(hit.distance - 0.05f, 0f));
                }
            }
            ViewCamera.transform.localPosition = new Vector3(0f, 0f, -allowed);
            bool firstPerson = armLength < 0.4f && CurrentVehicle == null;
            if (firstPerson != shadowOnly)
            {
                shadowOnly = firstPerson;
                Visual.SetShadowOnly(firstPerson);
            }
            viewmodel.gameObject.SetActive(firstPerson && Alive && !IsScoped());
        }

        void UpdateViewmodel(float delta, Vector2 input)
        {
            Weapon weapon = CurrentWeapon();
            float blend = 1f - Mathf.Exp(-10f * delta);
            float aim = Mathf.SmoothStep(0f, 1f, AimAmount);
            Vector3 sights = new Vector3(0f, -viewmodel.SightHeight, 0.4f);
            Vector3 target = Vector3.Lerp(HipPosition, sights, aim);
            float speed = HorizontalSpeed();
            if (grounded && speed > 0.5f)
            {
                bobPhase += delta * speed * 1.8f;
            }
            float bobAmount = Mathf.Clamp01(speed / 6f) * (1f - 0.85f * aim);
            target.x += Mathf.Cos(bobPhase) * 0.008f * bobAmount;
            target.y += Mathf.Abs(Mathf.Sin(bobPhase)) * 0.01f * bobAmount;
            sway = Vector2.Lerp(sway, new Vector2(-input.x, 0f) * 0.015f * (1f - aim), blend);
            target.x += sway.x;
            kickBack = Mathf.Lerp(kickBack, 0f, 1f - Mathf.Exp(-14f * delta));
            target.z -= kickBack;
            float reload = Mathf.Sin(weapon.ReloadProgress() * Mathf.PI);
            target.y -= reload * 0.09f;
            float yawTarget = 0f;
            if (IsSprinting)
            {
                target += new Vector3(-0.05f, -0.04f, -0.05f);
                yawTarget = -28f;
            }
            viewmodelEuler.y = Mathf.Lerp(viewmodelEuler.y, yawTarget, blend);
            viewmodelEuler.x = (reload * 0.7f - kickBack * 1.5f) * Mathf.Rad2Deg;
            viewmodelEuler.z = -reload * 0.3f * Mathf.Rad2Deg;
            viewmodel.transform.localRotation = Quaternion.Euler(viewmodelEuler);
            viewmodel.transform.localPosition = Vector3.Lerp(viewmodel.transform.localPosition, target, 1f - Mathf.Exp(-18f * delta));
        }

        void OnWeaponChanged(Weapon weapon)
        {
            if (viewmodel == null)
            {
                return;
            }
            viewmodel.Build(weapon.Data, false);
            viewmodel.transform.localPosition = HipPosition + new Vector3(0f, -0.15f, 0f);
            recoilPending = Vector2.zero;
            recoilClimb = 0f;
        }

        void OnDied(Combatant victim, Combatant killer, WeaponData weapon, bool headshot)
        {
            if (CurrentVehicle != null)
            {
                LeaveSeat();
            }
            deadView = true;
            assistTarget = null;
            recoilPending = Vector2.zero;
            recoilClimb = 0f;
        }

        void OnRespawned()
        {
            deadView = false;
            pitch = 0f;
            yaw = transform.eulerAngles.y;
            armLength = 0f;
        }

        public void SetLook(float yawDegrees, float pitchRadians)
        {
            yaw = yawDegrees;
            pitch = pitchRadians;
        }

        public float LookYawDegrees()
        {
            return yaw;
        }
    }
}
