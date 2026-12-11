using System.Collections.Generic;
using UnityEngine;

namespace ShadowArena
{
    public class BulletManager : MonoBehaviour
    {
        const float BulletGravity = 9.8f;

        class Bullet
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public Combatant Shooter;
            public WeaponData Data;
            public float Travelled;
            public bool VisualOnly;
        }

        public struct ShotHit
        {
            public bool Hit;
            public Vector3 Point;
            public Vector3 Normal;
            public Collider Collider;
            public Combatant Victim;
        }

        readonly List<Bullet> bullets = new List<Bullet>();
        static readonly RaycastHit[] hitBuffer = new RaycastHit[16];

        public void Fire(Combatant shooter, WeaponData data, Vector3 origin, Vector3 direction)
        {
            bool visualOnly = Net.IsClient();
            if (visualOnly && Game.Match != null && shooter == Game.Match.Player && Game.Match.Network != null)
            {
                Game.Match.Network.QueueShot(shooter.WeaponIndex, origin, direction);
            }
            if (data.Projectile)
            {
                Bullet bullet = new Bullet();
                bullet.Position = origin;
                bullet.Velocity = direction * data.BulletSpeed;
                bullet.Shooter = shooter;
                bullet.Data = data;
                bullet.VisualOnly = visualOnly;
                bullets.Add(bullet);
                return;
            }
            Vector3 end = origin + direction * data.MaxRange;
            ShotHit hit = Cast(origin, end, shooter);
            Vector3 tracerFrom = shooter.MuzzlePosition();
            if (!hit.Hit)
            {
                Game.Effects.Tracer(tracerFrom, end);
            }
            else
            {
                Game.Effects.Tracer(tracerFrom, hit.Point);
                ResolveHit(hit, shooter, data, Vector3.Distance(origin, hit.Point), direction, visualOnly);
            }
        }

        void FixedUpdate()
        {
            float delta = Time.fixedDeltaTime;
            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                Bullet bullet = bullets[i];
                Vector3 from = bullet.Position;
                Vector3 velocity = bullet.Velocity;
                Vector3 to = from + velocity * delta;
                velocity.y -= BulletGravity * bullet.Data.DropScale * delta;
                bool finished = false;
                if (bullet.Shooter == null)
                {
                    finished = true;
                }
                else
                {
                    ShotHit hit = Cast(from, to, bullet.Shooter);
                    if (hit.Hit)
                    {
                        float distance = bullet.Travelled + Vector3.Distance(from, hit.Point);
                        Game.Effects.Tracer(from, hit.Point);
                        ResolveHit(hit, bullet.Shooter, bullet.Data, distance, velocity.normalized, bullet.VisualOnly);
                        finished = true;
                    }
                    else
                    {
                        Game.Effects.Tracer(from, to);
                        bullet.Travelled += Vector3.Distance(from, to);
                        bullet.Position = to;
                        bullet.Velocity = velocity;
                        if (bullet.Travelled > bullet.Data.MaxRange)
                        {
                            finished = true;
                        }
                    }
                }
                if (finished)
                {
                    bullets.RemoveAt(i);
                }
            }
        }

        public static ShotHit Cast(Vector3 from, Vector3 to, Combatant shooter)
        {
            ShotHit result = new ShotHit();
            Vector3 offset = to - from;
            float distance = offset.magnitude;
            if (distance < 0.0001f)
            {
                return result;
            }
            int count = Physics.RaycastNonAlloc(from, offset / distance, hitBuffer, distance, Game.MaskShots, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hitBuffer[i];
                if (hit.distance >= best)
                {
                    continue;
                }
                Combatant victim = hit.collider.GetComponent<Combatant>();
                if (victim != null)
                {
                    if (victim == shooter || !victim.Alive)
                    {
                        continue;
                    }
                    if (shooter != null && victim.Team == shooter.Team)
                    {
                        continue;
                    }
                }
                best = hit.distance;
                result.Hit = true;
                result.Point = hit.point;
                result.Normal = hit.normal;
                result.Collider = hit.collider;
                result.Victim = victim;
            }
            return result;
        }

        void ResolveHit(ShotHit hit, Combatant shooter, WeaponData data, float distance, Vector3 direction, bool visualOnly)
        {
            if (hit.Victim != null)
            {
                if (!visualOnly)
                {
                    bool headshot = hit.Victim.IsHeadHit(hit.Point);
                    float amount = data.DamageAt(distance);
                    if (headshot)
                    {
                        amount *= data.HeadshotMultiplier;
                    }
                    hit.Victim.ApplyDamage(amount, shooter, data, headshot);
                }
                Game.Effects.Impact("blood", hit.Point, -direction, false);
                return;
            }
            string surface = "concrete";
            SurfaceTag tag = hit.Collider.GetComponent<SurfaceTag>();
            if (tag != null)
            {
                surface = tag.Surface;
            }
            Game.Effects.Impact(surface, hit.Point, hit.Normal, true);
        }
    }
}
