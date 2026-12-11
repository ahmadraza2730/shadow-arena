using System.Collections.Generic;
using UnityEngine;

namespace ShadowArena
{
    public class Net : MonoBehaviour
    {
        public const int RoleOffline = 0;
        public const int RoleHost = 1;
        public const int RoleClient = 2;
        public const int MaxHumans = 4;
        const string CodeCharacters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        public static Net Instance;

        public int Role = RoleOffline;
        public string MyId = "";
        public string RoomCode = "";
        public string HostId = "";
        public string Status = "Offline";
        public Dictionary<string, Dictionary<string, object>> Rooms = new Dictionary<string, Dictionary<string, object>>();
        public Dictionary<string, string> Peers = new Dictionary<string, string>();

        public event System.Action<string> StatusChanged;
        public event System.Action RoomsChanged;
        public event System.Action<string> RoomLeft;
        public event System.Action<string> PeerLeft;
        public event System.Action<Dictionary<string, object>> SnapshotReceived;
        public event System.Action<string, string, Dictionary<string, object>> UplinkReceived;

        RealtimeClient client;
        bool wantLobby;
        string lobbyTopic = "";
        string roomTopic = "";
        string uplinkTopic = "";
        readonly Dictionary<string, string> hostUplinks = new Dictionary<string, string>();

        void Awake()
        {
            Instance = this;
            MyId = Random.Range(0, int.MaxValue).ToString("x8");
            client = new RealtimeClient();
            client.Connected = OnConnected;
            client.Disconnected = OnDisconnected;
            client.ChannelError = OnChannelError;
            client.BroadcastReceived = OnBroadcast;
            client.PresenceChanged = ApplyPresence;
            lobbyTopic = NetConfig.Protocol + "_lobby";
        }

        void Update()
        {
            client.Poll(Time.unscaledDeltaTime);
        }

        void OnDestroy()
        {
            client.Close();
        }

        public static bool IsOnline()
        {
            return Instance != null && Instance.Role != RoleOffline;
        }

        public static bool IsHost()
        {
            return Instance != null && Instance.Role == RoleHost;
        }

        public static bool IsClient()
        {
            return Instance != null && Instance.Role == RoleClient;
        }

        public string PlayerName()
        {
            string name = Game.GetString("player_name").Trim();
            if (name != "")
            {
                return name;
            }
            return "Player-" + MyId.Substring(0, 4).ToUpperInvariant();
        }

        public bool IsConnectedToRelay()
        {
            return client.IsOpen;
        }

        public int HumanCount()
        {
            if (Role == RoleClient)
            {
                return Peers.Count + 2;
            }
            return Peers.Count + 1;
        }

        public float SendRate()
        {
            if (HumanCount() <= 3)
            {
                return 10f;
            }
            return 7f;
        }

        void SetStatus(string text)
        {
            Status = text;
            if (StatusChanged != null)
            {
                StatusChanged(text);
            }
        }

        public void OpenLobby()
        {
            wantLobby = true;
            if (client.IsConnecting())
            {
                return;
            }
            if (!client.IsOpen)
            {
                SetStatus("Connecting...");
                client.Open(NetConfig.SocketUrl());
                client.Join(lobbyTopic, MyId);
            }
            else
            {
                client.Join(lobbyTopic, MyId);
            }
        }

        public void CloseLobby()
        {
            wantLobby = false;
            if (Role == RoleOffline)
            {
                client.Close();
                Rooms.Clear();
                SetStatus("Offline");
            }
        }

        public string HostRoom()
        {
            if (Role != RoleOffline)
            {
                return RoomCode;
            }
            OpenLobby();
            RoomCode = "";
            for (int i = 0; i < 4; i++)
            {
                RoomCode += CodeCharacters[Random.Range(0, CodeCharacters.Length)];
            }
            Role = RoleHost;
            HostId = MyId;
            Peers.Clear();
            hostUplinks.Clear();
            roomTopic = NetConfig.Protocol + "_room_" + RoomCode;
            client.Join(roomTopic, MyId);
            Dictionary<string, object> meta = new Dictionary<string, object>();
            meta["id"] = MyId;
            meta["name"] = PlayerName();
            meta["host"] = true;
            client.Track(roomTopic, meta);
            UpdateRoomListing("playing");
            SetStatus("Hosting room " + RoomCode);
            return RoomCode;
        }

