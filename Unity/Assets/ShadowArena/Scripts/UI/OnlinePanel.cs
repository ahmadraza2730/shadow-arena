using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowArena
{
    public class OnlinePanel : MonoBehaviour
    {
        Text status;
        InputField codeInput;
        Button hostButton;
        Button joinButton;
        RectTransform roomsBox;
        bool roomsDirty = true;
        bool starting;

        public void Build(Transform area)
        {
            UiKit.Size(UiKit.Label(area, "PLAY ONLINE", 24, UiKit.Accent), -1f, 32f, -1f);
            UiKit.Label(area, "4 v 4 Team Deathmatch. Up to " + Net.MaxHumans + " real players per match; bots fill the other slots. The Windows and browser versions can play together.", 14, UiKit.Dim);
            if (Game.MenuMessage != "")
            {
                UiKit.Label(area, Game.MenuMessage, 16, new Color(1f, 0.45f, 0.35f));
                Game.MenuMessage = "";
            }
            RectTransform nameRow = UiKit.Row(area, "Your name");
            UiKit.TextInput(nameRow, Net.Instance.PlayerName(), Game.GetString("player_name"), 16, delegate (string text)
            {
                Game.Settings["player_name"] = text.Trim();
                Game.SaveSettings();
            });
            RectTransform statusRow = UiKit.Row(area, "Server");
            status = UiKit.Label(statusRow, "", 15, UiKit.TextColor);
            UiKit.Size(status, -1f, 28f, 1f);
            hostButton = UiKit.Button(area, "HOST A MATCH", 18, OnHost);
            UiKit.Size(hostButton, -1f, 44f, -1f);
            RectTransform joinRow = UiKit.HBox(area, 8f);
            codeInput = UiKit.TextInput(joinRow, "Room code (e.g. K7QM)", "", 4, delegate (string text) { });
            joinButton = UiKit.Button(joinRow, "JOIN", 18, delegate { OnJoin(codeInput.text); });
            UiKit.Size(joinButton, 120f, 40f, 0f);
            UiKit.Size(UiKit.Label(area, "Open rooms", 17, UiKit.TextColor), -1f, 26f, -1f);
            roomsBox = UiKit.VBox(area, 6f, 0);
            Net.Instance.StatusChanged += OnStatus;
            Net.Instance.RoomsChanged += OnRoomsChanged;
            Net.Instance.OpenLobby();
            OnStatus(Net.Instance.Status);
        }

        void OnDestroy()
        {
            if (Net.Instance != null)
            {
                Net.Instance.StatusChanged -= OnStatus;
                Net.Instance.RoomsChanged -= OnRoomsChanged;
            }
        }

        void OnStatus(string text)
        {
            if (status == null)
            {
                return;
            }
            status.text = text;
            bool ready = Net.Instance.IsConnectedToRelay();
            hostButton.interactable = ready;
            joinButton.interactable = ready;
        }

        void OnRoomsChanged()
        {
            roomsDirty = true;
        }

        void Update()
        {
            if (roomsDirty && roomsBox != null)
            {
                roomsDirty = false;
                RefreshRooms();
            }
        }

        void OnHost()
        {
            if (Net.IsOnline() || starting)
            {
                return;
            }
            starting = true;
            Net.Instance.HostRoom();
            Game.StartMatch();
        }

        void OnJoin(string code)
        {
            code = code.Trim().ToUpperInvariant();
            if (code.Length != 4)
            {
                status.text = "Room codes have 4 letters/numbers";
                return;
            }
            if (Net.IsOnline() || starting)
            {
                return;
            }
            starting = true;
            Net.Instance.JoinRoom(code);
            Game.StartMatch();
        }

        void RefreshRooms()
        {
            UiKit.Clear(roomsBox);
            if (Net.Instance.Rooms.Count == 0)
            {
                UiKit.Label(roomsBox, "No open rooms right now. Host one and share the code!", 14, UiKit.Dim);
                return;
            }
            foreach (KeyValuePair<string, Dictionary<string, object>> pair in Net.Instance.Rooms)
            {
                Dictionary<string, object> room = pair.Value;
                int humans = Json.Int(Json.Get(room, "humans"), 1);
                int max = Json.Int(Json.Get(room, "max"), Net.MaxHumans);
                string code = pair.Key;
                string text = code + "   " + Json.Str(Json.Get(room, "host"), "?") + "'s match   " + humans + "/" + max + " players   " + Json.Str(Json.Get(room, "state"));
                Button button = UiKit.Button(roomsBox, text, 15, delegate { OnJoin(code); });
                UiKit.ButtonText(button).alignment = TextAnchor.MiddleLeft;
                button.interactable = humans < max;
            }
        }
    }
}
