using System;
using System.Runtime.InteropServices;

namespace ShadowArena
{
    public static class NetConfig
    {
        public const string SupabaseRef = "mfzauhedufjkwlnxqimo";
        public const string AnonKey = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6Im1memF1aGVkdWZqa3dsbnhxaW1vIiwicm9sZSI6ImFub24iLCJpYXQiOjE3OTQ4MjEwNDEsImV4cCI6MjExMDM5NzA0MX0.yHQ716XCcKs4sUoMnJpdjYI6fD_6DTnAeH_OAtiOSUA";
        public const string Protocol = "su1";

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string SaUrlParameter(string name);
#endif

        public static string SocketUrl()
        {
            string overrideUrl = UrlParameter("relay");
            if (overrideUrl != "")
            {
                return overrideUrl;
            }
            foreach (string argument in Environment.GetCommandLineArgs())
            {
                if (argument.StartsWith("--relay="))
                {
                    return argument.Substring("--relay=".Length);
                }
            }
            return "wss://" + SupabaseRef + ".supabase.co/realtime/v1/websocket?apikey=" + AnonKey + "&vsn=1.0.0";
        }

        public static string UrlParameter(string name)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            string value = SaUrlParameter(name);
            if (value == null)
            {
                return "";
            }
            return value;
#else
            return "";
#endif
        }
    }
}
