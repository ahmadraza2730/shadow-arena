using System.Collections.Generic;
using UnityEngine;

namespace ShadowArena
{
    public class RealtimeClient
    {
        const float HeartbeatInterval = 25f;
        const float ConnectTimeout = 10f;

        class Channel
        {
            public string JoinRef;
            public bool Joined;
            public Dictionary<string, object> Config;
            public List<KeyValuePair<string, Dictionary<string, object>>> Pending = new List<KeyValuePair<string, Dictionary<string, object>>>();
        }

        public bool IsOpen;
        public System.Action Connected;
        public System.Action<string> Disconnected;
        public System.Action<string, string> ChannelError;
        public System.Action<string, string, object> BroadcastReceived;
        public System.Action<string, Dictionary<string, object>, Dictionary<string, object>> PresenceChanged;

        readonly SocketTransport socket = new SocketTransport();
        readonly Dictionary<string, Channel> channels = new Dictionary<string, Channel>();
        int reference;
        float heartbeatLeft = HeartbeatInterval;
        bool connecting;
        float connectTime;

        public void Open(string url)
        {
            Close();
            socket.Open(url);
            connecting = true;
            connectTime = 0f;
        }

        public bool IsConnecting()
        {
            return connecting;
        }

        public void Close()
        {
            socket.Close();
            channels.Clear();
            IsOpen = false;
            connecting = false;
        }

        public void Join(string topic, string presenceKey)
        {
            string full = "realtime:" + topic;
            if (channels.ContainsKey(full))
            {
                return;
            }
            reference += 1;
            Channel channel = new Channel();
            channel.JoinRef = reference.ToString();
            Dictionary<string, object> broadcast = new Dictionary<string, object>();
            broadcast["ack"] = false;
            broadcast["self"] = false;
            Dictionary<string, object> presence = new Dictionary<string, object>();
            presence["enabled"] = presenceKey != "";
            presence["key"] = presenceKey;
            Dictionary<string, object> config = new Dictionary<string, object>();
            config["broadcast"] = broadcast;
            config["presence"] = presence;
            config["private"] = false;
            channel.Config = config;
            channels[full] = channel;
            if (IsOpen)
            {
                SendJoin(full);
            }
        }

        public void Leave(string topic)
        {
            string full = "realtime:" + topic;
            if (!channels.ContainsKey(full))
            {
                return;
            }
            if (IsOpen)
            {
                Push(full, "phx_leave", new Dictionary<string, object>());
            }
            channels.Remove(full);
        }

        public bool IsJoined(string topic)
        {
            Channel channel;
            if (channels.TryGetValue("realtime:" + topic, out channel))
            {
                return channel.Joined;
            }
            return false;
        }

        public void Broadcast(string topic, string eventName, object payload)
        {
            Dictionary<string, object> message = new Dictionary<string, object>();
            message["type"] = "broadcast";
            message["event"] = eventName;
            message["payload"] = payload;
            PushOrQueue("realtime:" + topic, "broadcast", message);
        }

        public void Track(string topic, Dictionary<string, object> data)
        {
            Dictionary<string, object> message = new Dictionary<string, object>();
            message["type"] = "presence";
            message["event"] = "track";
            message["payload"] = data;
            PushOrQueue("realtime:" + topic, "presence", message);
        }

        public void Poll(float delta)
        {
            int state = socket.State();
            if (connecting)
            {
                connectTime += delta;
                if (state == SocketTransport.StateOpen)
                {
                    connecting = false;
                    IsOpen = true;
                    heartbeatLeft = HeartbeatInterval;
                    if (Connected != null)
                    {
                        Connected();
                    }
                    foreach (string topic in new List<string>(channels.Keys))
                    {
                        SendJoin(topic);
                    }
                }
                else if (state == SocketTransport.StateClosed || connectTime > ConnectTimeout)
                {
                    connecting = false;
                    string reason = socket.CloseReason();
                    if (string.IsNullOrEmpty(reason))
                    {
                        reason = "Could not reach the server (check your internet connection)";
                    }
                    socket.Close();
                    if (Disconnected != null)
                    {
                        Disconnected(reason);
                    }
                    return;
                }
            }
            if (!IsOpen)
            {
                return;
            }
            string text;
            int handled = 0;
            while (handled < 200 && socket.TryReceive(out text))
            {
                handled += 1;
                Dictionary<string, object> message = Json.Parse(text) as Dictionary<string, object>;
                if (message != null)
                {
                    Handle(message);
                }
            }
            if (socket.State() == SocketTransport.StateClosed)
            {
                IsOpen = false;
                string reason = socket.CloseReason();
                if (string.IsNullOrEmpty(reason))
                {
                    reason = "Connection lost";
                }
                channels.Clear();
                if (Disconnected != null)
                {
                    Disconnected(reason);
                }
                return;
            }
            heartbeatLeft -= delta;
            if (heartbeatLeft <= 0f)
            {
                heartbeatLeft = HeartbeatInterval;
                reference += 1;
                Dictionary<string, object> heartbeat = new Dictionary<string, object>();
                heartbeat["topic"] = "phoenix";
                heartbeat["event"] = "heartbeat";
                heartbeat["payload"] = new Dictionary<string, object>();
                heartbeat["ref"] = reference.ToString();
                Send(heartbeat);
            }
        }

