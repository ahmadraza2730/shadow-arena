using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ShadowArena
{
    public delegate void KillFeedHandler(Combatant killer, Combatant victim, WeaponData weapon, bool headshot);

    public class TdmMatch : MonoBehaviour
    {
        public const int StateLoading = 0;
        public const int StateCountdown = 1;
        public const int StatePlaying = 2;
        public const int StateEnded = 3;
        public const int TeamSize = 4;
        public const int KillLimit = 40;
        public const float TimeLimit = 600f;
        public const float RespawnDelay = 1.5f;
        public const float CountdownTime = 3f;
        public const float IntelLifetime = 6f;
        public const float SpawnLine = 39f;
        static readonly string[] BotNames = new string[] { "Bilal", "Hamza", "Usman", "Zain", "Saad", "Faizan", "Haris", "Danish", "Taimoor", "Rehan" };

        public int State = StateLoading;
        public int[] Scores = new int[] { 0, 0 };
        public float TimeLeft = TimeLimit;
        public float CountdownLeft = CountdownTime;
        public int Winner = -1;
        public List<Combatant> Combatants = new List<Combatant>();
        public PlayerController Player;
        public NetMatch Network;
        public Dictionary<int, int> ShotsFired = new Dictionary<int, int>();
        public int MyNetId = -1;
        public List<Vector3> CoverPoints = new List<Vector3>();
        public List<Vector3> Hotspots = new List<Vector3>();

        public event KillFeedHandler KillFeed;
        public event System.Action ScoreChanged;
        public event System.Action<int> StateChanged;

        readonly List<Combatant>[] teams = new List<Combatant>[] { new List<Combatant>(), new List<Combatant>() };
        ArenaBuilder arena;
        ArenaEnvironment environment;
        Hud hud;
        GameObject joinScreen;
        float clock;
        int nextNetId = 1;
        readonly Dictionary<int, Combatant> byId = new Dictionary<int, Combatant>();
        readonly Dictionary<string, WeaponData> killWeapons = new Dictionary<string, WeaponData>();

        class RespawnEntry
        {
            public Combatant Who;
            public float Time;
        }

        class Intel
        {
            public Vector3 Position;
            public float Time;
        }

        readonly List<RespawnEntry> respawnQueue = new List<RespawnEntry>();
        readonly Dictionary<int, Intel>[] intel = new Dictionary<int, Intel>[] { new Dictionary<int, Intel>(), new Dictionary<int, Intel>() };

        void Start()
        {
            Game.Match = this;
            StartCoroutine(Load());
        }

        IEnumerator Load()
        {
            GameObject bulletsObject = new GameObject("Bullets");
            bulletsObject.transform.SetParent(transform, false);
            Game.Bullets = bulletsObject.AddComponent<BulletManager>();
            GameObject vfxObject = new GameObject("Vfx");
            vfxObject.transform.SetParent(transform, false);
            Game.Effects = vfxObject.AddComponent<Vfx>();
            if (Net.IsOnline())
            {
                Network = gameObject.AddComponent<NetMatch>();
                Network.Setup(this);
                Net.Instance.RoomLeft += OnRoomLeft;
            }
            GameObject arenaObject = new GameObject("Arena");
            arenaObject.transform.SetParent(transform, false);
            arena = arenaObject.AddComponent<ArenaBuilder>();
            arena.Build();
            CoverPoints = arena.CoverPoints;
            Hotspots = arena.Hotspots;
            GameObject environmentObject = new GameObject("Environment");
            environmentObject.transform.SetParent(transform, false);
            environment = environmentObject.AddComponent<ArenaEnvironment>();
            int preset = Game.GetInt("time_of_day");
            if (preset >= 3)
            {
                preset = Random.Range(0, 3);
            }
            environment.Build(preset, arena.LampPoints);
            if (Net.IsClient())
            {
                ShowJoinScreen();
                yield return null;
                environment.RenderReflections();
                yield break;
            }
            SpawnEveryone();
            CreateHud();
            yield return null;
            arena.BakeNavigation();
            SpawnVehicles();
            environment.RenderReflections();
            yield return null;
            GameInput.CaptureMouse(true);
            SetState(StateCountdown);
            Sfx.Play("ui_start");
            Music.Play("match");
        }

        void SpawnVehicles()
        {
            if (Net.IsOnline())
            {
                return;
            }
            GameObject vehiclesObject = new GameObject("Vehicles");
            vehiclesObject.transform.SetParent(transform, false);
            foreach (Dictionary<string, object> spot in arena.VehicleSpots)
            {
                List<object> position = Json.List(spot["c"]);
                List<object> paint = Json.List(spot["paint"]);
                Vector3 place = new Vector3(Json.Float(position[0]), Json.Float(position[1]), Json.Float(position[2]));
                Color color = new Color(Json.Float(paint[0]), Json.Float(paint[1]), Json.Float(paint[2]));
                Vehicle.Create(vehiclesObject.transform, Json.Str(spot["model"]), Json.Str(spot["name"]), color, Json.Str(spot["plate"]), place, Json.Float(spot["yaw"]));
            }
        }

        void CreateHud()
        {
            if (hud != null)
            {
                return;
            }
            GameObject hudObject = new GameObject("Hud");
            hudObject.transform.SetParent(transform, false);
            hud = hudObject.AddComponent<Hud>();
            hud.Setup(this, Player);
        }

        void ShowJoinScreen()
        {
            joinScreen = UiKit.FullscreenCanvas("JoinScreen", 50);
            joinScreen.transform.SetParent(transform, false);
            GameObject camera = new GameObject("JoinCamera");
            camera.transform.SetParent(joinScreen.transform, false);
            camera.transform.position = new Vector3(0f, 25f, -70f);
            camera.transform.rotation = Quaternion.Euler(20f, 0f, 0f);
            camera.AddComponent<Camera>().fieldOfView = 60f;
            UnityEngine.UI.Text label = UiKit.Label(joinScreen.transform, "Joining room " + Net.Instance.RoomCode + "...\nWaiting for the host", 30, UiKit.TextColor);
            label.alignment = TextAnchor.MiddleCenter;
            UiKit.Stretch(label.rectTransform);
            Music.Play("match");
        }

        public float Clock()
        {
            return clock;
        }

        void OnRoomLeft(string reason)
        {
            if (reason == "")
            {
                return;
            }
            Game.MenuMessage = reason;
            Game.GoToMenu();
        }

        void OnDestroy()
        {
            if (Net.Instance != null)
            {
                Net.Instance.RoomLeft -= OnRoomLeft;
            }
            if (Game.Match == this)
            {
                Game.Match = null;
                Game.Bullets = null;
                Game.Effects = null;
            }
        }

        public bool IsPlaying()
        {
            return State == StatePlaying;
        }

        void SpawnEveryone()
        {
            List<string> names = new List<string>(BotNames);
            Shuffle(names);
            string playerName = "You";
            if (Net.IsOnline())
            {
                playerName = Net.Instance.PlayerName();
            }
            Player = NewFighter<PlayerController>("Player");
            Player.Setup(0, playerName, Game.BuildLoadoutWeapon("primary"), Game.BuildLoadoutWeapon("secondary"));
            Register(Player, -1);
            for (int team = 0; team < 2; team++)
            {
                while (teams[team].Count < TeamSize)
                {
                    string botName = names[names.Count - 1];
                    names.RemoveAt(names.Count - 1);
                    NewBot(team, botName);
                }
            }
            foreach (Combatant fighter in Combatants)
            {
                RespawnAtSpawn(fighter);
            }
        }

        T NewFighter<T>(string name) where T : Combatant
        {
            GameObject fighterObject = new GameObject(name);
            fighterObject.transform.SetParent(transform, false);
            return fighterObject.AddComponent<T>();
        }

        static void Shuffle(List<string> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                string temporary = list[i];
                list[i] = list[j];
                list[j] = temporary;
            }
        }

        void Register(Combatant fighter, int id)
        {
            if (id < 0)
            {
                id = nextNetId;
                nextNetId += 1;
            }
            fighter.NetId = id;
            byId[id] = fighter;
            Combatants.Add(fighter);
            teams[fighter.Team].Add(fighter);
            fighter.Died += OnCombatantDied;
            fighter.DealtDamage += delegate (Combatant victim, float amount, bool headshot, bool killed)
            {
                OnDealtDamage(fighter, victim, amount, headshot, killed);
            };
        }

        void Unregister(Combatant fighter)
        {
            Combatants.Remove(fighter);
            teams[fighter.Team].Remove(fighter);
            byId.Remove(fighter.NetId);
            ShotsFired.Remove(fighter.NetId);
            respawnQueue.RemoveAll(delegate (RespawnEntry entry) { return entry.Who == fighter; });
            fighter.Alive = false;
            fighter.gameObject.layer = Game.LayerIgnoreRaycast;
            fighter.Visual.SetVisible(false);
            fighter.enabled = false;
            Destroy(fighter.gameObject, 2f);
        }

        public Combatant CombatantById(int id)
        {
            Combatant fighter;
            byId.TryGetValue(id, out fighter);
            return fighter;
        }

        BotController NewBot(int team, string botName)
        {
            BotController bot = NewFighter<BotController>("Bot " + botName);
            bot.Setup(team, botName, RandomWeapon("primary"), RandomWeapon("secondary"));
            bot.SetupBot(this, Game.GetInt("difficulty"));
            Register(bot, -1);
            return bot;
        }

        WeaponData RandomWeapon(string slot)
        {
            List<string> ids = WeaponDB.WeaponIds(slot);
            string id = ids[Random.Range(0, ids.Count)];
            Dictionary<string, object> chosen = new Dictionary<string, object>();
            foreach (string attachSlot in new string[] { "scope", "grip", "muzzle", "magazine" })
            {
                List<Dictionary<string, object>> options = WeaponDB.AttachmentsFor(id, attachSlot);
                if (options.Count > 0 && Random.value < 0.6f)
                {
                    chosen[attachSlot] = Json.Str(options[Random.Range(0, options.Count)]["id"]);
                }
            }
            return WeaponDB.Build(id, chosen);
        }

        void Update()
        {
            if (Player != null && environment != null)
            {
                environment.Follow(Player.transform.position);
            }
            float delta = Time.deltaTime;
            clock += delta;
            if (Net.IsClient())
            {
                return;
            }
            if (State == StateCountdown)
            {
                CountdownLeft -= delta;
                if (CountdownLeft <= 0f)
                {
                    SetState(StatePlaying);
                }
            }
            else if (State == StatePlaying)
            {
                TimeLeft -= delta;
                ProcessRespawns();
                if (TimeLeft <= 0f)
                {
                    TimeLeft = 0f;
                    EndMatch();
                }
            }
        }

        void SetState(int newState)
        {
            State = newState;
            if (StateChanged != null)
            {
                StateChanged(State);
            }
        }

        void OnCombatantDied(Combatant victim, Combatant killer, WeaponData weapon, bool headshot)
        {
            if (Net.IsClient())
            {
                if (KillFeed != null)
                {
                    KillFeed(killer, victim, weapon, headshot);
                }
                return;
            }
            if (State != StatePlaying)
            {
                return;
            }
            if (Network != null)
            {
                int killerId = -1;
                if (killer != null)
                {
                    killerId = killer.NetId;
                }
                string weaponId = "";
                if (weapon != null)
                {
                    weaponId = weapon.Id;
                }
                Network.AddEvent(new List<object> { "k", killerId, victim.NetId, weaponId, headshot });
            }
            if (killer != null && killer.Team != victim.Team)
            {
                Scores[killer.Team] += 1;
                if (ScoreChanged != null)
                {
                    ScoreChanged();
                }
            }
            if (KillFeed != null)
            {
                KillFeed(killer, victim, weapon, headshot);
            }
            RespawnEntry entry = new RespawnEntry();
            entry.Who = victim;
            entry.Time = clock + RespawnDelay;
            respawnQueue.Add(entry);
            intel[1 - victim.Team].Remove(victim.NetId);
            if (Scores[0] >= KillLimit || Scores[1] >= KillLimit)
            {
                EndMatch();
            }
        }

        void ProcessRespawns()
        {
            for (int i = respawnQueue.Count - 1; i >= 0; i--)
            {
                RespawnEntry entry = respawnQueue[i];
                if (clock >= entry.Time)
                {
                    if (entry.Who == Player)
                    {
                        Player.SetWeapons(Game.BuildLoadoutWeapon("primary"), Game.BuildLoadoutWeapon("secondary"));
                    }
                    RespawnAtSpawn(entry.Who);
                    respawnQueue.RemoveAt(i);
                }
            }
        }

        public float PlayerRespawnIn()
        {
            foreach (RespawnEntry entry in respawnQueue)
            {
                if (entry.Who == Player)
                {
                    return Mathf.Max(entry.Time - clock, 0f);
                }
            }
            return 0f;
        }

        void EndMatch()
        {
            if (State == StateEnded)
            {
                return;
            }
            if (Scores[0] == Scores[1])
            {
                Winner = -1;
            }
            else if (Scores[0] > Scores[1])
            {
                Winner = 0;
            }
            else
            {
                Winner = 1;
            }
            Player.ControlsEnabled = false;
            SetState(StateEnded);
            if (Net.Instance != null)
            {
                Net.Instance.UpdateRoomListing("ended");
            }
            GameInput.CaptureMouse(false);
            Sfx.Play("kill");
        }

        void RespawnAtSpawn(Combatant fighter)
        {
            int index = ChooseSpawn(fighter.Team);
            fighter.Respawn(arena.Spawns[fighter.Team][index], arena.SpawnYaws[fighter.Team][index]);
        }

        int ChooseSpawn(int team)
        {
            int best = 0;
            float bestScore = float.NegativeInfinity;
            List<Vector3> spawns = arena.Spawns[team];
            for (int i = 0; i < spawns.Count; i++)
            {
                Vector3 point = spawns[i];
                float nearestEnemy = 60f;
                bool seen = false;
                foreach (Combatant enemy in EnemiesOf(team))
                {
                    if (!enemy.Alive)
                    {
                        continue;
                    }
                    float distance = Vector3.Distance(point, enemy.transform.position);
                    nearestEnemy = Mathf.Min(nearestEnemy, distance);
                    if (!seen && distance < 70f)
                    {
                        seen = !Physics.Linecast(point + Vector3.up * 1.6f, enemy.EyePosition(), Game.MaskWorld, QueryTriggerInteraction.Ignore);
                    }
                }
                float score = nearestEnemy;
                if (seen)
                {
                    score -= 100f;
                }
                if (nearestEnemy < 12f)
                {
                    score -= 200f;
                }
                foreach (Combatant mate in teams[team])
                {
                    if (mate.Alive && Vector3.Distance(mate.transform.position, point) < 2f)
                    {
                        score -= 40f;
                    }
                }
                score += Random.value * 4f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }
            return best;
        }

        public List<Combatant> EnemiesOf(int team)
        {
            return teams[1 - team];
        }

        public void ReportEnemy(int team, Combatant enemy)
        {
            Intel entry = new Intel();
            entry.Position = enemy.transform.position;
            entry.Time = clock;
            intel[team][enemy.NetId] = entry;
        }

        public bool NearestIntel(int team, Vector3 from, out Vector3 result)
        {
            result = Vector3.zero;
            bool found = false;
            float bestDistance = 45f;
            foreach (Intel entry in intel[team].Values)
            {
                if (clock - entry.Time > IntelLifetime)
                {
                    continue;
                }
                float distance = Vector3.Distance(from, entry.Position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    result = entry.Position;
                    found = true;
                }
            }
            return found;
        }

        public void ReportShot(Combatant shooter, bool suppressed)
        {
            int count;
            ShotsFired.TryGetValue(shooter.NetId, out count);
            ShotsFired[shooter.NetId] = count + 1;
            float radius = 45f;
            if (suppressed)
            {
                radius = 12f;
            }
            foreach (Combatant enemy in teams[1 - shooter.Team])
            {
                BotController bot = enemy as BotController;
                if (bot != null && bot.Alive && Vector3.Distance(bot.transform.position, shooter.transform.position) < radius)
                {
                    bot.Hear(shooter.transform.position);
                }
            }
        }

        public Vector3 RandomHotspot(int team, string role)
        {
            if (Hotspots.Count == 0)
            {
                return Vector3.zero;
            }
            float enemySide = -1f;
            if (team == 0)
            {
                enemySide = 1f;
            }
            Vector3 best = Hotspots[0];
            float bestScore = float.NegativeInfinity;
            foreach (Vector3 point in Hotspots)
            {
                float score = Random.value * 10f;
                if (point.z * enemySide > -5f)
                {
                    score += 4f;
                }
                bool onFlank = Mathf.Abs(point.x) > 20f;
                if ((role == "flank") == onFlank)
                {
                    score += 3f;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    best = point;
                }
            }
            return best;
        }

        public Vector3 RandomSniperSpot(int team)
        {
            List<Vector3> spots = arena.SniperSpots[team];
            if (spots.Count == 0)
            {
                return RandomHotspot(team, "assault");
            }
            return spots[Random.Range(0, spots.Count)];
        }

        public float WatchYaw(int team, Vector3 from)
        {
            float baseZ = -30f;
            if (team == 0)
            {
                baseZ = 30f;
            }
            Vector3 offset = new Vector3(0f, 0f, baseZ) - from;
            return Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
        }

        public Vector3 KeepOutOfEnemySpawn(int team, Vector3 point)
        {
            if (team == 0)
            {
                point.z = Mathf.Min(point.z, SpawnLine);
            }
            else
            {
                point.z = Mathf.Max(point.z, -SpawnLine);
            }
            return point;
        }

        public List<Combatant> TeamRoster(int team)
        {
            List<Combatant> roster = new List<Combatant>(teams[team]);
            roster.Sort(delegate (Combatant a, Combatant b)
            {
                if (a.Kills != b.Kills)
                {
                    return b.Kills.CompareTo(a.Kills);
                }
                return a.Deaths.CompareTo(b.Deaths);
            });
            return roster;
        }

        public NetPuppet AdmitRemote(string peerId, string playerName, WeaponData primary, WeaponData secondary)
        {
            int[] humans = new int[] { 0, 0 };
            foreach (Combatant fighter in Combatants)
            {
                if (!(fighter is BotController))
                {
                    humans[fighter.Team] += 1;
                }
            }
            int[] order = new int[] { 0, 1 };
            if (humans[1] <= humans[0])
            {
                order = new int[] { 1, 0 };
            }
            foreach (int team in order)
            {
                BotController bot = null;
                foreach (Combatant fighter in teams[team])
                {
                    BotController candidate = fighter as BotController;
                    if (candidate != null)
                    {
                        bot = candidate;
                        if (!candidate.Alive)
                        {
                            break;
                        }
                    }
                }
                if (bot == null)
                {
                    continue;
                }
                Unregister(bot);
                NetPuppet puppet = NewFighter<NetPuppet>("Remote " + playerName);
                puppet.PeerId = peerId;
                puppet.Setup(team, playerName, primary, secondary);
                Register(puppet, -1);
                RespawnAtSpawn(puppet);
                puppet.SnapTo(puppet.transform.position, puppet.transform.eulerAngles.y * Mathf.Deg2Rad);
                return puppet;
            }
            return null;
        }

        public bool RemoveRemote(string peerId)
        {
            NetPuppet puppet = RemoteFor(peerId);
            if (puppet == null)
            {
                return false;
            }
            int team = puppet.Team;
            Unregister(puppet);
            List<string> names = new List<string>(BotNames);
            Shuffle(names);
            BotController bot = NewBot(team, names[0]);
            RespawnAtSpawn(bot);
            return true;
        }

        public NetPuppet RemoteFor(string peerId)
        {
            foreach (Combatant fighter in Combatants)
            {
                NetPuppet puppet = fighter as NetPuppet;
                if (puppet != null && puppet.PeerId == peerId)
                {
                    return puppet;
                }
            }
            return null;
        }

        void OnDealtDamage(Combatant shooter, Combatant victim, float amount, bool headshot, bool killed)
        {
            if (Network != null && Net.IsHost() && (shooter is NetPuppet || victim is NetPuppet))
            {
                Network.AddEvent(new List<object> { "h", shooter.NetId, victim.NetId, Mathf.Round(amount), headshot, killed });
            }
        }

        public void ApplyRoster(List<object> roster)
        {
            HashSet<int> seen = new HashSet<int>();
            foreach (object item in roster)
            {
                List<object> entry = Json.List(item);
                if (entry.Count < 7)
                {
                    continue;
                }
                int id = Json.Int(entry[0]);
                seen.Add(id);
                int team = Mathf.Clamp(Json.Int(entry[2]), 0, 1);
                WeaponData primary = NetMatch.WeaponFromMessage(entry[5]);
                WeaponData secondary = NetMatch.WeaponFromMessage(entry[6]);
                Combatant existing = CombatantById(id);
                if (existing != null)
                {
                    if (existing is NetPuppet && (existing.Weapons[0].Data.Id != primary.Id || existing.Weapons[1].Data.Id != secondary.Id))
                    {
                        existing.SetWeapons(primary, secondary);
                    }
                    existing.DisplayName = Json.Str(entry[1]);
                    continue;
                }
                bool isMe = Json.Int(entry[3]) == 2 && Json.Str(entry[4]) == Net.Instance.MyId;
                if (isMe)
                {
                    Player = NewFighter<PlayerController>("Player");
                    Player.Setup(team, Json.Str(entry[1]), Game.BuildLoadoutWeapon("primary"), Game.BuildLoadoutWeapon("secondary"));
                    Register(Player, id);
                    MyNetId = id;
                    if (joinScreen != null)
                    {
                        Destroy(joinScreen);
                        joinScreen = null;
                    }
                    CreateHud();
                }
                else
                {
                    NetPuppet puppet = NewFighter<NetPuppet>("Remote " + Json.Str(entry[1]));
                    puppet.Setup(team, Json.Str(entry[1]), primary, secondary);
                    Register(puppet, id);
                }
            }
            foreach (int id in new List<int>(byId.Keys))
            {
                if (!seen.Contains(id))
                {
                    Unregister(byId[id]);
                }
            }
        }

        public void ApplyNetState(int newState, float timeLeft, float countdown, List<object> scores, int winner)
        {
            TimeLeft = timeLeft;
            CountdownLeft = countdown;
            Winner = winner;
            if (scores.Count >= 2)
            {
                int first = Json.Int(scores[0]);
                int second = Json.Int(scores[1]);
                if (first != Scores[0] || second != Scores[1])
                {
                    Scores[0] = first;
                    Scores[1] = second;
                    if (ScoreChanged != null)
                    {
                        ScoreChanged();
                    }
                }
            }
            if (Player == null)
            {
                return;
            }
            if (newState != State)
            {
                if (newState == StateEnded)
                {
                    Player.ControlsEnabled = false;
                    GameInput.CaptureMouse(false);
                }
                else if (State == StateLoading)
                {
                    GameInput.CaptureMouse(true);
                    Sfx.Play("ui_start");
                }
                SetState(newState);
            }
        }

        public void ApplyFighterState(List<object> entry, float time)
        {
            if (entry.Count < 17)
            {
                return;
            }
            Combatant fighter = CombatantById(Json.Int(entry[0]));
            if (fighter == null)
            {
                return;
            }
            Vector3 position = new Vector3(Json.Float(entry[1]), Json.Float(entry[2]), Json.Float(entry[3]));
            float yaw = Json.Float(entry[4]);
            bool isAlive = Json.Int(entry[8]) == 1;
            int life = Json.Int(entry[16]);
            fighter.Kills = Json.Int(entry[13]);
            fighter.Deaths = Json.Int(entry[14]);
            fighter.Headshots = Json.Int(entry[15]);
            if (fighter == Player)
            {
                if (isAlive && (!Player.Alive || life != Player.Life))
                {
                    Player.Respawn(position, yaw * Mathf.Rad2Deg);
                    Player.Life = life;
                }
                else if (!isAlive && Player.Alive)
                {
                    Player.Die(null, null, false);
                }
                if (isAlive)
                {
                    Player.Health = Json.Float(entry[7]);
                }
                return;
            }
            NetPuppet puppet = fighter as NetPuppet;
            if (puppet == null)
            {
                return;
            }
            if (isAlive && !puppet.Alive)
            {
                puppet.Respawn(position, yaw * Mathf.Rad2Deg);
                puppet.SnapTo(position, yaw);
            }
            else if (!isAlive && puppet.Alive)
            {
                puppet.Die(null, null, false);
            }
            puppet.Health = Json.Float(entry[7]);
            int weaponIndex = Json.Int(entry[9]);
            if (weaponIndex != puppet.WeaponIndex && weaponIndex >= 0 && weaponIndex < puppet.Weapons.Count)
            {
                puppet.Equip(weaponIndex);
            }
            int shots = Json.Int(entry[11]);
            puppet.SyncShots(shots);
            if (isAlive)
            {
                puppet.PushState(time, position, yaw, Json.Float(entry[5]), Json.Float(entry[6]), Json.Float(entry[10]), Json.Int(entry[12]) == 1);
            }
        }

        public void ApplyKillEvent(int killerId, int victimId, string weaponId, bool headshot)
        {
            Combatant victim = CombatantById(victimId);
            if (victim == null || !victim.Alive)
            {
                return;
            }
            Combatant killer = CombatantById(killerId);
            WeaponData weapon = null;
            if (weaponId != "" && WeaponDB.Weapons().ContainsKey(weaponId))
            {
                if (!killWeapons.ContainsKey(weaponId))
                {
                    killWeapons[weaponId] = WeaponDB.Build(weaponId, null);
                }
                weapon = killWeapons[weaponId];
            }
            victim.Die(killer, weapon, headshot);
        }

        public void ApplyHitEvent(int shooterId, int victimId, float amount, bool headshot, bool killed)
        {
            if (Player == null)
            {
                return;
            }
            Combatant shooter = CombatantById(shooterId);
            Combatant victim = CombatantById(victimId);
            if (shooter == Player && victim != null)
            {
                Player.RaiseDealtDamage(victim, amount, headshot, killed);
            }
            else if (victim == Player)
            {
                Player.RaiseDamaged(amount, shooter, headshot);
            }
        }
    }
}
