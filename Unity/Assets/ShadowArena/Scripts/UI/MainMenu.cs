using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowArena
{
    public class MainMenu : MonoBehaviour
    {
        RectTransform content;
        GameObject canvas;
        MonoBehaviour openPanel;

        void Awake()
        {
            GameObject cameraObject = new GameObject("MenuCamera");
            cameraObject.transform.SetParent(transform, false);
            Camera menuCamera = cameraObject.AddComponent<Camera>();
            menuCamera.clearFlags = CameraClearFlags.SolidColor;
            menuCamera.backgroundColor = new Color(0.04f, 0.045f, 0.05f);
            cameraObject.AddComponent<AudioListener>();
            canvas = UiKit.FullscreenCanvas("MenuCanvas", 10);
            canvas.transform.SetParent(transform, false);
            Build();
            Music.Play("menu");
            if (Game.MenuMessage != "")
            {
                ShowOnline();
            }
            else
            {
                ShowLoadout();
            }
        }

        void Build()
        {
            Transform root = canvas.transform;
            RawImage background = UiKit.Node(root, "Background").gameObject.AddComponent<RawImage>();
            UiKit.Stretch(background.rectTransform);
            Texture2D gradient = new Texture2D(1, 64, TextureFormat.RGBA32, false);
            gradient.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 64; y++)
            {
                gradient.SetPixel(0, y, Color.Lerp(new Color(0.03f, 0.04f, 0.05f), new Color(0.15f, 0.12f, 0.09f), y / 63f));
            }
            gradient.Apply();
            background.texture = gradient;
            background.raycastTarget = false;

            RectTransform left = UiKit.VBox(root, 10f, 0);
            UiKit.Place(left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -48f), new Vector2(300f, 620f));
            left.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            UiKit.Size(UiKit.Label(left, "SHADOW", 56, UiKit.TextColor), -1f, 64f, -1f);
            UiKit.Size(UiKit.Label(left, "ARENA", 56, UiKit.Accent), -1f, 64f, -1f);
            UiKit.Size(UiKit.Label(left, "4 v 4 Team Deathmatch  |  first to " + TdmMatch.KillLimit + " kills", 15, UiKit.Dim), -1f, 22f, -1f);
            UiKit.Size(UiKit.Node(left, "Spacer"), -1f, 20f, -1f);
            UiKit.Size(UiKit.Button(left, "PLAY VS BOTS", 22, PlayOffline), -1f, 48f, -1f);
            UiKit.Size(UiKit.Button(left, "PLAY ONLINE", 22, ShowOnline), -1f, 48f, -1f);
            UiKit.Button(left, "LOADOUT", 18, ShowLoadout);
            UiKit.Button(left, "SETTINGS", 18, ShowSettings);
            UiKit.Button(left, "CONTROLS", 18, ShowControls);
            if (!Game.IsWeb())
            {
                UiKit.Button(left, "QUIT", 18, Application.Quit);
            }
            Text version = UiKit.Label(root, "Unity edition", 13, UiKit.Dim);
            UiKit.Place(version.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(48f, 20f), new Vector2(300f, 20f));

            Image panel = UiKit.Panel(root, UiKit.PanelColor);
            RectTransform panelRect = panel.rectTransform;
            panelRect.anchorMin = new Vector2(0f, 0f);
            panelRect.anchorMax = new Vector2(1f, 1f);
            panelRect.offsetMin = new Vector2(390f, 48f);
            panelRect.offsetMax = new Vector2(-48f, -48f);
            RectTransform inner = UiKit.Node(panelRect, "Inner");
            UiKit.Stretch(inner);
            inner.offsetMin = new Vector2(18f, 18f);
            inner.offsetMax = new Vector2(-18f, -18f);
            content = inner;
        }

        RectTransform FreshContent()
        {
            if (openPanel != null)
            {
                Destroy(openPanel);
                openPanel = null;
            }
            UiKit.Clear(content);
            return UiKit.ScrollArea(content);
        }

        void PlayOffline()
        {
            Net.Instance.CloseLobby();
            Game.StartMatch();
        }

        void ShowOnline()
        {
            RectTransform area = FreshContent();
            OnlinePanel panel = area.gameObject.AddComponent<OnlinePanel>();
            panel.Build(area);
            openPanel = panel;
        }

        void ShowLoadout()
        {
            RectTransform area = FreshContent();
            LoadoutPanel panel = area.gameObject.AddComponent<LoadoutPanel>();
            panel.Build(area);
            openPanel = panel;
            Net.Instance.CloseLobby();
        }

        void ShowSettings()
        {
            RectTransform area = FreshContent();
            SettingsPanel.Build(area);
            Net.Instance.CloseLobby();
        }

        void ShowControls()
        {
            RectTransform area = FreshContent();
            UiKit.Size(UiKit.Label(area, "CONTROLS", 24, UiKit.Accent), -1f, 32f, -1f);
            string[,] lines = new string[,]
            {
                { "W A S D", "Move" }, { "Mouse", "Look" }, { "Left mouse", "Fire" }, { "Right mouse (hold)", "Aim down sights" },
                { "Shift", "Sprint" }, { "Ctrl / C (hold)", "Crouch" }, { "Space", "Jump" }, { "R", "Reload" },
                { "B", "Change fire mode" }, { "1 / 2 / Q / wheel", "Switch weapon" }, { "V", "First / third person" },
                { "Tab (hold)", "Scoreboard" }, { "Esc", "Pause" },
            };
            for (int i = 0; i < lines.GetLength(0); i++)
            {
                RectTransform row = UiKit.Row(area, lines[i, 0]);
                UiKit.Size(UiKit.Label(row, lines[i, 1], 15, UiKit.TextColor), -1f, 28f, 1f);
            }
        }

        public void JoinFromLink(string code)
        {
            StartCoroutine(JoinRoutine(code));
        }

        IEnumerator JoinRoutine(string code)
        {
            Net.Instance.OpenLobby();
            float waited = 0f;
            while (!Net.Instance.IsConnectedToRelay())
            {
                yield return new WaitForSeconds(0.2f);
                waited += 0.2f;
                if (Net.Instance.Status.StartsWith("Offline:") || waited > 15f)
                {
                    Game.MenuMessage = "Could not connect: " + Net.Instance.Status;
                    ShowOnline();
                    yield break;
                }
            }
            if (Net.IsOnline())
            {
                yield break;
            }
            Net.Instance.JoinRoom(code);
            Game.StartMatch();
        }
    }
}