        public void UpdateRoomListing(string state)
        {
            if (Role != RoleHost)
            {
                return;
            }
            Dictionary<string, object> listing = new Dictionary<string, object>();
            listing["code"] = RoomCode;
            listing["host"] = PlayerName();
            listing["humans"] = HumanCount();
            listing["max"] = MaxHumans;
            listing["state"] = state;
            client.Track(lobbyTopic, listing);
        }

        public void JoinRoom(string code)
        {
            if (Role != RoleOffline)
            {
                return;
            }
            OpenLobby();
            RoomCode = code.Trim().ToUpperInvariant();
            Role = RoleClient;
            HostId = "";
            Peers.Clear();
            roomTopic = NetConfig.Protocol + "_room_" + RoomCode;
            uplinkTopic = roomTopic + "_" + MyId;
            client.Join(roomTopic, MyId);
            client.Join(uplinkTopic, "");
            Dictionary<string, object> meta = new Dictionary<string, object>();
            meta["id"] = MyId;
            meta["name"] = PlayerName();
            meta["host"] = false;
            client.Track(roomTopic, meta);
            SetStatus("Joining room " + RoomCode + "...");
        }

        public void LeaveRoom(string reason)
        {
            if (Role == RoleOffline)
            {
                return;
            }
            foreach (string topic in hostUplinks.Values)
            {
                client.Leave(topic);
            }
            hostUplinks.Clear();
            if (uplinkTopic != "")
            {
                client.Leave(uplinkTopic);
            }
            if (roomTopic != "")
            {
                client.Leave(roomTopic);
            }
            if (Role == RoleHost)
            {
                Dictionary<string, object> closed = new Dictionary<string, object>();
                closed["closed"] = true;
                client.Track(lobbyTopic, closed);
            }
            Role = RoleOffline;
            roomTopic = "";
            uplinkTopic = "";
            RoomCode = "";
            HostId = "";
            Peers.Clear();
            if (client.IsOpen)
            {
                SetStatus("Connected");
            }
            else
            {
                SetStatus("Offline");
            }
            if (RoomLeft != null)
            {
                RoomLeft(reason);
            }
        }

        public void SendSnapshot(Dictionary<string, object> snapshot)
        {
            if (Role == RoleHost && Peers.Count > 0)
            {
                client.Broadcast(roomTopic, "s", snapshot);
            }
        }

        public void SendUplink(string eventName, Dictionary<string, object> data)
        {
            if (Role == RoleClient)
            {
                client.Broadcast(uplinkTopic, eventName, data);
            }
        }

        void OnConnected()
        {
            SetStatus("Connected");
            if (wantLobby && !client.IsJoined(lobbyTopic))
            {
                client.Join(lobbyTopic, MyId);
            }
            if (Role == RoleHost)
            {
                SetStatus("Hosting room " + RoomCode);
            }
        }

        void OnDisconnected(string reason)
        {
            Rooms.Clear();
            if (RoomsChanged != null)
            {
                RoomsChanged();
            }
            SetStatus("Offline: " + reason);
            if (Role != RoleOffline)
            {
                int was = Role;
                Role = RoleOffline;
                Peers.Clear();
                hostUplinks.Clear();
                if (RoomLeft != null)
                {
                    if (was == RoleClient)
                    {
                        RoomLeft("Connection lost: " + reason);
                    }
                    else
                    {
                        RoomLeft("Connection lost");
                    }
                }
            }
        }

        void OnChannelError(string topic, string reason)
        {
            Debug.LogWarning("Realtime channel " + topic + ": " + reason);
            if (topic == roomTopic && Role == RoleClient)
            {
                LeaveRoom("Could not join the room: " + reason);
            }
        }

