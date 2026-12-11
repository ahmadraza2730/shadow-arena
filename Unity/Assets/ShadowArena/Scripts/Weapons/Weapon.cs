using UnityEngine;

namespace ShadowArena
{
    public class Weapon
    {
        public WeaponData Data;
        public Combatant Holder;
        public int Ammo;
        public bool IsReloading;
        public int ModeIndex;
        public float Bloom;

        public System.Action<Vector2> RecoilKick;

        float cooldown;
        float reloadLeft;
        int burstLeft;
        int shotIndex;
        float sinceShot = 10f;
        bool triggerBefore;
        float emptyClickCooldown;

        public Weapon(WeaponData data, Combatant holder)
        {
            Data = data;
            Holder = holder;
            Ammo = data.MagazineSize;
        }

        public int FireMode()
        {
            return Data.FireModes[ModeIndex];
        }

        public void CycleFireMode()
        {
            if (Data.FireModes.Count < 2)
            {
                return;
            }
            ModeIndex = (ModeIndex + 1) % Data.FireModes.Count;
            Sfx.PlayAt("switch", Holder.transform.position, -8f, 1.3f);
        }

        public float ReloadProgress()
        {
            if (!IsReloading)
            {
                return 0f;
            }
            return 1f - reloadLeft / Data.ReloadTime;
        }

        public float TimeSinceShot()
        {
            return sinceShot;
        }

        public void Refill()
        {
            Ammo = Data.MagazineSize;
            IsReloading = false;
            burstLeft = 0;
            cooldown = 0f;
            Bloom = 0f;
        }

        public void StartReload()
        {
            if (IsReloading || Ammo >= Data.MagazineSize)
            {
                return;
            }
            IsReloading = true;
            reloadLeft = Data.ReloadTime;
            burstLeft = 0;
            Sfx.PlayAt("reload", Holder.transform.position, -6f);
        }

        public void Holster()
        {
            IsReloading = false;
            burstLeft = 0;
            triggerBefore = false;
        }

        public void Tick(float delta, bool trigger)
        {
            cooldown = Mathf.Max(cooldown - delta, 0f);
            emptyClickCooldown = Mathf.Max(emptyClickCooldown - delta, 0f);
            sinceShot += delta;
            Bloom = Mathf.MoveTowards(Bloom, 0f, Mathf.Max(Data.Bloom, 0.05f) * 5f * delta);
            if (sinceShot > 0.3f)
            {
                shotIndex = 0;
            }
            if (IsReloading)
            {
                reloadLeft -= delta;
                if (reloadLeft <= 0f)
                {
                    IsReloading = false;
                    Ammo = Data.MagazineSize;
                }
                triggerBefore = trigger;
                return;
            }
            if (burstLeft > 0)
            {
                if (cooldown <= 0f)
                {
                    burstLeft -= 1;
                    Shoot();
                }
            }
            else if (trigger && cooldown <= 0f)
            {
                bool freshPress = !triggerBefore;
                int mode = FireMode();
                if (mode == WeaponData.ModeAuto)
                {
                    Shoot();
                }
                else if (mode == WeaponData.ModeBurst)
                {
                    if (freshPress)
                    {
                        burstLeft = 2;
                        Shoot();
                    }
                }
                else if (freshPress)
                {
                    Shoot();
                }
            }
            triggerBefore = trigger;
        }

        public float CurrentSpread()
        {
            float aim = Holder.AimAmount;
            float spread = Mathf.Lerp(Data.HipSpread, Data.AimSpread, aim);
            spread += Bloom * (1f - 0.5f * aim);
            float speed = Holder.HorizontalSpeed();
            spread += Data.MoveSpread * Mathf.Clamp(speed / 5f, 0f, 1.5f) * (1f - 0.5f * aim);
            if (!Holder.IsGrounded())
            {
                spread += 3f;
            }
            if (Holder.IsCrouching)
            {
                spread *= 0.8f;
            }
            return spread;
        }

        void Shoot()
        {
            if (Ammo <= 0)
            {
                burstLeft = 0;
                if (emptyClickCooldown <= 0f)
                {
                    emptyClickCooldown = 0.25f;
                    Sfx.PlayAt("empty", Holder.transform.position, -6f);
                }
                StartReload();
                return;
            }
            Ammo -= 1;
            cooldown = Data.ShotInterval();
            if (FireMode() == WeaponData.ModeBurst)
            {
                if (burstLeft > 0)
                {
                    cooldown = Data.ShotInterval() * 0.75f;
                }
                else
                {
                    cooldown = Data.ShotInterval() * 2.2f;
                }
            }
            Vector3 origin = Holder.ShotOrigin();
            Vector3 aim = Holder.ShotDirection();
            float spread = CurrentSpread() * Mathf.Deg2Rad;
            for (int i = 0; i < Data.Pellets; i++)
            {
                if (Game.Bullets != null)
                {
                    Game.Bullets.Fire(Holder, Data, origin, SpreadDirection(aim, spread));
                }
            }
            Vector3 muzzle = Holder.MuzzlePosition();
            if (Data.Suppressed)
            {
                Sfx.PlayAt("shot_suppressed", muzzle, -4f, Random.Range(0.95f, 1.05f));
            }
            else
            {
                Sfx.PlayAt(Data.Sound, muzzle, 0f, Random.Range(0.96f, 1.04f));
                if (Game.Effects != null)
                {
                    Game.Effects.MuzzleFlash(muzzle, aim);
                }
            }
            if (Game.Effects != null)
            {
                Game.Effects.EjectCasing(muzzle - aim * Data.ModelLength * 0.6f, aim);
            }
            if (FireMode() == WeaponData.ModeBolt)
            {
                Sfx.PlayAt("bolt", Holder.transform.position, -8f);
            }
            Vector2 kick = Data.RecoilAt(shotIndex);
            kick.y += Random.Range(-Data.RecoilRandom, Data.RecoilRandom);
            if (Holder.IsCrouching)
            {
                kick *= 0.8f;
            }
            if (RecoilKick != null)
            {
                RecoilKick(kick);
            }
            shotIndex += 1;
            sinceShot = 0f;
            Bloom += Data.Bloom;
            Holder.OnWeaponFired(this);
            if (Ammo <= 0)
            {
                StartReload();
            }
        }

        public static Vector3 SpreadDirection(Vector3 aim, float spread)
        {
            if (spread <= 0f)
            {
                return aim;
            }
            Vector3 right = Vector3.Cross(aim, Vector3.up);
            if (right.sqrMagnitude < 0.0001f)
            {
                right = Vector3.right;
            }
            right.Normalize();
            Vector3 up = Vector3.Cross(right, aim).normalized;
            float angle = Random.value * Mathf.PI * 2f;
            float radius = Mathf.Tan(spread) * Mathf.Sqrt(Random.value);
            return (aim + right * Mathf.Cos(angle) * radius + up * Mathf.Sin(angle) * radius).normalized;
        }
    }
}
