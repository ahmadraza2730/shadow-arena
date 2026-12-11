using System.Collections.Generic;
using UnityEngine;

namespace ShadowArena
{
    public class NetMatch : MonoBehaviour
    {
        const float InterpolationDelay = 0.15f;
        const float HostPuppetDelay = 0.12f;
        const float HistoryTime = 1f;
        const float MaxRewind = 0.6f;
        const float RosterResend = 2f;
        const float HelloInterval = 1f;
        const float JoinTimeout = 30f;

        public TdmMatch MatchRef;
        public string MatchId = "";
        public bool Welcomed;
        public float PingMs;

        class HistorySample
        {
            public float Time;
            public Vector3 Position;
            public float Height;
        }

        float sendLeft;
        List<object> events = new List<object>();
        int eventSequence;
        int rosterVersion;
        float rosterLeft;
        readonly Dictionary<int, List<HistorySample>> history = new Dictionary<int, List<HistorySample>>();
        readonly Dictionary<string, object> acks = new Dictionary<string, object>();
        readonly Dictionary<string, int> rejects = new Dictionary<string, int>();

        float clockOffset;
        bool hasClock;
        int lastEventSequence = -1;
        int rosterSeen = -1;
        List<object> pendingShots = new List<object>();
        float helloLeft;
        float localTime;
        int lastShotFrame = -1;

        public void Setup(TdmMatch match)
        {
            MatchRef = match;
            if (Net.IsHost())
            {
                MatchId = Random.Range(0, 0xffffff).ToString("x");
                Net.Instance.UplinkReceived += OnUplink;
                Net.Instance.PeerLeft += OnPeerLeft;
            }
            else
            {
                Net.Instance.SnapshotReceived += OnSnapshot;
            }
        }

        void OnDestroy()
        {
            if (Net.Instance != null)
            {
                Net.Instance.UplinkReceived -= OnUplink;
                Net.Instance.PeerLeft -= OnPeerLeft;
                Net.Instance.SnapshotReceived -= OnSnapshot;
            }
        }

        void Update()
        {
            float delta = Time.deltaTime;
            localTime += delta;
            if (Net.IsHost())
            {
                RecordHistory();
                sendLeft -= delta;
                rosterLeft -= delta;
                if (sendLeft <= 0f)
                {
                    sendLeft = 1f / Net.Instance.SendRate();
                    Net.Instance.SendSnapshot(BuildSnapshot());
                }
            }
            else if (Net.IsClient())
            {
                sendLeft -= delta;
                helloLeft -= delta;
                if (!Welcomed)
                {
                    if (localTime > JoinTimeout)
                    {
                        Net.Instance.LeaveRoom("Room " + Net.Instance.RoomCode + " not found, or the host is not responding");
                        return;
                    }
                    if (helloLeft <= 0f)
                    {
                        helloLeft = HelloInterval;
                        Dictionary<string, object> hello = new Dictionary<string, object>();
                        hello["name"] = Net.Instance.PlayerName();
                        hello["mid"] = MatchId;
                        hello["lo"] = LoadoutMessage();
                        Net.Instance.SendUplink("hello", hello);
                    }
                }
                else if (sendLeft <= 0f)
                {
                    sendLeft = 1f / Net.Instance.SendRate();
                    SendInput();
                }
            }
        }

        public float PuppetRenderTime()
        {
            if (Net.IsHost())
            {
                return MatchRef.Clock() - HostPuppetDelay;
            }
            return HostTime() - InterpolationDelay;
        }

        public float HostTime()
        {
            return localTime + clockOffset;
        }

        void RecordHistory()
        {
            float now = MatchRef.Clock();
            foreach (Combatant fighter in MatchRef.Combatants)
            {
                List<HistorySample> list;
                if (!history.TryGetValue(fighter.NetId, out list))
                {
                    list = new List<HistorySample>();
                    history[fighter.NetId] = list;
                }
                HistorySample sample = new HistorySample();
                sample.Time = now;
                sample.Position = fighter.transform.position;
                sample.Height = fighter.CurrentHeight;
                list.Add(sample);
                while (list.Count > 2 && list[0].Time < now - HistoryTime)
                {
                    list.RemoveAt(0);
                }
            }
        }

