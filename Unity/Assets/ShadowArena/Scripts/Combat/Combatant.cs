using System.Collections.Generic;
using UnityEngine;

namespace ShadowArena
{
    public delegate void DiedHandler(Combatant victim, Combatant killer, WeaponData weapon, bool headshot);
    public delegate void DamagedHandler(float amount, Combatant attacker, bool headshot);
    public delegate void DealtDamageHandler(Combatant victim, float amount, bool headshot, bool killed);

    public class Combatant : MonoBehaviour
    {
        public const float Radius = 0.35f;
        public const float StandHeight = 1.8f;
        public const float CrouchHeight = 1.1f;
        public const float EyeOffset = 0.15f;
        public const float HeadZone = 0.32f;
        public const float RegenDelay = 5f;
        public const float RegenRate = 12f;
        public const float SpawnProtection = 2f;
        public const float Gravity = 9.8f;

        public float WalkSpeed = 5f;
        public float SprintSpeed = 7.5f;
        public float CrouchSpeed = 2.5f;
        public float AimSpeed = 3f;
        public float JumpHeight = 1.1f;
        public float GroundAcceleration = 45f;
        public float AirAcceleration = 8f;
        public float StanceSpeed = 6f;

        public int Team;
        public string DisplayName = "Soldier";
        public bool IsBot;
        public float MaxHealth = 100f;
        public float Health = 100f;
        public bool Alive;
        public int Kills;
        public int Deaths;
        public int Headshots;
        public float SpawnProtectionLeft;
        public bool IsCrouching;
        public bool IsSprinting;
        public bool IsAiming;
        public float AimAmount;
        public float CurrentHeight = StandHeight;
        public int NetId = -1;
        public int Life;
        public Vector3 Velocity;

        public List<Weapon> Weapons = new List<Weapon>();
        public int WeaponIndex;
        public CharacterVisual Visual;
        public CharacterController Controller;

        public event DiedHandler Died;
        public event DamagedHandler Damaged;
        public event DealtDamageHandler DealtDamage;
        public event System.Action<Weapon> WeaponChanged;
        public event System.Action Respawned;

        protected bool grounded;
        float sinceDamage = 100f;
        float stepDistance;

        protected virtual void Awake()
        {
            gameObject.layer = Game.LayerCharacter;
            Controller = gameObject.AddComponent<CharacterController>();
            Controller.radius = Radius;
            Controller.height = StandHeight;
            Controller.center = new Vector3(0f, StandHeight * 0.5f, 0f);
            Controller.slopeLimit = 46f;
            Controller.stepOffset = 0.35f;
            Controller.skinWidth = 0.03f;
            Controller.minMoveDistance = 0f;
            GameObject visualObject = new GameObject("Visual");
            visualObject.transform.SetParent(transform, false);
            Visual = visualObject.AddComponent<CharacterVisual>();
            Visual.Build();
        }

        public void Setup(int team, string name, WeaponData primary, WeaponData secondary)
        {
            Team = team;
            DisplayName = name;
            Visual.SetTeamColor(Game.TeamColors[team]);
            SetWeapons(primary, secondary);
        }

        public virtual void SetWeapons(WeaponData primary, WeaponData secondary)
        {
            Weapons.Clear();
            Weapons.Add(new Weapon(primary, this));
            Weapons.Add(new Weapon(secondary, this));
            WeaponIndex = 0;
            Visual.SetWeapon(primary);
            if (WeaponChanged != null)
            {
                WeaponChanged(Weapons[0]);
            }
        }

        public Weapon CurrentWeapon()
        {
            return Weapons[WeaponIndex];
        }

        public void Equip(int index)
        {
            if (index == WeaponIndex || index < 0 || index >= Weapons.Count)
            {
                return;
            }
            CurrentWeapon().Holster();
            WeaponIndex = index;
            AimAmount = 0f;
            Visual.SetWeapon(CurrentWeapon().Data);
            Sfx.PlayAt("switch", transform.position, -6f);
            if (WeaponChanged != null)
            {
                WeaponChanged(CurrentWeapon());
            }
        }

