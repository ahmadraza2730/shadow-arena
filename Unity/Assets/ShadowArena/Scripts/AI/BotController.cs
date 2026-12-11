using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ShadowArena
{
    public class BotController : Combatant
    {
        const int StateAdvance = 0;
        const int StateHold = 1;
        const int StateEngage = 2;
        const int StateHunt = 3;
        const int StateCover = 4;
        const float ViewConeDot = 0.3f;

        class Skill
        {
            public float Reaction;
            public float Error;
            public float Turn;
            public float Settle;
            public float View;
        }

        static readonly Skill[] Skills = new Skill[]
        {
            new Skill { Reaction = 0.65f, Error = 5.5f, Turn = 190f, Settle = 1.4f, View = 70f },
            new Skill { Reaction = 0.38f, Error = 3.2f, Turn = 280f, Settle = 0.9f, View = 90f },
            new Skill { Reaction = 0.22f, Error = 1.7f, Turn = 400f, Settle = 0.55f, View = 110f },
        };

        public TdmMatch MatchRef;
        public string Role = "assault";
        public int State = StateAdvance;
        public Combatant Target;

        Skill skill = Skills[1];
        float yaw;
        float pitch;
        Vector3 goal;
        bool hasGoal;
        readonly List<Vector3> path = new List<Vector3>();
        int pathIndex;
        float repathLeft;
        NavMeshPath navPath;
        float thinkLeft;
        bool targetVisible;
        float reactionLeft;
        float timeOnTarget;
        Vector2 aimError;
        bool aimHead;
        Vector3 lastSeen;
        float sinceSeen = 100f;
        float strafeSign = 1f;
        float strafeLeft;
        float burstLeft = 0.5f;
        float pauseLeft;
        float tapLeft;
        float stuckTime;
        float holdLeft;
        float stateTime;
        bool trigger;
        bool wantJump;
        float scanPhase;

        protected override void Awake()
        {
            base.Awake();
            IsBot = true;
            navPath = new NavMeshPath();
            Damaged += OnDamaged;
            Respawned += OnRespawned;
            scanPhase = Random.value * Mathf.PI * 2f;
        }

        public void SetupBot(TdmMatch match, int difficulty)
        {
            MatchRef = match;
            skill = Skills[Mathf.Clamp(difficulty, 0, 2)];
            string category = Weapons[0].Data.Category;
            if (category == "sniper")
            {
                Role = "sniper";
            }
            else if (category == "smg" || category == "shotgun")
            {
                Role = "flank";
            }
            else
            {
                Role = "assault";
            }
        }

        public override Vector3 ShotDirection()
        {
            float yawRadians = yaw * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(yawRadians) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yawRadians) * Mathf.Cos(pitch));
        }

        public override float AimPitch()
        {
            return pitch;
        }

        public override float AimYaw()
        {
            return yaw * Mathf.Deg2Rad;
        }

        public void Hear(Vector3 position)
        {
            if (Target == null && Alive)
            {
                lastSeen = position;
                sinceSeen = 0f;
            }
        }

        public override void OnWeaponFired(Weapon weapon)
        {
            base.OnWeaponFired(weapon);
            timeOnTarget = Mathf.Max(timeOnTarget - 0.07f, 0f);
        }

        void Update()
        {
            float delta = Time.deltaTime;
            if (delta <= 0f || Weapons.Count == 0)
            {
                return;
            }
            UpdateCommon(delta);
            if (!Alive)
            {
                return;
            }
            if (MatchRef == null || !MatchRef.IsPlaying())
            {
                trigger = false;
                MoveCharacter(delta, Vector3.zero, false);
                Visual.Animate(delta, 0f, CurrentHeight, 0f, true);
                return;
            }
            sinceSeen += delta;
            stateTime += delta;
            thinkLeft -= delta;
            if (thinkLeft <= 0f)
            {
                thinkLeft = Random.Range(0.13f, 0.2f);
                Think();
            }
            Vector3 wish = Steer(delta);
            Aim(delta);
            FireControl(delta);
            MoveCharacter(delta, wish, wantJump);
            wantJump = false;
            CurrentWeapon().Tick(delta, trigger);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Visual.Animate(delta, HorizontalSpeed(), CurrentHeight, pitch, grounded);
        }

        void Think()
        {
            Combatant seen = FindVisibleEnemy();
            if (seen != null)
            {
                if (seen != Target)
                {
                    reactionLeft = skill.Reaction * Random.Range(0.8f, 1.3f);
                    timeOnTarget = 0f;
                    aimError = new Vector2(Random.Range(-skill.Error, skill.Error), Random.Range(-skill.Error, skill.Error) * 0.6f);
                    float headChance = 0.15f;
                    if (Role == "sniper")
                    {
                        headChance = 0.35f;
                    }
                    aimHead = Random.value < headChance;
                }
                Target = seen;
                targetVisible = true;
                lastSeen = seen.transform.position;
                sinceSeen = 0f;
                MatchRef.ReportEnemy(Team, seen);
            }
            else
            {
                Target = null;
                targetVisible = false;
            }
            ManageWeapons();
            Weapon weapon = CurrentWeapon();
            if (Target != null)
            {
                bool inTrouble = Health < 35f || (weapon.IsReloading && weapon.Ammo == 0);
                if (inTrouble && State != StateCover && FindCover(Target))
                {
                    SetState(StateCover);
                }
                else if (State != StateCover)
                {
                    SetState(StateEngage);
                }
                else if (stateTime > 5f || (Health > 60f && !weapon.IsReloading))
                {
                    SetState(StateEngage);
                }
            }
            else if (State == StateCover)
            {
                if (stateTime > 4f || (Health > 60f && !weapon.IsReloading))
                {
                    PickObjective();
                }
            }
            else if (sinceSeen < 5f)
            {
                SetState(StateHunt);
                SetGoal(lastSeen);
            }
            else
            {
                Vector3 intel;
                bool hasIntel = MatchRef.NearestIntel(Team, transform.position, out intel);
                if (hasIntel && Role != "sniper" && State != StateHold)
                {
                    SetState(StateHunt);
                    SetGoal(intel);
                }
                else if (State == StateEngage || State == StateHunt || !hasGoal)
                {
                    PickObjective();
                }
            }
        }

        Combatant FindVisibleEnemy()
        {
            Combatant best = null;
            float bestDistance = skill.View;
            Vector3 eye = EyePosition();
            float yawRadians = yaw * Mathf.Deg2Rad;
            Vector3 facing = new Vector3(Mathf.Sin(yawRadians), 0f, Mathf.Cos(yawRadians));
            foreach (Combatant enemy in MatchRef.EnemiesOf(Team))
            {
                if (!enemy.Alive)
                {
                    continue;
                }
                Vector3 offset = enemy.ChestPosition() - eye;
                float distance = offset.magnitude;
                if (distance >= bestDistance)
                {
                    continue;
                }
                if (distance > 7f && enemy != Target && Vector3.Dot(facing, offset / distance) < ViewConeDot)
                {
                    continue;
                }
                if (!HasLineOfSight(eye, enemy))
                {
                    continue;
                }
                best = enemy;
                bestDistance = distance;
            }
            return best;
        }

        bool HasLineOfSight(Vector3 eye, Combatant enemy)
        {
            if (!Physics.Linecast(eye, enemy.HeadPosition(), Game.MaskWorld, QueryTriggerInteraction.Ignore))
            {
                return true;
            }
            return !Physics.Linecast(eye, enemy.ChestPosition(), Game.MaskWorld, QueryTriggerInteraction.Ignore);
        }

        void ManageWeapons()
        {
            Weapon weapon = CurrentWeapon();
            if (Target != null)
            {
                float distance = Vector3.Distance(transform.position, Target.transform.position);
                if (WeaponIndex == 0 && weapon.Ammo == 0 && distance < 15f && Weapons[1].Ammo > 0)
                {
                    Equip(1);
                }
            }
            else
            {
                if (WeaponIndex == 1 && sinceSeen > 1.5f)
                {
                    Equip(0);
                }
                else if (weapon.Ammo < weapon.Data.MagazineSize * 0.5f && sinceSeen > 1.5f)
                {
                    weapon.StartReload();
                }
            }
        }

        void SetState(int newState)
        {
            if (newState != State)
            {
                State = newState;
                stateTime = 0f;
            }
        }

        void SetGoal(Vector3 point)
        {
            point = MatchRef.KeepOutOfEnemySpawn(Team, point);
            if (hasGoal && (goal - point).sqrMagnitude < 1f)
            {
                return;
            }
            bool farMove = !hasGoal || (goal - point).sqrMagnitude > 16f || path.Count == 0;
            goal = point;
            hasGoal = true;
            if (farMove)
            {
                Repath();
            }
            else
            {
                repathLeft = Mathf.Min(repathLeft, 0.3f);
            }
        }

        void Repath()
        {
            path.Clear();
            pathIndex = 0;
            repathLeft = 1.5f;
            NavMeshHit startHit;
            NavMeshHit endHit;
            if (!NavMesh.SamplePosition(transform.position, out startHit, 2f, NavMesh.AllAreas))
            {
                path.Add(goal);
                return;
            }
            if (!NavMesh.SamplePosition(goal, out endHit, 3f, NavMesh.AllAreas))
            {
                path.Add(goal);
                return;
            }
            if (NavMesh.CalculatePath(startHit.position, endHit.position, NavMesh.AllAreas, navPath) && navPath.corners.Length > 0)
            {
                path.AddRange(navPath.corners);
                pathIndex = 1;
                if (path.Count == 1)
                {
                    pathIndex = 0;
                }
            }
            else
            {
                path.Add(goal);
            }
        }

        bool NavigationFinished()
        {
            return !hasGoal || pathIndex >= path.Count;
        }

        Vector3 PathDirection()
        {
            if (NavigationFinished())
            {
                return Vector3.zero;
            }
            Vector3 next = path[pathIndex];
            Vector3 direction = next - transform.position;
            direction.y = 0f;
            float desired = 0.8f;
            if (pathIndex == path.Count - 1)
            {
                desired = 1.5f;
            }
            if (direction.magnitude < desired)
            {
                pathIndex += 1;
                if (NavigationFinished())
                {
                    return Vector3.zero;
                }
                next = path[pathIndex];
                direction = next - transform.position;
                direction.y = 0f;
            }
            if (direction.sqrMagnitude < 0.0001f)
            {
                return Vector3.zero;
            }
            return direction.normalized;
        }

        void PickObjective()
        {
            SetState(StateAdvance);
            stuckTime = 0f;
            if (Role == "sniper")
            {
                SetGoal(MatchRef.RandomSniperSpot(Team));
            }
            else
            {
                SetGoal(MatchRef.RandomHotspot(Team, Role));
            }
        }

        bool FindCover(Combatant threat)
        {
            Vector3 threatEye = threat.EyePosition();
            Vector3 best = Vector3.zero;
            float bestDistance = 16f;
            foreach (Vector3 point in MatchRef.CoverPoints)
            {
                float distance = Vector3.Distance(transform.position, point);
                if (distance >= bestDistance)
                {
                    continue;
                }
                if (!Physics.Linecast(point + Vector3.up * 0.9f, threatEye, Game.MaskWorld, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }
                best = point;
                bestDistance = distance;
            }
            if (bestDistance >= 16f)
            {
                return false;
            }
            SetGoal(best);
            return true;
        }

        Vector3 Steer(float delta)
        {
            IsSprinting = false;
            IsAiming = false;
            Vector3 wish = Vector3.zero;
            repathLeft -= delta;
            if (hasGoal && repathLeft <= 0f && State != StateEngage)
            {
                Repath();
            }
            if (State == StateEngage)
            {
                if (Target == null)
                {
                    return wish;
                }
                Vector3 toTarget = Target.transform.position - transform.position;
                toTarget.y = 0f;
                float distance = toTarget.magnitude;
                Vector3 forward = toTarget / Mathf.Max(distance, 0.01f);
                Vector2 rangePreference = PreferredRange(CurrentWeapon().Data.Category);
                strafeLeft -= delta;
                if (strafeLeft <= 0f)
                {
                    strafeSign = 1f;
                    if (Random.value < 0.5f)
                    {
                        strafeSign = -1f;
                    }
                    strafeLeft = Random.Range(0.5f, 1.4f);
                }
                wish = Vector3.Cross(forward, Vector3.up) * strafeSign * 0.8f;
                if (distance > rangePreference.y)
                {
                    SetGoal(Target.transform.position);
                    if (repathLeft <= 0f)
                    {
                        Repath();
                    }
                    wish += PathDirection();
                }
                else if (distance < rangePreference.x)
                {
                    wish -= forward;
                }
                IsAiming = distance > 9f;
                bool steady = Role == "sniper" || (distance > 28f && CurrentWeapon().Data.Category == "ar");
                IsCrouching = steady;
                if (Role == "sniper")
                {
                    wish *= 0.15f;
                }
            }
            else if (State == StateHunt || State == StateAdvance)
            {
                ReleaseCrouch();
                wish = PathDirection();
                float remaining = Vector3.Distance(transform.position, goal);
                IsSprinting = remaining > 10f && State == StateAdvance;
                if (NavigationFinished() || remaining < 1.6f)
                {
                    if (State == StateAdvance)
                    {
                        SetState(StateHold);
                        if (Role == "sniper")
                        {
                            holdLeft = Random.Range(9f, 16f);
                        }
                        else
                        {
                            holdLeft = Random.Range(1f, 3f);
                        }
                    }
                    else
                    {
                        sinceSeen = 100f;
                    }
                    wish = Vector3.zero;
                }
            }
            else if (State == StateCover)
            {
                wish = PathDirection();
                IsSprinting = true;
                if (NavigationFinished() || Vector3.Distance(transform.position, goal) < 1.2f)
                {
                    wish = Vector3.zero;
                    IsSprinting = false;
                    IsCrouching = true;
                    CurrentWeapon().StartReload();
                }
            }
            else if (State == StateHold)
            {
                IsCrouching = Role == "sniper";
                IsAiming = Role == "sniper";
                holdLeft -= delta;
                if (holdLeft <= 0f)
                {
                    PickObjective();
                }
            }
            if (wish.sqrMagnitude > 0.001f)
            {
                wish.Normalize();
                if (HorizontalSpeed() < 0.5f)
                {
                    stuckTime += delta;
                    if (stuckTime > 0.6f)
                    {
                        wantJump = true;
                    }
                    if (stuckTime > 2.5f)
                    {
                        PickObjective();
                    }
                }
                else
                {
                    stuckTime = 0f;
                }
            }
            return wish;
        }

        static Vector2 PreferredRange(string category)
        {
            if (category == "shotgun")
            {
                return new Vector2(3f, 9f);
            }
            if (category == "smg")
            {
                return new Vector2(5f, 16f);
            }
            if (category == "pistol")
            {
                return new Vector2(5f, 15f);
            }
            if (category == "ar")
            {
                return new Vector2(10f, 35f);
            }
            if (category == "sniper")
            {
                return new Vector2(25f, 90f);
            }
            return new Vector2(8f, 30f);
        }

        void ReleaseCrouch()
        {
            if (IsCrouching && CanStand())
            {
                IsCrouching = false;
            }
        }

        void Aim(float delta)
        {
            float desiredYaw = yaw;
            float desiredPitch = 0f;
            if (Target != null && targetVisible)
            {
                timeOnTarget += delta;
                Vector3 eye = EyePosition();
                Vector3 point = Target.ChestPosition();
                if (aimHead)
                {
                    point = Target.HeadPosition();
                }
                float distance = Vector3.Distance(eye, point);
                point += Target.Velocity * (distance / CurrentWeapon().Data.BulletSpeed);
                Vector3 direction = (point - eye).normalized;
                desiredYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                desiredPitch = Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f));
                float settle = 0.22f + 0.78f * Mathf.Exp(-timeOnTarget / skill.Settle);
                desiredYaw += aimError.x * settle;
                desiredPitch += aimError.y * settle * Mathf.Deg2Rad;
            }
            else if (State == StateHold)
            {
                scanPhase += delta * 0.7f;
                desiredYaw = MatchRef.WatchYaw(Team, transform.position) + Mathf.Sin(scanPhase) * 0.6f * Mathf.Rad2Deg;
            }
            else if (sinceSeen < 3f && State == StateHunt && HorizontalSpeed() < 0.5f)
            {
                Vector3 offset = lastSeen - transform.position;
                desiredYaw = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
            }
            else if (HorizontalSpeed() > 0.5f)
            {
                desiredYaw = Mathf.Atan2(Velocity.x, Velocity.z) * Mathf.Rad2Deg;
            }
            float turn = skill.Turn * delta;
            yaw = Mathf.MoveTowardsAngle(yaw, desiredYaw, turn);
            pitch = Mathf.MoveTowards(pitch, desiredPitch, turn * Mathf.Deg2Rad);
        }

        void FireControl(float delta)
        {
            trigger = false;
            if (Target == null || !targetVisible)
            {
                return;
            }
            reactionLeft -= delta;
            if (reactionLeft > 0f)
            {
                return;
            }
            Weapon weapon = CurrentWeapon();
            if (weapon.IsReloading)
            {
                return;
            }
            Vector3 toTarget = Target.ChestPosition() - EyePosition();
            float distance = toTarget.magnitude;
            float tolerance = 3f + Mathf.Atan(0.45f / Mathf.Max(distance, 1f)) * Mathf.Rad2Deg;
            if (Vector3.Angle(ShotDirection(), toTarget) > tolerance)
            {
                return;
            }
            if (weapon.FireMode() == WeaponData.ModeAuto)
            {
                if (pauseLeft > 0f)
                {
                    pauseLeft -= delta;
                    return;
                }
                trigger = true;
                burstLeft -= delta;
                if (burstLeft <= 0f)
                {
                    pauseLeft = Random.Range(0.15f, 0.45f);
                    if (distance > 30f)
                    {
                        burstLeft = Random.Range(0.25f, 0.5f);
                    }
                    else
                    {
                        burstLeft = Random.Range(0.4f, 1f);
                    }
                }
            }
            else
            {
                tapLeft -= delta;
                if (tapLeft <= 0f)
                {
                    trigger = true;
                    tapLeft = weapon.Data.ShotInterval() + Random.Range(0.06f, 0.25f);
                }
            }
        }

        void OnDamaged(float amount, Combatant attacker, bool headshot)
        {
            if (Target == null && attacker != null && attacker.Alive)
            {
                lastSeen = attacker.transform.position;
                sinceSeen = 0f;
            }
        }

        void OnRespawned()
        {
            Target = null;
            targetVisible = false;
            hasGoal = false;
            path.Clear();
            sinceSeen = 100f;
            yaw = transform.eulerAngles.y;
            pitch = 0f;
            SetState(StateAdvance);
            thinkLeft = Random.Range(0f, 0.2f);
        }
    }
}