        void SendJoin(string full)
        {
            Channel channel = channels[full];
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["config"] = channel.Config;
            Dictionary<string, object> message = new Dictionary<string, object>();
            message["topic"] = full;
            message["event"] = "phx_join";
            message["payload"] = payload;
            message["ref"] = channel.JoinRef;
            message["join_ref"] = channel.JoinRef;
            Send(message);
        }

        void PushOrQueue(string full, string eventName, Dictionary<string, object> payload)
        {
            Channel channel;
            if (!channels.TryGetValue(full, out channel))
            {
                return;
            }
            if (channel.Joined && IsOpen)
            {
                Push(full, eventName, payload);
                return;
            }
            if (eventName == "presence")
            {
                channel.Pending.RemoveAll(delegate (KeyValuePair<string, Dictionary<string, object>> item) { return item.Key == "presence"; });
            }
            channel.Pending.Add(new KeyValuePair<string, Dictionary<string, object>>(eventName, payload));
        }

        void Push(string full, string eventName, Dictionary<string, object> payload)
        {
            reference += 1;
            Dictionary<string, object> message = new Dictionary<string, object>();
            message["topic"] = full;
            message["event"] = eventName;
            message["payload"] = payload;
            message["ref"] = reference.ToString();
            Channel channel;
            if (channels.TryGetValue(full, out channel))
            {
                message["join_ref"] = channel.JoinRef;
            }
            else
            {
                message["join_ref"] = null;
            }
            Send(message);
        }

        void Send(Dictionary<string, object> message)
        {
            if (socket.State() == SocketTransport.StateOpen)
            {
                socket.Send(Json.Write(message));
            }
        }

        void Handle(Dictionary<string, object> message)
        {
            string topic = Json.Str(Json.Get(message, "topic"));
            string eventName = Json.Str(Json.Get(message, "event"));
            object payload = Json.Get(message, "payload");
            Dictionary<string, object> payloadDictionary = payload as Dictionary<string, object>;
            string shortTopic = topic;
            if (topic.StartsWith("realtime:"))
            {
                shortTopic = topic.Substring("realtime:".Length);
            }
            Channel channel;
            channels.TryGetValue(topic, out channel);
            if (eventName == "phx_reply")
            {
                if (channel == null || payloadDictionary == null)
                {
                    return;
                }
                if (Json.Str(Json.Get(message, "ref")) != channel.JoinRef || channel.Joined)
                {
                    return;
                }
                if (Json.Str(Json.Get(payloadDictionary, "status")) == "ok")
                {
                    channel.Joined = true;
                    List<KeyValuePair<string, Dictionary<string, object>>> pending = new List<KeyValuePair<string, Dictionary<string, object>>>(channel.Pending);
                    channel.Pending.Clear();
                    foreach (KeyValuePair<string, Dictionary<string, object>> item in pending)
                    {
                        Push(topic, item.Key, item.Value);
                    }
                }
                else
                {
                    string reason = "join refused";
                    Dictionary<string, object> response = Json.Get(payloadDictionary, "response") as Dictionary<string, object>;
                    if (response != null)
                    {
                        reason = Json.Str(Json.Get(response, "reason"), reason);
                    }
                    if (ChannelError != null)
                    {
                        ChannelError(shortTopic, reason);
                    }
                }
            }
            else if (eventName == "broadcast")
            {
                if (payloadDictionary != null && BroadcastReceived != null)
                {
                    BroadcastReceived(shortTopic, Json.Str(Json.Get(payloadDictionary, "event")), Json.Get(payloadDictionary, "payload"));
                }
            }
            else if (eventName == "presence_state")
            {
                if (payloadDictionary != null && PresenceChanged != null)
                {
                    PresenceChanged(shortTopic, payloadDictionary, new Dictionary<string, object>());
                }
            }
            else if (eventName == "presence_diff")
            {
                if (payloadDictionary != null && PresenceChanged != null)
                {
                    PresenceChanged(shortTopic, Json.Dict(Json.Get(payloadDictionary, "joins")), Json.Dict(Json.Get(payloadDictionary, "leaves")));
                }
            }
            else if (eventName == "system")
            {
                if (payloadDictionary != null && Json.Str(Json.Get(payloadDictionary, "status")) == "error" && ChannelError != null)
                {
                    ChannelError(shortTopic, Json.Str(Json.Get(payloadDictionary, "message"), "channel error"));
                }
            }
            else if (eventName == "phx_error" || eventName == "phx_close")
            {
                if (channel != null && Json.Str(Json.Get(message, "join_ref")) == channel.JoinRef)
                {
                    channel.Joined = false;
                    if (ChannelError != null)
                    {
                        ChannelError(shortTopic, "channel closed by server");
                    }
                }
            }
        }
    }
}
