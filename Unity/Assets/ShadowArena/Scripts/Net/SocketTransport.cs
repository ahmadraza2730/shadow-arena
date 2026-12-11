using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using UnityEngine;
#if !UNITY_WEBGL || UNITY_EDITOR
using System.Net.WebSockets;
using System.Threading.Tasks;
#endif

namespace ShadowArena
{
    public class SocketTransport
    {
        public const int StateConnecting = 0;
        public const int StateOpen = 1;
        public const int StateClosing = 2;
        public const int StateClosed = 3;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int SaSocketOpen(string url);
        [DllImport("__Internal")] static extern int SaSocketState(int id);
        [DllImport("__Internal")] static extern void SaSocketSend(int id, string text);
        [DllImport("__Internal")] static extern string SaSocketReceive(int id);
        [DllImport("__Internal")] static extern string SaSocketReason(int id);
        [DllImport("__Internal")] static extern void SaSocketClose(int id);

        int socketId = -1;

        public void Open(string url)
        {
            Close();
            socketId = SaSocketOpen(url);
        }

        public int State()
        {
            if (socketId < 0)
            {
                return StateClosed;
            }
            return SaSocketState(socketId);
        }

        public void Send(string text)
        {
            if (socketId >= 0)
            {
                SaSocketSend(socketId, text);
            }
        }

        public bool TryReceive(out string text)
        {
            text = null;
            if (socketId < 0)
            {
                return false;
            }
            string message = SaSocketReceive(socketId);
            if (string.IsNullOrEmpty(message))
            {
                return false;
            }
            text = message;
            return true;
        }

        public string CloseReason()
        {
            if (socketId < 0)
            {
                return "";
            }
            return SaSocketReason(socketId);
        }

        public void Close()
        {
            if (socketId >= 0)
            {
                SaSocketClose(socketId);
                socketId = -1;
            }
        }
#else
        ClientWebSocket socket;
        CancellationTokenSource cancel;
        readonly ConcurrentQueue<string> incoming = new ConcurrentQueue<string>();
        readonly ConcurrentQueue<string> outgoing = new ConcurrentQueue<string>();
        volatile int state = StateClosed;
        volatile string reason = "";
        readonly SemaphoreSlim sendSignal = new SemaphoreSlim(0);

        public void Open(string url)
        {
            Close();
            string drained;
            while (incoming.TryDequeue(out drained))
            {
            }
            while (outgoing.TryDequeue(out drained))
            {
            }
            reason = "";
            state = StateConnecting;
            socket = new ClientWebSocket();
            cancel = new CancellationTokenSource();
            ClientWebSocket current = socket;
            CancellationToken token = cancel.Token;
            Task.Run(delegate { return Run(current, url, token); });
        }

        async Task Run(ClientWebSocket current, string url, CancellationToken token)
        {
            try
            {
                await current.ConnectAsync(new Uri(url), token);
                state = StateOpen;
                Task sender = SendLoop(current, token);
                byte[] buffer = new byte[64 * 1024];
                StringBuilder builder = new StringBuilder();
                while (current.State == WebSocketState.Open && !token.IsCancellationRequested)
                {
                    WebSocketReceiveResult result = await current.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        reason = current.CloseStatusDescription;
                        if (string.IsNullOrEmpty(reason))
                        {
                            reason = "Connection closed by server";
                        }
                        break;
                    }
                    builder.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    if (result.EndOfMessage)
                    {
                        incoming.Enqueue(builder.ToString());
                        builder.Length = 0;
                    }
                }
                await sender;
            }
            catch (Exception error)
            {
                if (!token.IsCancellationRequested)
                {
                    reason = error.Message;
                }
            }
            state = StateClosed;
        }

        async Task SendLoop(ClientWebSocket current, CancellationToken token)
        {
            try
            {
                while (current.State == WebSocketState.Open && !token.IsCancellationRequested)
                {
                    await sendSignal.WaitAsync(token);
                    string text;
                    while (outgoing.TryDequeue(out text))
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(text);
                        await current.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        public int State()
        {
            return state;
        }

        public void Send(string text)
        {
            if (state != StateOpen)
            {
                return;
            }
            outgoing.Enqueue(text);
            sendSignal.Release();
        }

        public bool TryReceive(out string text)
        {
            return incoming.TryDequeue(out text);
        }

        public string CloseReason()
        {
            return reason;
        }

        public void Close()
        {
            if (cancel != null)
            {
                cancel.Cancel();
                cancel = null;
            }
            if (socket != null)
            {
                try
                {
                    socket.Abort();
                    socket.Dispose();
                }
                catch (Exception)
                {
                }
                socket = null;
            }
            state = StateClosed;
        }
#endif
    }
}