        void OnBroadcast(string topic, string eventName, object payload)
        {
            Dictionary<string, object> data = payload as Dictionary<string, object>;
            if (data == null)
            {
                return;
            }
            if (topic == roomTopic && Role == RoleClient && eventName == "s")
            {
                if (HostId == "")
                {
                    SetStatus("In room " + RoomCode);
                }
                HostId = Json.Str(Json.Get(data, "hid"), HostId);
                if (SnapshotReceived != null)
                {
                    SnapshotReceived(data);
                }
            }
            else if (Role == RoleHost)
            {
                foreach (KeyValuePair<string, string> pair in hostUplinks)
                {
                    if (pair.Value == topic)
                    {
                        if (UplinkReceived != null)
                        {
                            UplinkReceived(pair.Key, eventName, data);
                        }
                        return;
                    }
                }
            }
        }

        void ApplyPresence(string topic, Dictionary<string, object> joins, Dictionary<string, object> leaves)
        {
            Dictionary<string, object> realLeaves = new Dictionary<string, object>();
            foreach (KeyValuePair<string, object> pair in leaves)
            {
                if (!joins.ContainsKey(pair.Key))
                {
                    realLeaves[pair.Key] = pair.Value;
                }
            }
            if (topic == lobbyTopic)
            {
                foreach (KeyValuePair<string, object> pair in leaves)
                {
                    foreach (Dictionary<string, object> meta in Metas(pair.Value))
                    {
                        Rooms.Remove(Json.Str(Json.Get(meta, "code")));
                    }
                }
                foreach (KeyValuePair<string, object> pair in joins)
                {
                    foreach (Dictionary<string, object> meta in Metas(pair.Value))
                    {
                        if (meta.ContainsKey("code") && pair.Key != MyId)
                        {
                            Rooms[Json.Str(meta["code"])] = meta;
                        }
                    }
                }
                if (RoomsChanged != null)
                {
                    RoomsChanged();
                }
                return;
            }
            if (topic != roomTopic)
            {
                return;
            }
            foreach (KeyValuePair<string, object> pair in realLeaves)
            {
                string key = pair.Key;
                if (key == MyId)
                {
                    continue;
                }
                if (Role == RoleClient && (key == HostId || IsHostMeta(pair.Value)))
                {
                    LeaveRoom("The host left the match");
                    return;
                }
                if (Peers.ContainsKey(key))
                {
                    Peers.Remove(key);
                    if (Role == RoleHost && hostUplinks.ContainsKey(key))
                    {
                        client.Leave(hostUplinks[key]);
                        hostUplinks.Remove(key);
                        UpdateRoomListing("playing");
                    }
                    if (PeerLeft != null)
                    {
                        PeerLeft(key);
                    }
                }
            }
            foreach (KeyValuePair<string, object> pair in joins)
            {
                string key = pair.Key;
                if (key == MyId)
                {
                    continue;
                }
                List<Dictionary<string, object>> metas = Metas(pair.Value);
                Dictionary<string, object> meta = new Dictionary<string, object>();
                if (metas.Count > 0)
                {
                    meta = metas[0];
                }
                if (Json.Bool(Json.Get(meta, "host"), false))
                {
                    HostId = key;
                    continue;
                }
                if (!Peers.ContainsKey(key))
                {
                    Peers[key] = Json.Str(Json.Get(meta, "name"), "Player");
                    if (Role == RoleHost)
                    {
                        string uplink = roomTopic + "_" + key;
                        hostUplinks[key] = uplink;
                        client.Join(uplink, "");
                        UpdateRoomListing("playing");
                    }
                }
            }
        }

        static List<Dictionary<string, object>> Metas(object entry)
        {
            List<Dictionary<string, object>> result = new List<Dictionary<string, object>>();
            Dictionary<string, object> dictionary = entry as Dictionary<string, object>;
            if (dictionary == null)
            {
                return result;
            }
            foreach (object meta in Json.List(Json.Get(dictionary, "metas")))
            {
                Dictionary<string, object> metaDictionary = meta as Dictionary<string, object>;
                if (metaDictionary != null)
                {
                    result.Add(metaDictionary);
                }
            }
            return result;
        }

        static bool IsHostMeta(object entry)
        {
            foreach (Dictionary<string, object> meta in Metas(entry))
            {
                if (Json.Bool(Json.Get(meta, "host"), false))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