        public void WithRewind(float time, Combatant shooter, System.Action action)
        {
            float now = MatchRef.Clock();
            time = Mathf.Clamp(time, now - MaxRewind, now);
            List<Combatant> moved = new List<Combatant>();
            List<Vector3> savedPositions = new List<Vector3>();
            List<float> savedHeights = new List<float>();
            foreach (Combatant fighter in MatchRef.Combatants)
            {
                if (fighter == shooter || !fighter.Alive)
                {
                    continue;
                }
                List<HistorySample> list;
                if (!history.TryGetValue(fighter.NetId, out list) || list.Count == 0)
                {
                    continue;
                }
                Vector3 pastPosition;
                float pastHeight;
                SampleHistory(list, time, out pastPosition, out pastHeight);
                moved.Add(fighter);
                savedPositions.Add(fighter.transform.position);
                savedHeights.Add(fighter.CurrentHeight);
                fighter.transform.position = pastPosition;
                fighter.SetHeightDirect(pastHeight);
            }
            Physics.SyncTransforms();
            action();
            for (int i = 0; i < moved.Count; i++)
            {
                moved[i].transform.position = savedPositions[i];
                moved[i].SetHeightDirect(savedHeights[i]);
            }
            Physics.SyncTransforms();
        }

        static void SampleHistory(List<HistorySample> list, float time, out Vector3 position, out float height)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].Time <= time)
                {
                    HistorySample a = list[i];
                    HistorySample b = list[Mathf.Min(i + 1, list.Count - 1)];
                    float span = b.Time - a.Time;
                    float weight = 0f;
                    if (span > 0.0001f)
                    {
                        weight = Mathf.Clamp01((time - a.Time) / span);
                    }
                    position = Vector3.Lerp(a.Position, b.Position, weight);
                    height = Mathf.Lerp(a.Height, b.Height, weight);
                    return;
                }
            }
            position = list[0].Position;
            height = list[0].Height;
        }

        public void AddEvent(List<object> eventData)
        {
            eventSequence += 1;
            List<object> entry = new List<object>();
            entry.Add(eventSequence);
            entry.AddRange(eventData);
            events.Add(entry);
        }

        public void RosterChanged()
        {
            rosterVersion += 1;
            rosterLeft = 0f;
        }

        static float Snap(float value, float step)
        {
            return Mathf.Round(value / step) * step;
        }

        Dictionary<string, object> BuildSnapshot()
        {
            List<object> fighters = new List<object>();
            foreach (Combatant fighter in MatchRef.Combatants)
            {
                int shots;
                MatchRef.ShotsFired.TryGetValue(fighter.NetId, out shots);
                Vector3 position = fighter.transform.position;
                fighters.Add(new List<object>
                {
                    fighter.NetId, Snap(position.x, 0.01f), Snap(position.y, 0.01f), Snap(position.z, 0.01f),
                    Snap(fighter.AimYaw(), 0.001f), Snap(fighter.AimPitch(), 0.001f), Snap(fighter.CurrentHeight, 0.01f),
                    Mathf.CeilToInt(fighter.Health), BoolNumber(fighter.Alive), fighter.WeaponIndex, Snap(fighter.HorizontalSpeed(), 0.1f),
                    shots, BoolNumber(fighter.IsGrounded()), fighter.Kills, fighter.Deaths, fighter.Headshots, fighter.Life,
                });
            }
            Dictionary<string, object> snapshot = new Dictionary<string, object>();
            snapshot["hid"] = Net.Instance.MyId;
            snapshot["mid"] = MatchId;
            snapshot["t"] = Snap(MatchRef.Clock(), 0.001f);
            snapshot["st"] = MatchRef.State;
            snapshot["tl"] = Snap(MatchRef.TimeLeft, 0.1f);
            snapshot["cd"] = Snap(MatchRef.CountdownLeft, 0.1f);
            snapshot["sc"] = new List<object> { MatchRef.Scores[0], MatchRef.Scores[1] };
            snapshot["w"] = MatchRef.Winner;
            snapshot["c"] = fighters;
            snapshot["ev"] = events;
            snapshot["rv"] = rosterVersion;
            snapshot["ak"] = new Dictionary<string, object>(acks);
            if (rosterLeft <= 0f)
            {
                rosterLeft = RosterResend;
                snapshot["ro"] = BuildRoster();
            }
            events = new List<object>();
            return snapshot;
        }

        static int BoolNumber(bool value)
        {
            if (value)
            {
                return 1;
            }
            return 0;
        }

        List<object> BuildRoster()
        {
            List<object> roster = new List<object>();
            foreach (Combatant fighter in MatchRef.Combatants)
            {
                int kind = 0;
                string peer = "";
                NetPuppet puppet = fighter as NetPuppet;
                if (fighter == MatchRef.Player)
                {
                    kind = 1;
                }
                else if (puppet != null)
                {
                    kind = 2;
                    peer = puppet.PeerId;
                }
                roster.Add(new List<object> { fighter.NetId, fighter.DisplayName, fighter.Team, kind, peer, WeaponMessage(fighter.Weapons[0].Data), WeaponMessage(fighter.Weapons[1].Data) });
            }
            return roster;
        }

        void OnUplink(string peerId, string eventName, Dictionary<string, object> data)
        {
            if (eventName == "hello")
            {
                NetPuppet existing = MatchRef.RemoteFor(peerId);
                if (existing == null)
                {
                    if (MatchRef.State == TdmMatch.StateEnded)
                    {
                        return;
                    }
                    WeaponData[] loadout = ParseLoadout(Json.Get(data, "lo"));
                    string name = Json.Str(Json.Get(data, "name"), "Player");
                    if (name.Length > 16)
                    {
                        name = name.Substring(0, 16);
                    }
                    existing = MatchRef.AdmitRemote(peerId, name, loadout[0], loadout[1]);
                    if (existing == null)
                    {
                        AddEvent(new List<object> { "x", peerId, "Room is full" });
                        return;
                    }
                }
                AddEvent(new List<object> { "w", peerId, existing.NetId, MatchId });
                RosterChanged();
                return;
            }
            if (eventName != "u")
            {
                return;
            }
            NetPuppet puppet = MatchRef.RemoteFor(peerId);
            if (puppet == null)
            {
                return;
            }
            acks[peerId] = Json.Get(data, "lt");
            float now = MatchRef.Clock();
            if (puppet.Alive && Json.Int(Json.Get(data, "lf"), -1) == puppet.Life)
            {
                List<object> point = Json.List(Json.Get(data, "p"));
                if (point.Count >= 3)
                {
                    Vector3 position = new Vector3(Json.Float(point[0]), Json.Float(point[1]), Json.Float(point[2]));
                    Vector3 last = puppet.LastStatePosition(position);
                    int rejectCount;
                    rejects.TryGetValue(peerId, out rejectCount);
                    float jump = Vector3.Distance(last, position);
                    float yaw = Json.Float(Json.Get(data, "y"));
                    if (jump < 25f || rejectCount >= 4)
                    {
                        rejects[peerId] = 0;
                        if (jump >= 25f)
                        {
                            puppet.SnapTo(position, yaw);
                        }
                        puppet.PushState(now, position, yaw, Json.Float(Json.Get(data, "pi")), Json.Float(Json.Get(data, "h"), 1.8f), Json.Float(Json.Get(data, "s")), Json.Int(Json.Get(data, "f"), 1) == 1);
                    }
                    else
                    {
                        rejects[peerId] = rejectCount + 1;
                    }
                }
            }
            int weaponIndex = Json.Int(Json.Get(data, "wi"));
            if (weaponIndex != puppet.WeaponIndex && weaponIndex >= 0 && weaponIndex < puppet.Weapons.Count)
            {
                puppet.Equip(weaponIndex);
            }
            if (puppet.Alive)
            {
                foreach (object shot in Json.List(Json.Get(data, "sh")))
                {
                    ResolveRemoteShot(puppet, Json.List(shot));
                }
            }
        }

        void ResolveRemoteShot(NetPuppet puppet, List<object> shot)
        {
            if (shot.Count < 8)
            {
                return;
            }
            int weaponIndex = Json.Int(shot[0]);
            if (weaponIndex < 0 || weaponIndex >= puppet.Weapons.Count)
            {
                return;
            }
            WeaponData data = puppet.Weapons[weaponIndex].Data;
            Vector3 origin = new Vector3(Json.Float(shot[1]), Json.Float(shot[2]), Json.Float(shot[3]));
            Vector3 direction = new Vector3(Json.Float(shot[4]), Json.Float(shot[5]), Json.Float(shot[6])).normalized;
            if (Vector3.Distance(origin, puppet.EyePosition()) > 3f)
            {
                origin = puppet.EyePosition();
            }
            if (data.Projectile)
            {
                Game.Bullets.Fire(puppet, data, origin, direction);
            }
            else
            {
                WithRewind(Json.Float(shot[7]), puppet, delegate { Game.Bullets.Fire(puppet, data, origin, direction); });
            }
            if (shot.Count < 9 || Json.Int(shot[8]) == 1)
            {
                puppet.ShotsFired += 1;
                MatchRef.ReportShot(puppet, data.Suppressed);
            }
        }

        void OnPeerLeft(string peerId)
        {
            if (MatchRef.RemoveRemote(peerId))
            {
                RosterChanged();
            }
        }

        void SendInput()
        {
            PlayerController player = MatchRef.Player;
            if (player == null)
            {
                return;
            }
            Vector3 position = player.transform.position;
            Dictionary<string, object> input = new Dictionary<string, object>();
            input["lt"] = Snap(localTime, 0.001f);
            input["lf"] = player.Life;
            input["p"] = new List<object> { Snap(position.x, 0.01f), Snap(position.y, 0.01f), Snap(position.z, 0.01f) };
            input["y"] = Snap(player.AimYaw(), 0.001f);
            input["pi"] = Snap(player.AimPitch(), 0.001f);
            input["h"] = Snap(player.CurrentHeight, 0.01f);
            input["s"] = Snap(player.HorizontalSpeed(), 0.1f);
            input["f"] = BoolNumber(player.IsGrounded());
            input["wi"] = player.WeaponIndex;
            input["sh"] = pendingShots;
            Net.Instance.SendUplink("u", input);
            pendingShots = new List<object>();
        }

        public void QueueShot(int weaponIndex, Vector3 origin, Vector3 direction)
        {
            int frame = Time.frameCount;
            int first = 0;
            if (frame != lastShotFrame)
            {
                first = 1;
            }
            lastShotFrame = frame;
            pendingShots.Add(new List<object>
            {
                weaponIndex, Snap(origin.x, 0.01f), Snap(origin.y, 0.01f), Snap(origin.z, 0.01f),
                Snap(direction.x, 0.0001f), Snap(direction.y, 0.0001f), Snap(direction.z, 0.0001f), Snap(PuppetRenderTime(), 0.001f), first,
            });
        }

        void OnSnapshot(Dictionary<string, object> snapshot)
        {
            string mid = Json.Str(Json.Get(snapshot, "mid"));
            if (MatchId == "")
            {
                MatchId = mid;
            }
            else if (mid != MatchId)
            {
                Game.StartMatch();
                return;
            }
            float sample = Json.Float(Json.Get(snapshot, "t")) - localTime;
            if (!hasClock || Mathf.Abs(sample - clockOffset) > 0.5f)
            {
                clockOffset = sample;
                hasClock = true;
            }
            else
            {
                clockOffset = Mathf.Lerp(clockOffset, sample, 0.1f);
            }
            Dictionary<string, object> ackTable = Json.Dict(Json.Get(snapshot, "ak"));
            if (ackTable.ContainsKey(Net.Instance.MyId))
            {
                PingMs = Mathf.Lerp(PingMs, (localTime - Json.Float(ackTable[Net.Instance.MyId])) * 1000f, 0.3f);
            }
            if (snapshot.ContainsKey("ro") && Json.Int(Json.Get(snapshot, "rv")) != rosterSeen)
            {
                rosterSeen = Json.Int(Json.Get(snapshot, "rv"));
                MatchRef.ApplyRoster(Json.List(snapshot["ro"]));
            }
            foreach (object item in Json.List(Json.Get(snapshot, "ev")))
            {
                List<object> eventData = Json.List(item);
                if (eventData.Count < 2)
                {
                    continue;
                }
                int sequence = Json.Int(eventData[0]);
                if (sequence <= lastEventSequence)
                {
                    continue;
                }
                lastEventSequence = sequence;
                ApplyEvent(eventData);
            }
            MatchRef.ApplyNetState(Json.Int(Json.Get(snapshot, "st")), Json.Float(Json.Get(snapshot, "tl")), Json.Float(Json.Get(snapshot, "cd")), Json.List(Json.Get(snapshot, "sc")), Json.Int(Json.Get(snapshot, "w"), -1));
            float time = Json.Float(Json.Get(snapshot, "t"));
            foreach (object entry in Json.List(Json.Get(snapshot, "c")))
            {
                MatchRef.ApplyFighterState(Json.List(entry), time);
            }
        }

        void ApplyEvent(List<object> eventData)
        {
            string kind = Json.Str(eventData[1]);
            if (kind == "w" && eventData.Count >= 4)
            {
                if (Json.Str(eventData[2]) == Net.Instance.MyId)
                {
                    Welcomed = true;
                    MatchRef.MyNetId = Json.Int(eventData[3]);
                }
            }
            else if (kind == "x" && eventData.Count >= 4)
            {
                if (Json.Str(eventData[2]) == Net.Instance.MyId)
                {
                    Net.Instance.LeaveRoom(Json.Str(eventData[3]));
                }
            }
            else if (kind == "k" && eventData.Count >= 6)
            {
                MatchRef.ApplyKillEvent(Json.Int(eventData[2]), Json.Int(eventData[3]), Json.Str(eventData[4]), Json.Bool(eventData[5], false));
            }
            else if (kind == "h" && eventData.Count >= 7)
            {
                MatchRef.ApplyHitEvent(Json.Int(eventData[2]), Json.Int(eventData[3]), Json.Float(eventData[4]), Json.Bool(eventData[5], false), Json.Bool(eventData[6], false));
            }
        }

        static List<object> WeaponMessage(WeaponData data)
        {
            return new List<object> { data.Id, new Dictionary<string, object>(data.Attachments) };
        }

        static Dictionary<string, object> LoadoutMessage()
        {
            Dictionary<string, object> message = new Dictionary<string, object>();
            string primary = Json.Str(Game.Loadout["primary"]);
            string secondary = Json.Str(Game.Loadout["secondary"]);
            message["p"] = primary;
            message["pa"] = Game.GetAttachments(primary);
            message["s"] = secondary;
            message["sa"] = Game.GetAttachments(secondary);
            return message;
        }

        static WeaponData[] ParseLoadout(object message)
        {
            Dictionary<string, object> data = Json.Dict(message);
            string primary = Json.Str(Json.Get(data, "p"), "ar_kestrel");
            string secondary = Json.Str(Json.Get(data, "s"), "pistol_wasp");
            if (!WeaponDB.WeaponIds("primary").Contains(primary))
            {
                primary = "ar_kestrel";
            }
            if (!WeaponDB.WeaponIds("secondary").Contains(secondary))
            {
                secondary = "pistol_wasp";
            }
            return new WeaponData[]
            {
                WeaponDB.Build(primary, Json.Get(data, "pa") as Dictionary<string, object>),
                WeaponDB.Build(secondary, Json.Get(data, "sa") as Dictionary<string, object>),
            };
        }

        public static WeaponData WeaponFromMessage(object message)
        {
            List<object> values = Json.List(message);
            string id = "ar_kestrel";
            if (values.Count > 0)
            {
                id = Json.Str(values[0]);
            }
            if (!WeaponDB.Weapons().ContainsKey(id))
            {
                id = "ar_kestrel";
            }
            Dictionary<string, object> attachments = null;
            if (values.Count > 1)
            {
                attachments = values[1] as Dictionary<string, object>;
            }
            return WeaponDB.Build(id, attachments);
        }
    }
}