        public Vector3 EyePosition()
        {
            return transform.position + Vector3.up * (CurrentHeight - EyeOffset);
        }

        public Vector3 ChestPosition()
        {
            return transform.position + Vector3.up * (CurrentHeight * 0.62f);
        }

        public Vector3 HeadPosition()
        {
            return transform.position + Vector3.up * (CurrentHeight - 0.14f);
        }

        public bool IsHeadHit(Vector3 point)
        {
            return point.y - transform.position.y > CurrentHeight - HeadZone;
        }

        public virtual Vector3 ShotOrigin()
        {
            return EyePosition();
        }

        public virtual Vector3 ShotDirection()
        {
            return transform.forward;
        }

        public virtual Vector3 MuzzlePosition()
        {
            return Visual.MuzzlePosition();
        }

        public virtual float AimPitch()
        {
            return Mathf.Asin(Mathf.Clamp(ShotDirection().y, -1f, 1f));
        }

        public virtual float AimYaw()
        {
            return transform.eulerAngles.y * Mathf.Deg2Rad;
        }

        public virtual void OnWeaponFired(Weapon weapon)
        {
            if (Game.Match != null)
            {
                Game.Match.ReportShot(this, weapon.Data.Suppressed);
            }
        }

        public void ApplyDamage(float amount, Combatant attacker, WeaponData weapon, bool headshot)
        {
            if (!Alive || SpawnProtectionLeft > 0f)
            {
                return;
            }
            if (Game.Match != null && !Game.Match.IsPlaying())
            {
                return;
            }
            Health -= amount;
            sinceDamage = 0f;
            RaiseDamaged(amount, attacker, headshot);
            bool killed = Health <= 0f;
            if (attacker != null && attacker != this)
            {
                attacker.RaiseDealtDamage(this, amount, headshot, killed);
            }
            if (killed)
            {
                Die(attacker, weapon, headshot);
            }
        }

        public void RaiseDamaged(float amount, Combatant attacker, bool headshot)
        {
            if (Damaged != null)
            {
                Damaged(amount, attacker, headshot);
            }
        }

        public void RaiseDealtDamage(Combatant victim, float amount, bool headshot, bool killed)
        {
            if (DealtDamage != null)
            {
                DealtDamage(victim, amount, headshot, killed);
            }
        }

        public virtual void Die(Combatant killer, WeaponData weapon, bool headshot)
        {
            Alive = false;
            Health = 0f;
            Deaths += 1;
            if (killer != null && killer != this)
            {
                killer.Kills += 1;
                if (headshot)
                {
                    killer.Headshots += 1;
                }
            }
            gameObject.layer = Game.LayerIgnoreRaycast;
            Velocity = Vector3.zero;
            IsAiming = false;
            IsSprinting = false;
            CurrentWeapon().Holster();
            Visual.PlayDeath();
            Sfx.PlayAt("death", transform.position, -4f);
            if (Died != null)
            {
                Died(this, killer, weapon, headshot);
            }
        }

        public virtual void Respawn(Vector3 position, float yawDegrees)
        {
            Teleport(position);
            transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            Velocity = Vector3.zero;
            Health = MaxHealth;
            Alive = true;
            SpawnProtectionLeft = SpawnProtection;
            sinceDamage = 100f;
            IsCrouching = false;
            CurrentHeight = StandHeight;
            ApplyHeight();
            gameObject.layer = Game.LayerCharacter;
            foreach (Weapon weapon in Weapons)
            {
                weapon.Refill();
            }
            if (WeaponIndex != 0)
            {
                WeaponIndex = 0;
                Visual.SetWeapon(Weapons[0].Data);
                if (WeaponChanged != null)
                {
                    WeaponChanged(Weapons[0]);
                }
            }
            Visual.ResetPose();
            Life += 1;
            if (Respawned != null)
            {
                Respawned();
            }
        }

        public void Teleport(Vector3 position)
        {
            Controller.enabled = false;
            transform.position = position;
            Controller.enabled = true;
        }

