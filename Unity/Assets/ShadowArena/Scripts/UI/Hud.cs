using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowArena
{
    public class Hud : MonoBehaviour
    {
        const float FeedLifetime = 5f;
        const int FeedMax = 5;

        TdmMatch match;
        PlayerController player;
        Transform root;
        RawImage damageVignette;
        Image healthFill;
        Text healthLabel;
        Text ammoLabel;
        Text weaponLabel;
        Text[] scoreLabels = new Text[2];
        Text timerLabel;
        RectTransform feed;
        readonly List<Text> feedLines = new List<Text>();
        readonly List<float> feedLife = new List<float>();
        Text centerLabel;
        Text subLabel;
        Text fpsLabel;
        Text netLabel;
        Text clickLabel;
        RectTransform crosshair;
        readonly List<RectTransform> crossTicks = new List<RectTransform>();
        readonly List<Image> crossImages = new List<Image>();
        Image crossDot;
        RectTransform hitMarker;
        readonly List<Image> hitImages = new List<Image>();
        GameObject scope;
        RectTransform scopeCircle;
        Text hintLabel;
        Image scoreboard;
        RectTransform scoreboardBody;
        Image pausePanel;
        RectTransform pauseContent;
        GameObject endPanel;
        bool menuOpen;
        float hitMarkerLeft;
        Color hitColor = Color.white;
        float damageFlash;
        float killTextLeft;
        float boardRefresh;
        float fpsTimer;
        int fpsFrames;
        int fpsShown;
        LoadoutPanel pauseLoadout;

        public void Setup(TdmMatch matchRef, PlayerController playerRef)
        {
            match = matchRef;
            player = playerRef;
            Build();
            match.KillFeed += OnKillFeed;
            match.StateChanged += OnStateChanged;
            player.DealtDamage += OnDealtDamage;
            player.Damaged += OnDamaged;
        }

        void OnDestroy()
        {
            if (match != null)
            {
                match.KillFeed -= OnKillFeed;
                match.StateChanged -= OnStateChanged;
            }
            if (player != null)
            {
                player.DealtDamage -= OnDealtDamage;
                player.Damaged -= OnDamaged;
            }
        }

        void Build()
        {
            GameObject canvas = UiKit.FullscreenCanvas("HudCanvas", 20);
            canvas.transform.SetParent(transform, false);
            root = canvas.transform;

            RawImage lens = UiKit.Node(root, "Lens").gameObject.AddComponent<RawImage>();
            lens.texture = UiKit.RadialTexture(128, new Color(0f, 0f, 0f, 0.35f), 0.6f);
            lens.raycastTarget = false;
            UiKit.Stretch(lens.rectTransform);
            damageVignette = UiKit.Node(root, "Damage").gameObject.AddComponent<RawImage>();
            damageVignette.texture = UiKit.RadialTexture(128, new Color(0.7f, 0f, 0f, 0.9f), 0.5f);
            damageVignette.raycastTarget = false;
            damageVignette.color = new Color(1f, 1f, 1f, 0f);
            UiKit.Stretch(damageVignette.rectTransform);

            BuildScope();
            BuildCrosshair();

            RectTransform top = UiKit.HBox(root, 6f);
            UiKit.Place(top, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(400f, 44f));
            top.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            for (int team = 0; team < 2; team++)
            {
                Image holder = UiKit.Panel(top, Color.Lerp(Game.TeamColors[team], Color.black, 0.45f));
                UiKit.Size(holder, 140f, 44f, 0f);
                Text text = UiKit.Label(holder.transform, "0", 22, UiKit.TextColor);
                text.alignment = TextAnchor.MiddleCenter;
                UiKit.Stretch(text.rectTransform);
                scoreLabels[team] = text;
                if (team == 0)
                {
                    Image clock = UiKit.Panel(top, UiKit.PanelColor);
                    UiKit.Size(clock, 100f, 44f, 0f);
                    timerLabel = UiKit.Label(clock.transform, "10:00", 24, UiKit.TextColor);
                    timerLabel.alignment = TextAnchor.MiddleCenter;
                    UiKit.Stretch(timerLabel.rectTransform);
                }
            }

            feed = UiKit.VBox(root, 2f, 0);
            UiKit.Place(feed, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -14f), new Vector2(420f, 160f));
            feed.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperRight;

            fpsLabel = UiKit.Label(root, "", 14, UiKit.Dim);
            UiKit.Place(fpsLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -8f), new Vector2(300f, 20f));
            netLabel = UiKit.Label(root, "", 14, UiKit.Accent);
            UiKit.Place(netLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -28f), new Vector2(520f, 20f));

            healthLabel = UiKit.Label(root, "100", 30, UiKit.TextColor);
            UiKit.Place(healthLabel.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 40f), new Vector2(200f, 36f));
            Image healthBack = UiKit.Panel(root, new Color(0f, 0f, 0f, 0.55f));
            UiKit.Place(healthBack.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(240f, 12f));
            healthFill = UiKit.Panel(healthBack.transform, new Color(0.9f, 0.9f, 0.9f));
            healthFill.rectTransform.anchorMin = Vector2.zero;
            healthFill.rectTransform.anchorMax = Vector2.one;
            healthFill.rectTransform.offsetMin = Vector2.zero;
            healthFill.rectTransform.offsetMax = Vector2.zero;

            ammoLabel = UiKit.Label(root, "30 / 30", 40, UiKit.TextColor);
            ammoLabel.alignment = TextAnchor.LowerRight;
            UiKit.Place(ammoLabel.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 62f), new Vector2(360f, 48f));
            weaponLabel = UiKit.Label(root, "", 15, UiKit.Dim);
            weaponLabel.alignment = TextAnchor.LowerRight;
            UiKit.Place(weaponLabel.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 20f), new Vector2(420f, 42f));

            centerLabel = UiKit.Label(root, "LOADING...", 44, UiKit.TextColor);
            centerLabel.alignment = TextAnchor.MiddleCenter;
            UiKit.Place(centerLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(900f, 56f));
            subLabel = UiKit.Label(root, "Building navigation", 18, UiKit.Dim);
            subLabel.alignment = TextAnchor.MiddleCenter;
            UiKit.Place(subLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(900f, 28f));
            hintLabel = UiKit.Label(root, "", 20, UiKit.TextColor);
            hintLabel.alignment = TextAnchor.MiddleCenter;
            UiKit.Place(hintLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(900f, 32f));
            clickLabel = UiKit.Label(root, "CLICK TO PLAY", 30, UiKit.Accent);
            clickLabel.alignment = TextAnchor.MiddleCenter;
            UiKit.Place(clickLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(600f, 40f));
            clickLabel.gameObject.SetActive(false);

            scoreboard = UiKit.Panel(root, new Color(0.05f, 0.06f, 0.08f, 0.94f));
            UiKit.Place(scoreboard.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 420f));
            scoreboardBody = UiKit.HBox(scoreboard.transform, 24f);
            UiKit.Stretch(scoreboardBody);
            scoreboardBody.offsetMin = new Vector2(18f, 18f);
            scoreboardBody.offsetMax = new Vector2(-18f, -18f);
            scoreboardBody.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            scoreboardBody.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            scoreboard.gameObject.SetActive(false);

            BuildPause();
        }

        void BuildScope()
        {
            scope = UiKit.Node(root, "Scope").gameObject;
            UiKit.Stretch((RectTransform)scope.transform);
            int size = 512;
            Texture2D mask = new Texture2D(size, size, TextureFormat.RGBA32, false);
            mask.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float dy = (y + 0.5f) / size - 0.5f;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                    float alpha = Mathf.Clamp01((distance - 0.97f) * 60f);
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(distance - 0.965f) * 80f) * 0.6f;
                    SetMaskPixel(mask, x, y, Mathf.Max(alpha, ring));
                }
            }
            mask.Apply();
            RawImage circle = UiKit.Node(scope.transform, "Circle").gameObject.AddComponent<RawImage>();
            circle.texture = mask;
            circle.raycastTarget = false;
            RectTransform circleRect = circle.rectTransform;
            circleRect.anchorMin = new Vector2(0.5f, 0.04f);
            circleRect.anchorMax = new Vector2(0.5f, 0.96f);
            circleRect.sizeDelta = new Vector2(0f, 0f);
            scopeCircle = circleRect;
            Image topBar = UiKit.Block(scope.transform, Color.black);
            topBar.rectTransform.anchorMin = new Vector2(0f, 0.96f);
            topBar.rectTransform.anchorMax = new Vector2(1f, 1f);
            topBar.rectTransform.offsetMin = Vector2.zero;
            topBar.rectTransform.offsetMax = Vector2.zero;
            Image bottomBar = UiKit.Block(scope.transform, Color.black);
            bottomBar.rectTransform.anchorMin = new Vector2(0f, 0f);
            bottomBar.rectTransform.anchorMax = new Vector2(1f, 0.04f);
            bottomBar.rectTransform.offsetMin = Vector2.zero;
            bottomBar.rectTransform.offsetMax = Vector2.zero;
            for (int side = 0; side < 2; side++)
            {
                Image bar = UiKit.Block(circleRect, Color.black);
                RectTransform rect = bar.rectTransform;
                if (side == 0)
                {
                    rect.anchorMin = new Vector2(0f, 0f);
                    rect.anchorMax = new Vector2(0f, 1f);
                    rect.pivot = new Vector2(1f, 0.5f);
                }
                else
                {
                    rect.anchorMin = new Vector2(1f, 0f);
                    rect.anchorMax = new Vector2(1f, 1f);
                    rect.pivot = new Vector2(0f, 0.5f);
                }
                rect.sizeDelta = new Vector2(2000f, 0f);
                rect.anchoredPosition = Vector2.zero;
            }
            Color line = new Color(0f, 0f, 0f, 0.9f);
            ScopeLine(circleRect, new Vector2(0.02f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -1f), new Vector2(-12f, 1f), line);
            ScopeLine(circleRect, new Vector2(0.5f, 0.5f), new Vector2(0.98f, 0.5f), new Vector2(12f, -1f), new Vector2(0f, 1f), line);
            ScopeLine(circleRect, new Vector2(0.5f, 0.02f), new Vector2(0.5f, 0.5f), new Vector2(-1f, 0f), new Vector2(1f, -12f), line);
            ScopeLine(circleRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.98f), new Vector2(-0.5f, 12f), new Vector2(0.5f, 0f), line);
            for (int i = 1; i < 5; i++)
            {
                Image tick = UiKit.Block(circleRect, line);
                UiKit.Place(tick.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -i * 22f), new Vector2(12f, 1f));
            }
            Image dot = UiKit.Block(circleRect, new Color(1f, 0.2f, 0.2f));
            UiKit.Place(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 3f));
            scope.SetActive(false);
        }

        static void SetMaskPixel(Texture2D target, int x, int y, float alpha)
        {
            target.SetPixel(x, y, new Color(0f, 0f, 0f, alpha));
        }

        void ScopeLine(RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            Image line = UiKit.Block(parent, color);
            RectTransform rect = line.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        void BuildCrosshair()
        {
            crosshair = UiKit.Node(root, "Crosshair");
            UiKit.Place(crosshair, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            for (int i = 0; i < 4; i++)
            {
                Image tick = UiKit.Block(crosshair, Color.white);
                Outline outline = tick.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.6f);
                outline.effectDistance = new Vector2(1f, 1f);
                crossTicks.Add(tick.rectTransform);
                crossImages.Add(tick);
            }
            crossDot = UiKit.Block(crosshair, Color.white);
            crossDot.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.6f);
            UiKit.Place(crossDot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 3f));
            hitMarker = UiKit.Node(root, "HitMarker");
            UiKit.Place(hitMarker, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Vector2[] directions = new Vector2[] { new Vector2(1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(-1f, -1f) };
            foreach (Vector2 direction in directions)
            {
                Image tick = UiKit.Block(hitMarker, Color.white);
                RectTransform rect = tick.rectTransform;
                UiKit.Place(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), direction.normalized * 11f, new Vector2(2.5f, 9f));
                rect.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg);
                hitImages.Add(tick);
            }
            hitMarker.gameObject.SetActive(false);
        }

        void BuildPause()
        {
            pausePanel = UiKit.Panel(root, new Color(0.05f, 0.06f, 0.08f, 0.97f));
            UiKit.Place(pausePanel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 520f));
            RectTransform buttons = UiKit.VBox(pausePanel.transform, 8f, 0);
            UiKit.Place(buttons, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector2(190f, 300f));
            buttons.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            UiKit.Size(UiKit.Label(buttons, "PAUSED", 26, UiKit.Accent), -1f, 34f, -1f);
            UiKit.Button(buttons, "RESUME", 18, delegate { SetPaused(false); });
            UiKit.Button(buttons, "LOADOUT", 18, delegate { PauseShow("loadout"); });
            UiKit.Button(buttons, "SETTINGS", 18, delegate { PauseShow("settings"); });
            string leave = "MAIN MENU";
            if (Net.IsOnline())
            {
                leave = "LEAVE MATCH";
            }
            UiKit.Button(buttons, leave, 18, Game.GoToMenu);
            RectTransform area = UiKit.Node(pausePanel.transform, "Content");
            UiKit.Stretch(area);
            area.offsetMin = new Vector2(226f, 18f);
            area.offsetMax = new Vector2(-18f, -18f);
            pauseContent = area;
            pausePanel.gameObject.SetActive(false);
        }

        void PauseShow(string which)
        {
            if (pauseLoadout != null)
            {
                Destroy(pauseLoadout);
                pauseLoadout = null;
            }
            UiKit.Clear(pauseContent);
            RectTransform scroll = UiKit.ScrollArea(pauseContent);
            if (which == "loadout")
            {
                pauseLoadout = scroll.gameObject.AddComponent<LoadoutPanel>();
                pauseLoadout.Build(scroll);
                UiKit.Label(scroll, "Changes apply on your next respawn.", 13, UiKit.Dim);
            }
            else
            {
                SettingsPanel.Build(scroll);
            }
        }

        void SetPaused(bool paused)
        {
            menuOpen = paused;
            if (!Net.IsOnline())
            {
                if (paused)
                {
                    Time.timeScale = 0f;
                }
                else
                {
                    Time.timeScale = 1f;
                }
            }
            pausePanel.gameObject.SetActive(paused);
            if (paused)
            {
                PauseShow("settings");
            }
            GameInput.CaptureMouse(!paused);
        }

        void Update()
        {
            if (match == null || player == null)
            {
                return;
            }
            float delta = Time.unscaledDeltaTime;
            if (GameInput.Pressed(GameInput.KeyPause) && match.State != TdmMatch.StateEnded && match.State != TdmMatch.StateLoading)
            {
                SetPaused(!menuOpen);
            }
            else if (GameInput.AnyMousePressed() && !menuOpen && (match.State == TdmMatch.StatePlaying || match.State == TdmMatch.StateCountdown) && !GameInput.MouseCaptured())
            {
                GameInput.CaptureMouse(true);
            }
            Weapon weapon = player.CurrentWeapon();
            healthFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(player.Health / player.MaxHealth), 1f);
            healthLabel.text = Mathf.CeilToInt(player.Health).ToString();
            if (player.Health < 35f && player.Alive)
            {
                healthLabel.color = new Color(1f, 0.35f, 0.3f);
            }
            else
            {
                healthLabel.color = UiKit.TextColor;
            }
            if (weapon.IsReloading)
            {
                ammoLabel.text = "RELOADING";
                ammoLabel.fontSize = 24;
            }
            else
            {
                ammoLabel.text = weapon.Ammo + " / " + weapon.Data.MagazineSize;
                ammoLabel.fontSize = 40;
            }
            Weapon other = player.Weapons[1 - player.WeaponIndex];
            string otherKey = "2";
            if (player.WeaponIndex == 1)
            {
                otherKey = "1";
            }
            weaponLabel.text = weapon.Data.DisplayName + "  [" + WeaponData.ModeLabels[weapon.FireMode()] + "]\n" + otherKey + ": " + other.Data.DisplayName;
            for (int team = 0; team < 2; team++)
            {
                scoreLabels[team].text = Game.TeamNames[team] + "  " + match.Scores[team];
            }
            int seconds = Mathf.CeilToInt(match.TimeLeft);
            timerLabel.text = (seconds / 60) + ":" + (seconds % 60).ToString("00");
            for (int i = feedLife.Count - 1; i >= 0; i--)
            {
                feedLife[i] -= delta;
                Color color = feedLines[i].color;
                color.a = Mathf.Clamp01(feedLife[i]);
                feedLines[i].color = color;
                if (feedLife[i] <= 0f)
                {
                    Destroy(feedLines[i].gameObject);
                    feedLines.RemoveAt(i);
                    feedLife.RemoveAt(i);
                }
            }
            damageFlash = Mathf.Max(damageFlash - delta * 1.8f, 0f);
            float steady = 0f;
            if (player.Alive && player.Health < 50f)
            {
                steady = (1f - player.Health / 50f) * 0.6f;
            }
            damageVignette.color = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(damageFlash, steady)));
            hitMarkerLeft = Mathf.Max(hitMarkerLeft - delta, 0f);
            UpdateCenter(delta);
            bool showClick = !menuOpen && player.Alive && (match.State == TdmMatch.StatePlaying || match.State == TdmMatch.StateCountdown) && !GameInput.MouseCaptured() && player.RequireMouseCapture;
            clickLabel.gameObject.SetActive(showClick);
            if (Net.IsOnline())
            {
                string text = "ROOM " + Net.Instance.RoomCode + "   " + Net.Instance.HumanCount() + "/" + Net.MaxHumans + " players";
                if (Net.IsClient() && match.Network != null)
                {
                    text += "   " + (int)match.Network.PingMs + " ms";
                }
                else if (Net.IsHost())
                {
                    text += "   (you are the host)";
                }
                netLabel.text = text;
            }
            fpsFrames += 1;
            fpsTimer += delta;
            if (fpsTimer >= 0.5f)
            {
                fpsShown = Mathf.RoundToInt(fpsFrames / fpsTimer);
                fpsFrames = 0;
                fpsTimer = 0f;
            }
            fpsLabel.gameObject.SetActive(Game.GetBool("show_fps"));
            fpsLabel.text = fpsShown + " FPS";
            bool showBoard = GameInput.Held(GameInput.KeyScoreboard) && !menuOpen && match.State != TdmMatch.StateEnded;
            scoreboard.gameObject.SetActive(showBoard);
            if (showBoard)
            {
                boardRefresh -= delta;
                if (boardRefresh <= 0f)
                {
                    boardRefresh = 0.3f;
                    FillScoreboard(scoreboardBody);
                }
            }
            UpdateOverlay(weapon);
        }

        void UpdateCenter(float delta)
        {
            killTextLeft = Mathf.Max(killTextLeft - delta, 0f);
            if (match.State == TdmMatch.StateLoading)
            {
                centerLabel.text = "LOADING...";
                subLabel.text = "Building navigation";
            }
            else if (match.State == TdmMatch.StateCountdown)
            {
                centerLabel.text = Mathf.CeilToInt(match.CountdownLeft).ToString();
                subLabel.text = "Team " + Game.TeamNames[player.Team] + "  -  first to " + TdmMatch.KillLimit + " kills";
            }
            else if (match.State == TdmMatch.StatePlaying)
            {
                if (!player.Alive)
                {
                    centerLabel.text = "ELIMINATED";
                    if (Net.IsClient())
                    {
                        subLabel.text = "Respawning...";
                    }
                    else
                    {
                        subLabel.text = "Respawning in " + match.PlayerRespawnIn().ToString("0.0");
                    }
                }
                else if (killTextLeft <= 0f)
                {
                    centerLabel.text = "";
                    subLabel.text = "";
                }
            }
            else
            {
                centerLabel.text = "";
                subLabel.text = "";
            }
        }

        void UpdateOverlay(Weapon weapon)
        {
            if (hintLabel != null)
            {
                hintLabel.text = player.VehicleHint();
            }
            bool scoped = player.IsScoped();
            scope.SetActive(scoped);
            if (scoped && scopeCircle != null)
            {
                float circleHeight = scopeCircle.rect.height;
                if (circleHeight < 1f)
                {
                    circleHeight = ((RectTransform)root).rect.height * 0.92f;
                }
                scopeCircle.sizeDelta = new Vector2(circleHeight, 0f);
            }
            bool showCross = !scoped && player.Alive && match.State != TdmMatch.StateEnded;
            float alpha = 1f;
            if (!player.IsThirdPerson)
            {
                alpha = 1f - Mathf.SmoothStep(0.3f, 0.9f, player.AimAmount);
            }
            crosshair.gameObject.SetActive(showCross && alpha > 0.02f);
            if (crosshair.gameObject.activeSelf)
            {
                float scale = ((RectTransform)root).rect.height * 0.5f;
                float spread = weapon.CurrentSpread() * Mathf.Deg2Rad;
                float gap = Mathf.Tan(spread) / Mathf.Tan(player.ViewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * scale + 3f;
                Vector2[] directions = new Vector2[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down };
                for (int i = 0; i < 4; i++)
                {
                    Vector2 direction = directions[i];
                    RectTransform tick = crossTicks[i];
                    tick.anchoredPosition = direction * (gap + 4.5f);
                    if (Mathf.Abs(direction.x) > 0.5f)
                    {
                        tick.sizeDelta = new Vector2(9f, 2f);
                    }
                    else
                    {
                        tick.sizeDelta = new Vector2(2f, 9f);
                    }
                    crossImages[i].color = new Color(1f, 1f, 1f, 0.95f * alpha);
                }
                crossDot.color = new Color(1f, 1f, 1f, 0.95f * alpha);
            }
            hitMarker.gameObject.SetActive(hitMarkerLeft > 0f);
            if (hitMarkerLeft > 0f)
            {
                Color color = hitColor;
                color.a = Mathf.Clamp01(hitMarkerLeft / 0.12f);
                foreach (Image image in hitImages)
                {
                    image.color = color;
                }
            }
        }

        void OnDealtDamage(Combatant victim, float amount, bool headshot, bool killed)
        {
            if (killed)
            {
                hitMarkerLeft = 0.22f;
                hitColor = new Color(1f, 0.25f, 0.2f);
                Sfx.Play2D("kill", -4f);
                centerLabel.text = "";
                string suffix = "";
                if (headshot)
                {
                    suffix = "  (HEADSHOT)";
                }
                subLabel.text = "ELIMINATED  " + victim.DisplayName + suffix;
                killTextLeft = 1.6f;
            }
            else if (headshot)
            {
                hitMarkerLeft = 0.14f;
                hitColor = new Color(1f, 0.8f, 0.2f);
                Sfx.Play2D("headshot", -5f);
            }
            else
            {
                hitMarkerLeft = 0.14f;
                hitColor = Color.white;
                Sfx.Play2D("hit", -7f);
            }
        }

        void OnDamaged(float amount, Combatant attacker, bool headshot)
        {
            damageFlash = Mathf.Clamp(damageFlash + amount / 60f, 0.25f, 1f);
            Sfx.Play2D("hurt", -4f);
        }

        void OnKillFeed(Combatant killer, Combatant victim, WeaponData weapon, bool headshot)
        {
            string killerText = "?";
            if (killer != null)
            {
                killerText = "<color=#" + UiKit.Hex(Game.TeamColors[killer.Team]) + ">" + killer.DisplayName + "</color>";
            }
            string weaponText = "killed";
            if (weapon != null)
            {
                weaponText = weapon.DisplayName;
            }
            if (headshot)
            {
                weaponText += " (HS)";
            }
            Text line = UiKit.Label(feed, killerText + "  <color=#aaaaaa>" + weaponText + "</color>  <color=#" + UiKit.Hex(Game.TeamColors[victim.Team]) + ">" + victim.DisplayName + "</color>", 15, UiKit.TextColor);
            line.alignment = TextAnchor.MiddleRight;
            UiKit.Size(line, 420f, 22f, -1f);
            feedLines.Add(line);
            feedLife.Add(FeedLifetime);
            if (feedLines.Count > FeedMax)
            {
                Destroy(feedLines[0].gameObject);
                feedLines.RemoveAt(0);
                feedLife.RemoveAt(0);
            }
        }

        void OnStateChanged(int state)
        {
            if (state == TdmMatch.StateEnded)
            {
                ShowEndScreen();
            }
        }

        void FillScoreboard(RectTransform body)
        {
            UiKit.Clear(body);
            for (int team = 0; team < 2; team++)
            {
                RectTransform column = UiKit.VBox(body, 4f, 0);
                UiKit.Size(column, -1f, -1f, 1f);
                UiKit.Size(UiKit.Label(column, Game.TeamNames[team] + "   " + match.Scores[team], 20, Game.TeamColors[team]), -1f, 28f, -1f);
                BoardRow(column, "Name", "K", "D", "HS", UiKit.Dim);
                foreach (Combatant fighter in match.TeamRoster(team))
                {
                    Color color = UiKit.TextColor;
                    if (fighter == player)
                    {
                        color = UiKit.Accent;
                    }
                    BoardRow(column, fighter.DisplayName, fighter.Kills.ToString(), fighter.Deaths.ToString(), fighter.Headshots.ToString(), color);
                }
            }
        }

        void BoardRow(Transform column, string name, string kills, string deaths, string headshots, Color color)
        {
            RectTransform row = UiKit.HBox(column, 4f);
            UiKit.Size(UiKit.Label(row, name, 16, color), -1f, 24f, 1f);
            foreach (string text in new string[] { kills, deaths, headshots })
            {
                Text cell = UiKit.Label(row, text, 16, color);
                cell.alignment = TextAnchor.MiddleRight;
                UiKit.Size(cell, 44f, 24f, 0f);
            }
        }

        void ShowEndScreen()
        {
            pausePanel.gameObject.SetActive(false);
            menuOpen = false;
            Time.timeScale = 1f;
            Image panel = UiKit.Panel(root, new Color(0.05f, 0.06f, 0.08f, 0.96f));
            UiKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 500f));
            endPanel = panel.gameObject;
            string title = "DRAW";
            Color color = UiKit.TextColor;
            if (match.Winner == player.Team)
            {
                title = "VICTORY";
                color = UiKit.Accent;
            }
            else if (match.Winner >= 0)
            {
                title = "DEFEAT";
                color = new Color(1f, 0.35f, 0.3f);
            }
            Text heading = UiKit.Label(panel.transform, title, 52, color);
            heading.alignment = TextAnchor.MiddleCenter;
            UiKit.Place(heading.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(680f, 64f));
            RectTransform board = UiKit.HBox(panel.transform, 24f);
            board.anchorMin = new Vector2(0f, 0f);
            board.anchorMax = new Vector2(1f, 1f);
            board.offsetMin = new Vector2(20f, 80f);
            board.offsetMax = new Vector2(-20f, -90f);
            board.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            board.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            FillScoreboard(board);
            RectTransform buttons = UiKit.HBox(panel.transform, 12f);
            UiKit.Place(buttons, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(560f, 46f));
            buttons.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            if (Net.IsClient())
            {
                UiKit.Size(UiKit.Label(buttons, "Waiting for the host to start the next match...", 16, UiKit.Dim), 360f, 40f, 0f);
            }
            else
            {
                UiKit.Size(UiKit.Button(buttons, "PLAY AGAIN", 18, Game.StartMatch), 180f, 44f, 0f);
            }
            string leave = "MAIN MENU";
            if (Net.IsOnline())
            {
                leave = "LEAVE";
            }
            UiKit.Size(UiKit.Button(buttons, leave, 18, Game.GoToMenu), 180f, 44f, 0f);
        }
    }
}
