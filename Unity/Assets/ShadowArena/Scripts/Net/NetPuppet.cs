using System.Collections.Generic;
using UnityEngine;

namespace ShadowArena
{
    public class NetPuppet : Combatant
    {
        const float BufferTime = 1f;
        const int MaxRemoteShotsPerUpdate = 3;

        public string PeerId = "";
        public float RemoteYaw;
        public float RemotePitch;
        public int ShotsFired;

        class StateSample
        {
            public float Time;
            public Vector3 Position;
            public float Yaw;
            public float Pitch;
            public float Height;
            public float Speed;
            public bool OnFloor;
        }

        readonly List<StateSample> states = new List<StateSample>();
        int shotsShown;
        float moveSpeed;
        bool onFloor = true;

        public void PushState(float time, Vector3 position, float yaw, float pitch, float height, float speed, bool floor)
        {
            StateSample sample = new StateSample();
            sample.Time = time;
            sample.Position = position;
            sample.Yaw = yaw;
            sample.Pitch = pitch;
            sample.Height = height;
            sample.Speed = speed;
            sample.OnFloor = floor;
            states.Add(sample);
            while (states.Count > 2 && states[0].Time < time - BufferTime)
            {
                states.RemoveAt(0);
            }
        }

        public Vector3 LastStatePosition(Vector3 fallback)
        {
            if (states.Count == 0)
            {
                return fallback;
            }
            return states[states.Count - 1].Position;
        }

        public void SyncShots(int shots)
        {
            if (ShotsFired == 0 && shotsShown == 0)
            {
                shotsShown = shots;
            }
            ShotsFired = shots;
        }

        public override void Respawn(Vector3 position, float yawDegrees)
        {
            base.Respawn(position, yawDegrees);
            states.Clear();
            RemoteYaw = yawDegrees * Mathf.Deg2Rad;
        }

        public void SnapTo(Vector3 position, float yawRadians)
        {
            states.Clear();
            Teleport(position);
            transform.rotation = Quaternion.Euler(0f, yawRadians * Mathf.Rad2Deg, 0f);
            RemoteYaw = yawRadians;
        }

        public override Vector3 ShotDirection()
        {
            return new Vector3(Mathf.Sin(RemoteYaw) * Mathf.Cos(RemotePitch), Mathf.Sin(RemotePitch), Mathf.Cos(RemoteYaw) * Mathf.Cos(RemotePitch));
        }

        public override float AimYaw()
        {
            return RemoteYaw;
        }

        public override float AimPitch()
        {
            return RemotePitch;
        }

        void Update()
        {
            if (Weapons.Count == 0)
            {
                return;
            }
            float delta = Time.deltaTime;
            if (Net.IsHost())
            {
                UpdateCommon(delta);
            }
            if (Game.Match == null || Game.Match.Network == null)
            {
                return;
            }
            if (Alive)
            {
                Sample(Game.Match.Network.PuppetRenderTime());
            }
            if (ShotsFired > shotsShown)
            {
                int count = Mathf.Min(ShotsFired - shotsShown, MaxRemoteShotsPerUpdate);
                shotsShown = ShotsFired;
                for (int i = 0; i < count; i++)
                {
                    PlayShotEffects();
                }
            }
            float speed = 0f;
            if (Alive)
            {
                speed = moveSpeed;
            }
            Velocity = transform.forward * moveSpeed;
            Visual.Animate(delta, speed, CurrentHeight, RemotePitch, onFloor);
        }

        void Sample(float renderTime)
        {
            if (states.Count == 0)
            {
                return;
            }
            StateSample a = states[0];
            StateSample b = states[0];
            for (int i = states.Count - 1; i >= 0; i--)
            {
                if (states[i].Time <= renderTime)
                {
                    a = states[i];
                    b = states[Mathf.Min(i + 1, states.Count - 1)];
                    break;
                }
            }
            float span = b.Time - a.Time;
            float weight = 0f;
            if (span > 0.0001f)
            {
                weight = Mathf.Clamp01((renderTime - a.Time) / span);
            }
            Vector3 target = Vector3.Lerp(a.Position, b.Position, weight);
            if (Vector3.Distance(transform.position, target) > 6f)
            {
                Teleport(target);
            }
            else
            {
                transform.position = target;
            }
            RemoteYaw = Mathf.LerpAngle(a.Yaw * Mathf.Rad2Deg, b.Yaw * Mathf.Rad2Deg, weight) * Mathf.Deg2Rad;
            RemotePitch = Mathf.Lerp(a.Pitch, b.Pitch, weight);
            transform.rotation = Quaternion.Euler(0f, RemoteYaw * Mathf.Rad2Deg, 0f);
            float height = Mathf.Lerp(a.Height, b.Height, weight);
            if (!Mathf.Approximately(height, CurrentHeight))
            {
                SetHeightDirect(height);
            }
            moveSpeed = Mathf.Lerp(a.Speed, b.Speed, weight);
            onFloor = b.OnFloor;
            SetGrounded(onFloor);
            IsCrouching = CurrentHeight < 1.5f;
        }

        void PlayShotEffects()
        {
            if (Game.Effects == null)
            {
                return;
            }
            WeaponData data = CurrentWeapon().Data;
            Vector3 muzzle = MuzzlePosition();
            Vector3 aim = ShotDirection();
            if (data.Suppressed)
            {
                Sfx.PlayAt("shot_suppressed", muzzle, -4f, Random.Range(0.95f, 1.05f));
            }
            else
            {
                Sfx.PlayAt(data.Sound, muzzle, 0f, Random.Range(0.96f, 1.04f));
                Game.Effects.MuzzleFlash(muzzle, aim);
            }
            Vector3 end = EyePosition() + aim * Mathf.Min(data.MaxRange, 120f);
            BulletManager.ShotHit hit = BulletManager.Cast(EyePosition(), end, this);
            if (hit.Hit)
            {
                end = hit.Point;
            }
            Game.Effects.Tracer(muzzle, end);
        }
    }
}