        public void UpdateCommon(float delta)
        {
            SpawnProtectionLeft = Mathf.Max(SpawnProtectionLeft - delta, 0f);
            sinceDamage += delta;
            if (Alive && Health < MaxHealth && sinceDamage > RegenDelay)
            {
                Health = Mathf.Min(Health + RegenRate * delta, MaxHealth);
            }
            Weapon weapon = CurrentWeapon();
            bool wantAim = IsAiming && Alive && !weapon.IsReloading && !IsSprinting;
            float target = 0f;
            if (wantAim)
            {
                target = 1f;
            }
            AimAmount = Mathf.MoveTowards(AimAmount, target, delta / Mathf.Max(weapon.Data.AimTime, 0.05f));
            float targetHeight = StandHeight;
            if (IsCrouching)
            {
                targetHeight = CrouchHeight;
            }
            if (!Mathf.Approximately(CurrentHeight, targetHeight))
            {
                CurrentHeight = Mathf.MoveTowards(CurrentHeight, targetHeight, StanceSpeed * delta);
                ApplyHeight();
            }
        }

        public void MoveCharacter(float delta, Vector3 wishDirection, bool wantJump)
        {
            if (!grounded)
            {
                Velocity.y -= Gravity * delta;
            }
            else if (wantJump && CanStand())
            {
                Velocity.y = Mathf.Sqrt(2f * Gravity * JumpHeight);
                IsCrouching = false;
            }
            else
            {
                Velocity.y = -2f;
            }
            Vector3 target = wishDirection * TargetSpeed();
            float acceleration = AirAcceleration;
            if (grounded)
            {
                acceleration = GroundAcceleration;
            }
            Vector2 horizontal = Vector2.MoveTowards(new Vector2(Velocity.x, Velocity.z), new Vector2(target.x, target.z), acceleration * delta);
            Velocity.x = horizontal.x;
            Velocity.z = horizontal.y;
            CollisionFlags flags = Controller.Move(Velocity * delta);
            grounded = (flags & CollisionFlags.Below) != 0;
            if ((flags & CollisionFlags.Above) != 0 && Velocity.y > 0f)
            {
                Velocity.y = 0f;
            }
            if (grounded)
            {
                stepDistance += horizontal.magnitude * delta;
                if (stepDistance > 2.2f)
                {
                    stepDistance = 0f;
                    float volume = -9f;
                    if (IsCrouching)
                    {
                        volume = -16f;
                    }
                    Sfx.PlayAt("step", transform.position, volume, Random.Range(0.85f, 1.15f));
                }
            }
        }

        public bool IsGrounded()
        {
            return grounded;
        }

        public void SetGrounded(bool value)
        {
            grounded = value;
        }

        public float TargetSpeed()
        {
            float speed = WalkSpeed;
            if (IsCrouching)
            {
                speed = CrouchSpeed;
            }
            else if (AimAmount > 0.5f)
            {
                speed = AimSpeed;
            }
            else if (IsSprinting)
            {
                speed = SprintSpeed;
            }
            return speed * CurrentWeapon().Data.MoveMultiplier;
        }

        public float HorizontalSpeed()
        {
            return new Vector2(Velocity.x, Velocity.z).magnitude;
        }

        public bool CanStand()
        {
            if (!IsCrouching)
            {
                return true;
            }
            Vector3 bottom = transform.position + Vector3.up * (Radius + 0.1f);
            Vector3 top = transform.position + Vector3.up * (StandHeight - Radius);
            return !Physics.CheckCapsule(bottom, top, Radius * 0.95f, Game.MaskWorld, QueryTriggerInteraction.Ignore);
        }

        public void ApplyHeight()
        {
            Controller.height = CurrentHeight;
            Controller.center = new Vector3(0f, CurrentHeight * 0.5f + Controller.skinWidth, 0f);
        }

        public void SetHeightDirect(float height)
        {
            CurrentHeight = height;
            ApplyHeight();
        }
    }
}
