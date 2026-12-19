using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using EcoGuardian.Core;

namespace EcoGuardian
{
    // Presentation is deliberately independent of the deterministic simulation.
    public sealed class GuardianGame : MonoBehaviour
    {
        const float Width = 1600, Height = 1000, Cell = 56, BX = 48, BY = 190;
        readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, AudioClip> audioCache = new Dictionary<string, AudioClip>();
        readonly Dictionary<EnemyKind, Texture2D> enemyTexCache = new Dictionary<EnemyKind, Texture2D>();
        readonly GuardianVfx vfx = new GuardianVfx();

        readonly string[] towerNames = { "Cây Gai", "Nấm Băng", "Hoa Sinh Khí", "Quả Nổ", "Cây Độc" };
        readonly string[] towerHints = { "Sát thương đơn • tầm 3", "Làm chậm • đóng băng", "Sinh Khí mỗi 10 giây", "Bẫy diện rộng • ô vàng", "Độc xuyên giáp • tầm 3" };
        readonly string[] skillNames = { "Mưa Rừng", "Rễ Đại Ngàn", "Sức Mạnh Cổ Thụ" };
        readonly string[] enemySprites = { "enemy_scout", "enemy_lumber", "enemy_drone", "enemy_bulldozer", "enemy_jammer", "enemy_heavy", "enemy_toxic", "enemy_fire", "enemy_titan" };
        readonly string[] towerSprites = { "thorn", "frost", "bloom", "bomb", "poison" };

        SaveData save;
        Simulation game;
        string screen = "menu";
        int choosing = -1, skill = -1;
        Tower selected;
        public string entryScreen = "menu";
        bool resultSaved, showHelp, showSettings, titanSeen;
        float shakeLeft;
        int introStep = -1;
        float menuTime;
        int lastKills, lastWave;
        AudioSource music, sound;
        string saveWarning = "";
        float warningTimer;

        GUIStyle label, labelCenter, labelRight, small, smallCenter, smallBold, title, heroTitle, subtitle, button, badge, popupStyle, bannerTitle, bannerSub;
        Texture2D white;
        Vector2 pointer;
        float scale;
        bool stylesReady;

        readonly Color ink = new Color(0.87f, 0.93f, 0.86f);
        readonly Color muted = new Color(0.54f, 0.68f, 0.62f);
        readonly Color gold = new Color(0.95f, 0.78f, 0.44f);
        readonly Color mint = new Color(0.54f, 0.86f, 0.67f);
        readonly Color panelBg = new Color(0.06f, 0.14f, 0.12f, 0.94f);
        readonly Color panelBorder = new Color(0.28f, 0.44f, 0.36f, 0.95f);
        readonly Color cardBg = new Color(0.08f, 0.18f, 0.15f, 0.95f);

        string SavePath
        {
            get
            {
                string dir = Environment.GetEnvironmentVariable("ECO_GUARDIAN_SAVE_DIR");
                return Path.Combine(string.IsNullOrEmpty(dir) ? Application.persistentDataPath : dir, "eco-guardian-save.json");
            }
        }

        public static SaveData LoadSaveFromDisk(string savePath, out string warning)
        {
            warning = "";
            if (TryReadSaveFile(savePath, out var primary)) return primary;

            if (File.Exists(savePath))
            {
                if (TryReadSaveFile(savePath + ".bak", out var backup))
                {
                    try
                    {
                        File.WriteAllText(savePath, JsonUtility.ToJson(backup, true));
                    }
                    catch { /* Keep recovered state even if disk write fails */ }
                    warning = "Đã khôi phục tiến trình từ bản sao lưu (.bak).";
                    return backup;
                }
                warning = "Không đọc được bản lưu. Đang dùng tiến trình mới.";
            }
            return new SaveData();
        }

        static bool TryReadSaveFile(string path, out SaveData data)
        {
            data = null;
            try
            {
                if (!File.Exists(path)) return false;
                string raw = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(raw)) return false;
                var parsed = JsonUtility.FromJson<SaveData>(raw);
                if (parsed == null) return false;
                parsed.Sanitize();
                data = parsed;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Save read failed (" + path + "): " + ex.Message);
                return false;
            }
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            white = Texture2D.whiteTexture;
            save = LoadSaveFromDisk(SavePath, out saveWarning);
            if (!string.IsNullOrEmpty(saveWarning)) warningTimer = 6f;

            music = gameObject.AddComponent<AudioSource>();
            sound = gameObject.AddComponent<AudioSource>();
            music.clip = Resources.Load<AudioClip>("Audio/forest");
            music.loop = true;
            music.volume = 0.45f;
            if (save.music && music.clip != null) music.Play();

            screen = entryScreen;
            game = new Simulation(Campaign.Create(1), save);
            vfx.Reset(1);

            var cam = Camera.main;
            if (cam == null)
            {
                var cameraObject = new GameObject("Main Camera");
                cameraObject.tag = "MainCamera";
                cam = cameraObject.AddComponent<Camera>();
                cam.orthographic = true;
                cameraObject.AddComponent<AudioListener>();
            }
            cam.backgroundColor = new Color(0.025f, 0.08f, 0.075f);
        }

        void Persist()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
                string temp = SavePath + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(save, true));
                if (File.Exists(SavePath)) File.Copy(SavePath, SavePath + ".bak", true);
                File.Copy(temp, SavePath, true);
                File.Delete(temp);
            }
            catch (Exception ex)
            {
                saveWarning = "Không lưu được tiến trình: " + ex.Message;
                warningTimer = 6f;
                Debug.LogWarning(saveWarning);
            }
        }

        void Cue(string name)
        {
            if (!save.sfx) return;
            if (!audioCache.TryGetValue(name, out var clip))
            {
                clip = Resources.Load<AudioClip>("Audio/" + name);
                audioCache[name] = clip;
            }
            if (clip != null) sound.PlayOneShot(clip);
        }

        void Update()
        {
            float unscaled = Time.unscaledDeltaTime;
            menuTime += unscaled;
            if (warningTimer > 0) warningTimer = Mathf.Max(0, warningTimer - unscaled);

            if (screen == "play")
            {
                shakeLeft = Mathf.Max(0, shakeLeft - unscaled);
                if (introStep >= 0) return;

                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    if (showHelp) showHelp = false;
                    else if (showSettings) showSettings = false;
                    else if (choosing >= 0 || skill >= 0 || selected != null) { choosing = -1; skill = -1; selected = null; }
                    else game.TogglePause();
                }
                if (Input.GetMouseButtonDown(1)) { choosing = -1; skill = -1; selected = null; }

                HandleHotkeys();

                // Fixed-size substeps keep spawn cadence/status integration stable on frame hitches.
                float remaining = Mathf.Min(unscaled, 0.25f);
                float simDelta = 0f;
                while (remaining > 0)
                {
                    float dt = Mathf.Min(remaining, 1f / 60f);
                    float before = game.Elapsed;
                    game.Tick(dt);
                    simDelta += game.Elapsed - before;
                    remaining -= dt;
                }

                if (game.Tutorial >= 1 && choosing >= 0 && game.Tutorial < 4) choosing = -1;
                vfx.Sync(game, simDelta, unscaled);

                if (!titanSeen && game.Enemies.Exists(e => e.kind == EnemyKind.Titan)) { titanSeen = true; shakeLeft = 1f; }
                if (game.TreeFlash > 0) shakeLeft = Mathf.Max(shakeLeft, 0.22f);
                if (game.Kills > lastKills) { Cue("hit"); lastKills = game.Kills; }
                if (game.Wave > lastWave) { Cue("wave"); lastWave = game.Wave; }
                if (game.State == Phase.Victory && !resultSaved) { Persist(); resultSaved = true; }
            }
        }

        void HandleHotkeys()
        {
            if (showHelp || showSettings || game.State == Phase.Paused || game.State == Phase.Victory || game.State == Phase.Defeat) return;
            for (int i = 0; i < 5; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) && Rules.TowerUnlocked((TowerKind)i, game.Level.index))
                {
                    choosing = choosing == i ? -1 : i;
                    skill = -1;
                    selected = null;
                }
            }
            if (Input.GetKeyDown(KeyCode.Q)) TryArmOrCastSkill(0);
            if (Input.GetKeyDown(KeyCode.W)) TryArmOrCastSkill(1);
            if (Input.GetKeyDown(KeyCode.E)) TryArmOrCastSkill(2);
            if (Input.GetKeyDown(KeyCode.Space) && game.State == Phase.Prepare)
            {
                if (game.StartWave()) Cue("wave");
            }
        }

        void TryArmOrCastSkill(int idx)
        {
            if (!Rules.SkillUnlocked((Skill)idx, game.Level.index) || game.State != Phase.Combat || game.Cooldowns[idx] > 0 || game.Energy < Rules.SkillCost[idx]) return;
            if (idx == 2)
            {
                if (game.Cast(Skill.Ancient, new V())) Cue("wave");
            }
            else
            {
                skill = skill == idx ? -1 : idx;
                choosing = -1;
                selected = null;
            }
        }

        public Simulation Session { get { return game; } }

        public void StartStage(int stage)
        {
            if (stage < 1 || stage > 5 || stage > save.unlocked) return;
            var asset = Resources.Load<LevelData>("Levels/Level" + stage.ToString("00"));
            game = new Simulation(asset != null ? asset.configuration : Campaign.Create(stage), save);
            vfx.Reset(stage);
            screen = "play";
            selected = null;
            choosing = -1;
            skill = -1;
            resultSaved = false;
            lastKills = 0;
            lastWave = 0;
            titanSeen = false;
            introStep = stage == 1 ? 0 : -1;
        }

        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            var font = Resources.Load<Font>("Fonts/GuardianSans");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 20, normal = { textColor = ink }, wordWrap = true };
            labelCenter = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            labelRight = new GUIStyle(label) { alignment = TextAnchor.MiddleRight };
            small = new GUIStyle(label) { fontSize = 15, normal = { textColor = muted } };
            smallCenter = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
            smallBold = new GUIStyle(small) { fontStyle = FontStyle.Bold, normal = { textColor = ink } };
            title = new GUIStyle(label) { fontSize = 38, fontStyle = FontStyle.Bold };
            heroTitle = new GUIStyle(title) { fontSize = 68 };
            subtitle = new GUIStyle(label) { fontSize = 17, normal = { textColor = gold }, fontStyle = FontStyle.Bold };
            button = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontSize = 18, fontStyle = FontStyle.Bold };
            badge = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontSize = 11, fontStyle = FontStyle.Bold, wordWrap = false };
            popupStyle = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, fontStyle = FontStyle.Bold, wordWrap = false };
            bannerTitle = new GUIStyle(title) { alignment = TextAnchor.MiddleCenter, fontSize = 24 };
            bannerSub = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = 14 };
        }

        void OnGUI()
        {
            EnsureStyles();
            vfx.EnsureTextures();

            scale = Mathf.Min(Screen.width / Width, Screen.height / Height);
            var offset = new Vector2((Screen.width - Width * scale) * 0.5f, (Screen.height - Height * scale) * 0.5f);
            if (save.shake && shakeLeft > 0) offset += new Vector2(Mathf.Sin(menuTime * 65f), Mathf.Cos(menuTime * 49f)) * 4f;
            GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, Vector3.one * scale);
            pointer = (new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y) - offset) / scale;

            Fill(new Rect(0, 0, Width, Height), new Color(0.024f, 0.068f, 0.064f));
            bool overlay = showHelp || showSettings;
            GUI.enabled = !overlay;

            if (screen == "play")
            {
                GUI.enabled = !overlay && introStep < 0 && game.State != Phase.Paused && game.State != Phase.Victory && game.State != Phase.Defeat;
                DrawGame();
                GUI.enabled = !overlay;
                if (introStep >= 0) Intro();
                if (game.State == Phase.Paused) PausePanel();
                if (game.State == Phase.Victory || game.State == Phase.Defeat) ResultPanel();
            }
            else if (screen == "menu") Menu();
            else if (screen == "levels") LevelSelect();
            else if (screen == "upgrades") Upgrades();

            GUI.enabled = true;
            if (showHelp) Help();
            if (showSettings) Settings();
            if (!string.IsNullOrEmpty(saveWarning) && (warningTimer > 0 || saveWarning.Contains("Không")))
            {
                vfx.DrawRoundedBox(new Rect(48, 956, 760, 32), new Color(0.14f, 0.22f, 0.18f, 0.94f), gold, 1.5f);
                Text(new Rect(62, 960, 732, 24), saveWarning, small, gold);
            }
        }

        void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, white); GUI.color = Color.white; }

        void Text(Rect r, string s, GUIStyle style = null, Color? color = null)
        {
            var st = style ?? label;
            Color old = st.normal.textColor;
            if (color.HasValue) st.normal.textColor = color.Value;
            GUI.Label(r, s, st);
            st.normal.textColor = old;
        }

        void ShadowText(Rect r, string s, GUIStyle style, Color color)
        {
            Text(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), s, style, new Color(0.01f, 0.03f, 0.025f, 0.85f));
            Text(r, s, style, color);
        }

        bool Btn(Rect r, string text, bool enabled = true, bool accent = false)
        {
            bool hovered = enabled && r.Contains(pointer);
            Color fill = !enabled ? new Color(0.06f, 0.10f, 0.09f, 0.85f)
                       : accent ? (hovered ? new Color(0.30f, 0.56f, 0.42f) : new Color(0.21f, 0.45f, 0.34f))
                       : (hovered ? new Color(0.14f, 0.28f, 0.24f) : new Color(0.08f, 0.18f, 0.16f));
            Color border = !enabled ? new Color(0.15f, 0.22f, 0.19f)
                         : accent ? (hovered ? gold : mint)
                         : (hovered ? mint : panelBorder);

            Rect drawR = hovered ? new Rect(r.x, r.y - 1f, r.width, r.height) : r;
            vfx.DrawRoundedBox(drawR, fill, border, 1.5f);
            if (enabled) Fill(new Rect(drawR.x + 10, drawR.y + 2, drawR.width - 20, 1.5f), new Color(1f, 1f, 1f, accent ? 0.22f : 0.08f));

            Color oldBtn = button.normal.textColor;
            button.normal.textColor = enabled ? (accent ? new Color(0.97f, 0.99f, 0.94f) : ink) : new Color(0.42f, 0.52f, 0.48f);
            bool before = GUI.enabled;
            GUI.enabled = before && enabled;
            bool hit = GUI.Button(drawR, text, button);
            GUI.enabled = before;
            button.normal.textColor = oldBtn;
            return hit;
        }

        Texture2D Art(string name)
        {
            if (!art.ContainsKey(name)) art[name] = Resources.Load<Texture2D>("Art/" + name);
            return art[name];
        }

        Texture2D EnemyArt(EnemyKind kind)
        {
            if (!enemyTexCache.TryGetValue(kind, out var tex))
            {
                tex = Art(enemySprites[(int)kind]);
                enemyTexCache[kind] = tex;
            }
            return tex;
        }

        void Sprite(string name, Rect r, Color? tint = null, bool flipX = false)
        {
            int index = Array.IndexOf(towerSprites, name);
            var atlas = Art("turrets-painted");
            if (index >= 0 && atlas != null)
            {
                float aspect = atlas.width / 5f / atlas.height;
                float width = Mathf.Min(r.width, r.height * aspect);
                var target = new Rect(r.x + (r.width - width) * 0.5f, r.y, width, r.height);
                GUI.color = tint ?? Color.white;
                GUI.DrawTextureWithTexCoords(target, atlas, new Rect(index / 5f, 0f, 0.2f, 1f));
                GUI.color = Color.white;
                return;
            }
            var t = Art(name);
            if (t == null) return;
            GUI.color = tint ?? Color.white;
            if (flipX)
            {
                var flipped = new Rect(r.x + r.width, r.y, -r.width, r.height);
                GUI.DrawTexture(flipped, t, ScaleMode.ScaleToFit);
            }
            else
            {
                GUI.DrawTexture(r, t, ScaleMode.ScaleToFit);
            }
            GUI.color = Color.white;
        }

        Vector2 Pos(V v) { return new Vector2(BX + (v.x + 0.5f) * Cell, BY + (v.y + 0.5f) * Cell); }

        void Line(Vector2 a, Vector2 b, float thickness, Color color)
        {
            var old = GUI.matrix;
            float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            GUIUtility.RotateAroundPivot(angle, a);
            Fill(new Rect(a.x, a.y - thickness * 0.5f, (b - a).magnitude, thickness), color);
            GUI.matrix = old;
        }

        void DrawMap(bool interactive)
        {
            var bounds = new Rect(BX, BY, Cell * 20, Cell * 11);
            vfx.DrawRoundedBox(new Rect(BX - 10, BY - 10, bounds.width + 20, bounds.height + 20), new Color(0.05f, 0.12f, 0.10f), new Color(0.32f, 0.48f, 0.36f), 2f);

            GUI.BeginGroup(bounds);
            var localBounds = new Rect(0, 0, bounds.width, bounds.height);
            var bg = Art("battlefield-painted");
            if (bg != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(localBounds, bg, ScaleMode.StretchToFill);
            }
            else
            {
                Fill(localBounds, new Color(0.11f, 0.22f, 0.18f));
            }

            // Subtle stage atmospheric tint
            Color stageWash = game.Level.index == 2 ? new Color(0.05f, 0.14f, 0.18f, 0.16f)
                            : game.Level.index == 3 ? new Color(0.24f, 0.08f, 0.04f, 0.18f)
                            : game.Level.index == 4 ? new Color(0.08f, 0.06f, 0.18f, 0.16f)
                            : game.Level.index == 5 ? new Color(0.04f, 0.12f, 0.12f, 0.18f)
                            : new Color(0f, 0f, 0f, 0f);
            if (stageWash.a > 0) Fill(localBounds, stageWash);

            // Stage 2 forest stream
            Func<V, Vector2> toLocal = v => Pos(v) - new Vector2(BX, BY);
            vfx.DrawStageStream(toLocal, game.Level.index);

            // Layered organic forest path
            foreach (var route in game.Level.routes)
            {
                for (int i = 1; i < route.points.Count; i++)
                {
                    var a = toLocal(route.points[i - 1]);
                    var b = toLocal(route.points[i]);
                    Line(a, b, 46f, new Color(0.06f, 0.11f, 0.09f, 0.72f));
                    Line(a, b, 38f, new Color(0.32f, 0.28f, 0.20f, 0.92f));
                    Line(a, b, 27f, new Color(0.50f, 0.43f, 0.30f, 0.94f));
                    Line(a, b, 6f, new Color(0.62f, 0.54f, 0.37f, 0.55f));
                }
            }

            // Grounded environmental forest props
            vfx.DrawProps(Art("props-painted"), toLocal);
            GUI.EndGroup();

            // Spawn Portals at route entries
            var propsSheet = Art("props-painted");
            foreach (var route in game.Level.routes)
            {
                if (route.points.Count < 2) continue;
                V entry = new V(Mathf.Clamp(route.points[0].x + 0.55f, 0.2f, 18.8f), Mathf.Clamp(route.points[0].y + 0.1f, 0.4f, 9.8f));
                var p = Pos(entry);
                if (propsSheet != null)
                {
                    vfx.DrawContactShadow(new Vector2(p.x, p.y + 12f), 54f, 18f, 0.45f);
                    GUI.DrawTextureWithTexCoords(new Rect(p.x - 28, p.y - 34, 56, 56), propsSheet, new Rect(0.5f, 0f, 0.25f, 0.5f));
                }
                float pulse = 0.55f + 0.45f * Mathf.Sin(menuTime * 4f);
                Text(new Rect(p.x - 16, p.y - 10, 32, 24), route.points[0].y < 0 ? "▼" : "▶", smallBold, new Color(0.95f, 0.58f, 0.38f, pulse));
            }

            // Stylized Build Pads
            for (int pi = 0; pi < game.Level.pads.Count; pi++)
            {
                var p = game.Level.pads[pi];
                var v = Pos(p.position);
                if (p.polluted)
                {
                    vfx.DrawContactShadow(v + new Vector2(0, 8), 52, 22, 0.5f);
                    if (propsSheet != null)
                    {
                        GUI.DrawTextureWithTexCoords(new Rect(v.x - 27, v.y - 26, 54, 54), propsSheet, new Rect(0.75f, 0f, 0.25f, 0.5f));
                    }
                    else
                    {
                        vfx.DrawRoundedBox(new Rect(v.x - 23, v.y - 23, 46, 46), new Color(0.28f, 0.14f, 0.32f), new Color(0.68f, 0.42f, 0.72f), 2f);
                    }
                    continue;
                }

                Color padFill = p.trap ? new Color(0.24f, 0.19f, 0.10f, 0.92f) : new Color(0.11f, 0.22f, 0.17f, 0.92f);
                Color padRim = p.trap ? new Color(0.84f, 0.66f, 0.34f) : new Color(0.45f, 0.74f, 0.54f);
                vfx.DrawContactShadow(v + new Vector2(0, 6), 54, 24, 0.42f);
                vfx.DrawRoundedBox(new Rect(v.x - 23, v.y - 23, 46, 46), padFill, padRim, 1.8f);
                vfx.DrawRoundedBox(new Rect(v.x - 18, v.y - 18, 36, 36), new Color(0.08f, 0.15f, 0.12f, 0.85f), new Color(padRim.r, padRim.g, padRim.b, 0.35f), 1f);

                bool hasTower = game.Towers.Exists(t => t.pad == pi);
                if (!hasTower)
                {
                    Line(v + new Vector2(-7, 0), v + new Vector2(7, 0), 2f, padRim);
                    Line(v + new Vector2(0, -7), v + new Vector2(0, 7), 2f, padRim);
                }
                if (game.Tutorial == 0 && !p.trap && !hasTower && pi == game.Level.pads.FindIndex(x => !x.trap && !x.polluted))
                {
                    float tp = 0.5f + 0.5f * Mathf.Sin(menuTime * 6f);
                    vfx.DrawCrispRing(v, 28f + tp * 4f, new Color(mint.r, mint.g, mint.b, 0.5f + tp * 0.45f));
                }
            }

            // Towers (with contact shadows, tier base rings, procedural squash/recoil/sway, ultimate glow)
            foreach (var t in game.Towers)
            {
                var p = Pos(game.Level.pads[t.pad].position);
                vfx.DrawContactShadow(p + new Vector2(0, 14), 60 + t.level * 5, 22 + t.level * 2, 0.52f);

                // Tier 1/2/3 arcane ring
                Color tierColor = t.level == 3 ? gold : t.level == 2 ? mint : new Color(0.45f, 0.62f, 0.52f, 0.7f);
                if (t.level >= 2) vfx.DrawCrispRing(p + new Vector2(0, 8), 24f + t.level * 2f, new Color(tierColor.r, tierColor.g, tierColor.b, t.level == 3 ? 0.75f : 0.48f));
                if (game.UltimateLeft > 0 && t.kind != TowerKind.Bloom && t.kind != TowerKind.Bomb)
                {
                    float up = 0.5f + 0.5f * Mathf.Sin(menuTime * 7f + t.pad);
                    GUI.color = new Color(1f, 0.85f, 0.42f, 0.25f + up * 0.22f);
                    GUI.DrawTexture(new Rect(p.x - 38, p.y - 38, 76, 76), vfx.SoftCircle);
                    GUI.color = Color.white;
                }
                if (game.Tutorial == 2 && t.kind == TowerKind.Thorn)
                {
                    float tp = 0.5f + 0.5f * Mathf.Sin(menuTime * 6f);
                    vfx.DrawCrispRing(p, 34f + tp * 5f, new Color(gold.r, gold.g, gold.b, 0.6f + tp * 0.4f));
                }

                Vector2 animScale = vfx.TowerScaleAndRecoil(t.pad, out float recoilY, out float sway);
                float baseSize = 72 + t.level * 5;
                float w = baseSize * animScale.x;
                float h = baseSize * animScale.y;
                var oldMat = GUI.matrix;
                GUIUtility.RotateAroundPivot(sway * 0.5f, p + new Vector2(0, 12));
                Color tTint = t.locked > 0 ? new Color(0.62f, 0.66f, 0.74f) : t.jammed ? new Color(0.84f, 0.76f, 0.96f) : Color.white;
                Sprite(towerSprites[(int)t.kind], new Rect(p.x - w * 0.5f, p.y - h + 28 + recoilY, w, h), tTint);
                GUI.matrix = oldMat;

                // Tier orbs
                for (int lv = 0; lv < t.level; lv++)
                {
                    float ox = p.x - (t.level - 1) * 5.5f + lv * 11f;
                    GUI.color = tierColor;
                    GUI.DrawTexture(new Rect(ox - 4.5f, p.y + 20f, 9f, 9f), vfx.SoftCircle);
                }
                GUI.color = Color.white;

                // Bomb recharge bar
                if (t.kind == TowerKind.Bomb && game.State == Phase.Combat)
                {
                    float frac = Mathf.Clamp01(t.clock / game.Interval(t));
                    Fill(new Rect(p.x - 16, p.y + 15, 32, 3), new Color(0.1f, 0.14f, 0.12f));
                    Fill(new Rect(p.x - 16, p.y + 15, 32 * frac, 3), frac >= 0.98f ? gold : new Color(0.85f, 0.58f, 0.30f));
                }

                if (t.locked > 0)
                {
                    vfx.DrawRoundedBox(new Rect(p.x - 32, p.y - 68, 64, 18), new Color(0.22f, 0.10f, 0.08f, 0.92f), new Color(0.95f, 0.45f, 0.30f), 1f);
                    Text(new Rect(p.x - 32, p.y - 68, 64, 18), "KHÓA " + t.locked.ToString("0.0"), badge, new Color(1f, 0.72f, 0.52f));
                }
                else if (t.jammed)
                {
                    vfx.DrawRoundedBox(new Rect(p.x - 28, p.y - 66, 56, 18), new Color(0.18f, 0.12f, 0.28f, 0.92f), new Color(0.76f, 0.58f, 0.95f), 1f);
                    Text(new Rect(p.x - 28, p.y - 66, 56, 18), "NHIỄU", badge, new Color(0.86f, 0.72f, 1f));
                }
            }

            // Fires (animated 4-frame fx-spritesheet Row 0)
            var fxSheet = Art("fx-spritesheet");
            foreach (var f in game.Fires)
            {
                var p = Pos(f.position);
                if (f.warning > 0)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(menuTime * 10f);
                    vfx.DrawCrispRing(p, 26f + pulse * 4f, new Color(1f, 0.65f, 0.22f, 0.7f + pulse * 0.3f));
                    ShadowText(new Rect(p.x - 20, p.y - 16, 40, 32), Mathf.CeilToInt(f.warning).ToString(), labelCenter, gold);
                }
                else
                {
                    vfx.DrawFireAnim(fxSheet, p, 62f);
                    vfx.DrawCrispRing(p, 27f, new Color(0.95f, 0.38f, 0.16f, 0.7f));
                }
            }

            // Enemies (with contact shadow, facing, walk/hover bobbing, hit-flash, status badges, framed HP bars)
            foreach (var e in game.Enemies)
            {
                if (e.removed) continue;
                var p = Pos(e.position);
                bool hover = e.kind == EnemyKind.Speed || e.kind == EnemyKind.Jammer;
                float size = e.kind == EnemyKind.Titan ? 104f : e.Boss ? 78f : 48f;
                float bob = hover ? Mathf.Sin(menuTime * 4.5f + e.id) * 4.5f : Mathf.Abs(Mathf.Sin(e.progress * 10f)) * 2.5f;

                vfx.DrawContactShadow(p + new Vector2(0, hover ? size * 0.42f : size * 0.32f), size * 0.78f, size * 0.28f, hover ? 0.34f : 0.48f);

                if (e.kind == EnemyKind.Jammer) vfx.DrawCrispRing(p, Cell * 2.5f, new Color(0.66f, 0.52f, 0.92f, 0.35f), true);
                if (e.shockWarning > 0)
                {
                    float sp = 1f - e.shockWarning / 2f;
                    GUI.color = new Color(1f, 0.48f, 0.22f, 0.18f + sp * 0.22f);
                    GUI.DrawTexture(new Rect(p.x - Cell * 3f, p.y - Cell * 3f, Cell * 6f, Cell * 6f), vfx.SoftCircle);
                    GUI.color = Color.white;
                    vfx.DrawCrispRing(p, Cell * 3f, new Color(1f, 0.52f, 0.25f, 0.9f));
                }
                if (e.kind == EnemyKind.Titan && e.phase == 3)
                {
                    GUI.color = new Color(1f, 0.28f, 0.18f, 0.28f + 0.15f * Mathf.Sin(menuTime * 12f));
                    GUI.DrawTexture(new Rect(p.x - 68, p.y - 68, 136, 136), vfx.SoftCircle);
                    GUI.color = Color.white;
                }

                bool flashing = vfx.IsEnemyFlashing(e.id);
                Color tint = flashing ? new Color(1.6f, 1.6f, 1.5f)
                           : e.rootTime > 0 ? new Color(0.60f, 0.88f, 1f)
                           : e.poisonTime > 0 ? new Color(0.64f, 1f, 0.52f)
                           : e.slowTime > 0 ? new Color(0.70f, 0.92f, 1f)
                           : Color.white;

                var tex = EnemyArt(e.kind);
                bool flipX = vfx.IsEnemyFlipped(e.id);
                if (tex != null)
                {
                    GUI.color = tint;
                    var er = flipX ? new Rect(p.x + size * 0.5f, p.y - size * 0.5f - bob, -size, size)
                                   : new Rect(p.x - size * 0.5f, p.y - size * 0.5f - bob, size, size);
                    GUI.DrawTexture(er, tex, ScaleMode.ScaleToFit);
                    GUI.color = Color.white;
                }

                if (e.poisonTime > 0) vfx.DrawCrispRing(p - new Vector2(0, bob), size * 0.44f, new Color(0.62f, 0.94f, 0.42f, 0.75f));
                if (e.slowTime > 0 && e.rootTime <= 0) vfx.DrawCrispRing(p - new Vector2(0, bob), size * 0.48f, new Color(0.55f, 0.88f, 1f, 0.65f), true);
                if (e.rootTime > 0)
                {
                    vfx.DrawCrispRing(p - new Vector2(0, bob), size * 0.54f, new Color(0.58f, 0.92f, 1f, 0.92f));
                    GUI.color = new Color(0.75f, 0.96f, 1f);
                    GUI.DrawTexture(new Rect(p.x - 10, p.y - 12 - bob, 20, 20), vfx.IceCrystal);
                    GUI.color = Color.white;
                }

                // Framed HP bar
                float barW = e.kind == EnemyKind.Titan ? 74f : e.Boss ? 54f : 38f;
                float barY = p.y - size * 0.5f - 12f - bob;
                Fill(new Rect(p.x - barW * 0.5f - 1, barY - 1, barW + 2, 6), new Color(0.04f, 0.08f, 0.06f, 0.9f));
                Fill(new Rect(p.x - barW * 0.5f, barY, barW * Mathf.Clamp01(e.hp / e.maxHp), 4), e.Boss ? gold : mint);
                if (e.kind == EnemyKind.Bulldozer)
                {
                    GUI.color = new Color(0.85f, 0.88f, 0.92f);
                    GUI.DrawTexture(new Rect(p.x - barW * 0.5f - 13, barY - 3, 11, 11), vfx.ArmorShield);
                    GUI.color = Color.white;
                }
            }

            // Enemy death dissolve ghosts
            vfx.DrawDeaths(null, enemyTexCache, Pos, Cell);

            // Ancient Mother Tree with breathing glow & damage flash
            var tree = Pos(new V(19, 5));
            vfx.DrawContactShadow(tree + new Vector2(0, 20), 140, 44, 0.58f);
            float treeGlow = 0.24f + 0.1f * Mathf.Sin(menuTime * 2.2f);
            GUI.color = game.TreeFlash > 0 ? new Color(1f, 0.45f, 0.35f, 0.45f) : new Color(0.45f, 0.95f, 0.72f, treeGlow);
            GUI.DrawTexture(new Rect(tree.x - 86, tree.y - 105, 172, 172), vfx.SoftCircle);
            float treeScale = 1f + Mathf.Sin(menuTime * 2.1f) * 0.014f;
            float tw = 166f * treeScale;
            Sprite("ancient", new Rect(tree.x - tw * 0.5f, tree.y - tw + 30f, tw, tw), game.TreeFlash > 0 ? new Color(1f, 0.62f, 0.58f) : Color.white);

            // Combat VFX, Popups, Ambient Life
            vfx.DrawCombatBursts(fxSheet, Pos, Cell);
            vfx.DrawPopups(Pos, popupStyle);
            GUI.BeginGroup(bounds);
            vfx.DrawAmbientLife(localBounds, game.Level.index);
            GUI.EndGroup();

            if (!interactive) return;

            // Selected tower range preview
            if (selected != null)
            {
                var sp = Pos(game.Level.pads[selected.pad].position);
                float sr = game.Range(selected) * Cell;
                GUI.color = new Color(0.62f, 0.88f, 0.68f, 0.12f);
                GUI.DrawTexture(new Rect(sp.x - sr, sp.y - sr, sr * 2, sr * 2), vfx.SoftCircle);
                vfx.DrawCrispRing(sp, sr, new Color(0.75f, 0.92f, 0.68f, 0.75f), true);
            }

            // Placement / Skill cursor preview
            var mouseV = new V((pointer.x - BX) / Cell - 0.5f, (pointer.y - BY) / Cell - 0.5f);
            if (bounds.Contains(pointer) && (choosing >= 0 || skill >= 0))
            {
                if (skill >= 0)
                {
                    float sr = (skill == 0 ? 3 : 2) * Cell;
                    GUI.color = new Color(0.45f, 0.85f, 1f, 0.16f);
                    GUI.DrawTexture(new Rect(pointer.x - sr, pointer.y - sr, sr * 2, sr * 2), vfx.SoftCircle);
                    vfx.DrawCrispRing(pointer, sr, new Color(0.55f, 0.90f, 1f, 0.85f), true);
                }
                else
                {
                    int p = FindPad(mouseV);
                    bool valid = p >= 0 && !game.Level.pads[p].polluted && game.Level.pads[p].trap == (choosing == 3)
                                 && !game.Towers.Exists(t => t.pad == p) && game.Energy >= Rules.Build[choosing]
                                 && !game.IsBurning(game.Level.pads[p].position);
                    var center = p >= 0 ? Pos(game.Level.pads[p].position) : pointer;
                    float r = (choosing == 3 ? 1.5f : 3f) * Cell;
                    Color rc = valid ? mint : new Color(0.95f, 0.42f, 0.36f);
                    GUI.color = new Color(rc.r, rc.g, rc.b, 0.15f);
                    GUI.DrawTexture(new Rect(center.x - r, center.y - r, r * 2, r * 2), vfx.SoftCircle);
                    vfx.DrawCrispRing(center, r, new Color(rc.r, rc.g, rc.b, 0.82f), true);
                    Sprite(towerSprites[choosing], new Rect(center.x - 32, center.y - 54, 64, 64), new Color(1, 1, 1, 0.72f));
                }
            }

            // Wave Announcement Banner
            vfx.DrawWaveBanner(bounds, bannerTitle, bannerSub);

            if (Event.current.type == EventType.MouseUp && Event.current.button == 0 && bounds.Contains(pointer) && GUI.enabled && game.State != Phase.Paused && game.State != Phase.Victory && game.State != Phase.Defeat)
            {
                if (skill >= 0) { if (game.Cast((Skill)skill, mouseV)) { Cue("plant"); skill = -1; } }
                else
                {
                    int p = FindPad(mouseV);
                    if (choosing >= 0) { if (game.Plant((TowerKind)choosing, p)) Cue("plant"); }
                    else selected = game.Towers.Find(t => t.pad == p);
                }
                Event.current.Use();
            }
        }

        int FindPad(V p)
        {
            for (int i = 0; i < game.Level.pads.Count; i++)
                if (V.Distance(game.Level.pads[i].position, p) < 0.48f) return i;
            return -1;
        }

        void DrawGame()
        {
            ShadowText(new Rect(48, 18, 520, 44), "ECO GUARDIAN", title, ink);
            Text(new Rect(50, 68, 700, 28), "CHƯƠNG " + game.Level.index.ToString("00") + "  •  " + game.Level.title, subtitle, gold);
            if (Btn(new Rect(1380, 26, 172, 48), "Tạm dừng  [Esc]")) game.TogglePause();

            // Top HUD bar with HP bar & Sinh Khí orb
            vfx.DrawRoundedBox(new Rect(48, 114, 1120, 54), panelBg, panelBorder, 1.5f);
            float hpPct = Mathf.Clamp01(game.Hp / Mathf.Max(1f, game.MaxHp));
            Color hpCol = hpPct >= 0.5f ? mint : hpPct >= 0.25f ? gold : new Color(0.92f, 0.36f, 0.30f);
            Text(new Rect(66, 125, 110, 30), "CÂY MẸ", smallBold, hpCol);
            vfx.DrawRoundedBox(new Rect(152, 130, 170, 18), new Color(0.03f, 0.07f, 0.06f), new Color(0.22f, 0.34f, 0.28f), 1f);
            Fill(new Rect(155, 133, 164 * hpPct, 12), hpCol);
            Text(new Rect(330, 125, 130, 30), Mathf.CeilToInt(game.Hp) + " / " + game.MaxHp, smallBold, ink);

            Text(new Rect(495, 125, 340, 30), "WAVE " + game.Wave + " / 5   •   CÒN " + game.Remaining + " ĐỊCH", smallCenter, ink);

            GUI.color = gold;
            GUI.DrawTexture(new Rect(938, 128, 22, 22), vfx.EnergyOrb);
            GUI.color = Color.white;
            Text(new Rect(966, 124, 186, 32), game.Energy + " Sinh Khí", label, gold);

            DrawMap(true);
            Sidebar();

            // Bottom 5 Tower Cards
            for (int i = 0; i < 5; i++)
            {
                float x = 48 + i * 228;
                bool unlocked = Rules.TowerUnlocked((TowerKind)i, game.Level.index);
                bool affordable = unlocked && game.Energy >= Rules.Build[i];
                bool isSel = choosing == i;
                var cardR = new Rect(x, 826, 216, 120);
                bool hoverCard = unlocked && cardR.Contains(pointer);
                vfx.DrawRoundedBox(cardR,
                    isSel ? new Color(0.18f, 0.36f, 0.27f) : (hoverCard ? new Color(0.11f, 0.23f, 0.19f) : cardBg),
                    isSel ? gold : (unlocked ? (hoverCard ? mint : panelBorder) : new Color(0.16f, 0.22f, 0.19f)), 1.5f);

                // Hotkey badge [1-5]
                vfx.DrawRoundedBox(new Rect(x + 6, 832, 20, 18), new Color(0.04f, 0.10f, 0.08f), panelBorder, 1f);
                Text(new Rect(x + 6, 832, 20, 18), (i + 1).ToString(), badge, unlocked ? gold : muted);

                Sprite(towerSprites[i], new Rect(x + 12, 842, 62, 70), unlocked ? (affordable ? Color.white : new Color(0.68f, 0.68f, 0.68f)) : new Color(0.32f, 0.36f, 0.34f));
                Text(new Rect(x + 80, 838, 130, 26), towerNames[i], smallBold, unlocked ? ink : muted);
                Text(new Rect(x + 80, 864, 130, 22), unlocked ? Rules.Build[i] + " Sinh Khí" : "Mở màn " + (i == 1 ? 2 : 3), small, affordable ? gold : (unlocked ? new Color(0.88f, 0.48f, 0.42f) : muted));

                if (Btn(new Rect(x + 8, 910, 200, 30), isSel ? "ĐANG CHỌN" : "TRỒNG", unlocked && game.State != Phase.Paused, isSel))
                {
                    choosing = isSel ? -1 : i;
                    skill = -1;
                    selected = null;
                }
            }

            Text(new Rect(48, 962, 1120, 26), "Ô xanh: tháp   •   Ô vàng: Quả Nổ   •   Phím 1–5 chọn tháp   •   Q/W/E kỹ năng   •   Space bắt đầu   •   " + (int)(game.Elapsed / 60) + "p " + (int)(game.Elapsed % 60) + "g", small);

            // Titan Boss Bar with 70% and 30% threshold ticks
            foreach (var e in game.Enemies)
            {
                if (!e.removed && e.kind == EnemyKind.Titan)
                {
                    vfx.DrawRoundedBox(new Rect(520, 42, 560, 48), new Color(0.10f, 0.06f, 0.06f, 0.94f), e.phase == 3 ? new Color(0.96f, 0.35f, 0.25f) : gold, 1.5f);
                    Text(new Rect(520, 46, 560, 20), "TITAN LUMBER-X  •  GIAI ĐOẠN " + e.phase + (e.phase == 3 ? " (OVERDRIVE)" : ""), badge, e.phase == 3 ? new Color(1f, 0.55f, 0.45f) : gold);
                    Fill(new Rect(536, 68, 528, 12), new Color(0.16f, 0.12f, 0.12f));
                    Fill(new Rect(536, 68, 528 * Mathf.Clamp01(e.hp / e.maxHp), 12), e.phase == 3 ? new Color(0.92f, 0.34f, 0.26f) : gold);
                    Fill(new Rect(536 + 528 * 0.70f, 66, 2, 16), new Color(1f, 1f, 1f, 0.65f));
                    Fill(new Rect(536 + 528 * 0.30f, 66, 2, 16), new Color(1f, 1f, 1f, 0.65f));
                    break;
                }
            }
        }

        void Sidebar()
        {
            const float x = 1200;
            vfx.DrawRoundedBox(new Rect(x, 114, 352, 832), panelBg, panelBorder, 1.5f);
            Text(new Rect(x + 16, 126, 320, 32), game.State == Phase.Prepare ? "GIAI ĐOẠN CHUẨN BỊ" : "BẢO VỆ ĐẠI NGÀN", subtitle, gold);
            Fill(new Rect(x + 16, 162, 320, 1), new Color(0.28f, 0.44f, 0.36f, 0.65f));

            Text(new Rect(x + 16, 172, 320, 74), game.Message, label);

            // Tutorial / Subtitle Hint Box
            vfx.DrawRoundedBox(new Rect(x + 14, 254, 324, 102), new Color(0.08f, 0.19f, 0.16f, 0.92f), game.Tutorial < 4 ? mint : new Color(0.24f, 0.38f, 0.32f), 1.5f);
            if (game.Tutorial < 4)
            {
                string stepText = game.Tutorial == 0 ? "BƯỚC 1/3 • Chọn Cây Gai rồi nhấp một ô xanh."
                                : game.Tutorial == 1 ? "BƯỚC 2/3 • Nhấn Bắt đầu wave 1 để thử nghiệm."
                                : "BƯỚC 3/3 • Nhấp tháp đã trồng rồi Nâng cấp.";
                Text(new Rect(x + 26, 266, 300, 82), stepText, smallBold, mint);
            }
            else
            {
                Text(new Rect(x + 26, 266, 300, 82), game.Level.subtitle, small, ink);
            }

            if (game.State == Phase.Prepare)
            {
                Text(new Rect(x + 16, 372, 320, 26), "Đợt tiếp theo tự động sau: " + Mathf.CeilToInt(game.PrepareLeft) + " giây", small, gold);
                if (Btn(new Rect(x + 14, 406, 324, 52), game.Wave == 0 ? "Bắt đầu wave 1" : "Bắt đầu sớm  +10", true, true))
                {
                    if (game.StartWave()) Cue("wave");
                }
                if (Btn(new Rect(x + 14, 468, 324, 42), "Sửa Cây Mẹ +15 HP  •  60", !game.Repaired && game.Hp < game.MaxHp && game.Energy >= 60))
                {
                    if (game.Repair()) Cue("plant");
                }
            }
            else if (selected == null)
            {
                Text(new Rect(x + 16, 376, 320, 60), "Nhấp vào một tháp trên bản đồ để nâng cấp, đổi ưu tiên hoặc bán.", small);
            }

            if (selected != null)
            {
                var t = selected;
                vfx.DrawRoundedBox(new Rect(x + 14, 522, 324, 240), new Color(0.08f, 0.20f, 0.17f, 0.96f), mint, 1.5f);
                Text(new Rect(x + 26, 534, 300, 30), towerNames[(int)t.kind] + "  •  Cấp " + t.level, label, mint);
                string stats = t.kind == TowerKind.Bloom
                    ? "Tạo " + new[] { 15, 20, 30 }[t.level - 1] + " Sinh Khí / 10 giây" + (t.level < 3 ? "\nNâng cấp -> " + new[] { 15, 20, 30 }[t.level] + " Sinh Khí" : "")
                    : "Sát thương: " + game.DamageValue(t).ToString("0.#") + "  •  Tầm: " + game.Range(t) + "\nChu kỳ: " + game.Interval(t).ToString("0.0") + " giây";
                Text(new Rect(x + 26, 568, 300, 54), stats, small, ink);

                if (Btn(new Rect(x + 26, 632, 300, 38), "Ưu tiên: " + new[] { "Gần cây", "Gần nhất", "Máu cao" }[(int)t.priority], t.kind != TowerKind.Bloom && t.kind != TowerKind.Bomb))
                {
                    t.priority = (Priority)(((int)t.priority + 1) % 3);
                }
                string upLabel = t.level == 3 ? "Đã tối đa" : "Nâng cấp • " + Rules.Upgrade[(int)t.kind, t.level - 1];
                if (Btn(new Rect(x + 26, 680, 178, 44), upLabel, t.level < 3 && game.Energy >= Rules.Upgrade[(int)t.kind, Math.Min(1, t.level - 1)], true))
                {
                    if (game.Upgrade(t)) Cue("plant");
                }
                if (Btn(new Rect(x + 212, 680, 114, 44), "Bán +" + (int)(t.spent * 0.6f), game.Tutorial >= 4))
                {
                    if (game.Sell(t)) { Cue("hit"); selected = null; }
                }
            }

            // Skills Section
            Text(new Rect(x + 16, 774, 320, 24), "KỸ NĂNG CỦA AN", smallBold, gold);
            string[] keys = { "Q", "W", "E" };
            for (int i = 0; i < 3; i++)
            {
                bool unlocked = Rules.SkillUnlocked((Skill)i, game.Level.index);
                float y = 804 + i * 44;
                var sr = new Rect(x + 14, y, 324, 38);
                bool readySkill = unlocked && game.State == Phase.Combat && game.Cooldowns[i] <= 0 && game.Energy >= Rules.SkillCost[i];
                string text = unlocked
                    ? "[" + keys[i] + "] " + skillNames[i] + "  •  " + Rules.SkillCost[i] + (game.Cooldowns[i] > 0 ? "  (" + Mathf.CeilToInt(game.Cooldowns[i]) + "s)" : "")
                    : skillNames[i] + "  •  Mở màn " + (3 + i);

                if (Btn(sr, text, readySkill, skill == i))
                {
                    if (i == 2) { if (game.Cast(Skill.Ancient, new V())) Cue("wave"); }
                    else { skill = skill == i ? -1 : i; choosing = -1; selected = null; }
                }
                if (unlocked && game.Cooldowns[i] > 0)
                {
                    float frac = Mathf.Clamp01(game.Cooldowns[i] / Rules.SkillCooldown[i]);
                    Fill(new Rect(sr.x + 2, sr.y + sr.height - 4, (sr.width - 4) * frac, 2.5f), gold);
                }
            }
        }

        void Backdrop()
        {
            var bg = Art("battlefield-painted");
            if (bg != null)
            {
                GUI.color = new Color(0.85f, 0.92f, 0.88f);
                GUI.DrawTexture(new Rect(0, 0, Width, Height), bg, ScaleMode.ScaleAndCrop);
                GUI.color = Color.white;
            }
            else
            {
                DrawMap(false);
            }
            Fill(new Rect(0, 0, Width, Height), new Color(0.02f, 0.06f, 0.055f, 0.80f));
            vfx.DrawAmbientLife(new Rect(0, 0, Width, Height), 1);
        }

        void Menu()
        {
            Backdrop();
            // Hero glow behind Mother Tree
            GUI.color = new Color(0.45f, 0.92f, 0.72f, 0.20f + 0.06f * Mathf.Sin(menuTime * 2f));
            GUI.DrawTexture(new Rect(860, 175, 580, 580), vfx.SoftCircle);
            GUI.color = Color.white;
            vfx.DrawCrispRing(new Vector2(1150, 465), 255f, new Color(0.55f, 0.84f, 0.68f, 0.22f), true);

            float floatY = Mathf.Sin(menuTime * 1.8f) * 8f;
            Sprite("ancient", new Rect(910, 215 + floatY, 480, 480));
            Sprite("thorn", new Rect(845, 515, 130, 150));
            Sprite("frost", new Rect(1315, 505, 130, 150));

            Text(new Rect(100, 128, 850, 34), "LỜI THÌ THẦM CỦA ĐẠI NGÀN", subtitle, gold);
            ShadowText(new Rect(96, 176, 920, 88), "ECO GUARDIAN", heroTitle, ink);
            Text(new Rect(100, 282, 700, 88), "Hãy đánh thức những người bảo vệ.\nGiữ lấy nguồn sống cuối cùng của khu rừng.", label);

            string[] opts = { "Chơi tiếp", "Chọn màn", "Nâng cấp vĩnh viễn", "Hướng dẫn", "Cài đặt", "Thoát" };
            for (int i = 0; i < opts.Length; i++)
            {
                if (Btn(new Rect(100, 410 + i * 64, 420, 52), opts[i], true, i == 0))
                {
                    switch (i)
                    {
                        case 0: StartStage(ContinueStage()); break;
                        case 1: screen = "levels"; break;
                        case 2: screen = "upgrades"; break;
                        case 3: showHelp = true; break;
                        case 4: showSettings = true; break;
                        case 5: Application.Quit(); break;
                    }
                }
            }

            vfx.DrawRoundedBox(new Rect(965, 735, 370, 74), panelBg, panelBorder, 1.5f);
            Text(new Rect(985, 746, 330, 54), "AN & LINH HỒN RỪNG\n5 chương  •  25 đợt tấn công", smallCenter, mint);
            Text(new Rect(100, 928, 1300, 30), "UNITY 2D  •  PC / CHUỘT  •  NGƯỜI GÁC RỪNG", small);
        }

        int ContinueStage()
        {
            for (int i = 0; i < save.unlocked; i++) if (save.stars[i] == 0) return i + 1;
            return save.unlocked;
        }

        void LevelSelect()
        {
            Backdrop();
            ShadowText(new Rect(80, 64, 1000, 60), "HÀNH TRÌNH CỦA AN", title, ink);
            Text(new Rect(82, 128, 1200, 36), "Mỗi chiến thắng mở chương tiếp theo. Giữ ít nhất 80% HP cây để nhận 3 sao.", small, mint);
            string[] stageIcons = { "thorn", "frost", "poison", "enemy_jammer", "enemy_titan" };

            for (int i = 0; i < 5; i++)
            {
                var l = Campaign.Create(i + 1);
                float y = 200 + i * 128;
                bool open = i + 1 <= save.unlocked;
                vfx.DrawRoundedBox(new Rect(80, y, 1440, 108), open ? cardBg : new Color(0.05f, 0.10f, 0.09f, 0.85f), open ? panelBorder : new Color(0.16f, 0.22f, 0.19f), 1.5f);
                Sprite(stageIcons[i], new Rect(100, y + 14, 80, 80), open ? Color.white : new Color(0.4f, 0.45f, 0.42f));
                Text(new Rect(200, y + 18, 860, 36), "CHƯƠNG " + (i + 1).ToString("00") + "   •   " + l.title, label, open ? ink : muted);
                Text(new Rect(202, y + 58, 860, 30), l.subtitle, small);
                vfx.DrawStarRow(new Vector2(1110, y + 36), save.stars[i], 3, 32f, 8f, gold, new Color(0.28f, 0.38f, 0.34f));
                if (Btn(new Rect(1300, y + 25, 194, 58), open ? "Chơi" : "Đang khóa", open, open)) StartStage(i + 1);
            }
            if (Btn(new Rect(80, 898, 240, 52), "Về menu")) screen = "menu";
        }

        void Upgrades()
        {
            Backdrop();
            ShadowText(new Rect(80, 72, 1300, 60), "PHÚC LÀNH CỦA ĐẠI NGÀN", title, ink);
            GUI.color = gold;
            GUI.DrawTexture(new Rect(82, 152, 28, 28), vfx.StarFilled);
            GUI.color = Color.white;
            Text(new Rect(118, 150, 1200, 40), "Sao khả dụng: " + save.Available + "   •   Tổng sao tốt nhất: " + save.Earned, label, gold);

            string[] names = { "Tấn công", "Phòng thủ", "Kinh tế" };
            string[] desc = { "+10% sát thương trực tiếp cho tất cả tháp tấn công.", "+20 HP tối đa cho Cây Cổ Thụ ngay khi vào màn.", "+30 Sinh Khí khởi đầu ở mọi màn chơi." };
            string[] icons = { "thorn", "ancient", "bloom" };

            for (int i = 0; i < 3; i++)
            {
                float x = 80 + i * 490;
                bool owned = save.upgrades[i];
                vfx.DrawRoundedBox(new Rect(x, 260, 460, 400), cardBg, owned ? gold : panelBorder, 1.8f);
                Sprite(icons[i], new Rect(x + 150, 290, 160, 160));
                Text(new Rect(x + 30, 468, 400, 36), names[i], labelCenter, mint);
                Text(new Rect(x + 34, 514, 392, 64), desc[i], smallCenter, ink);
                if (Btn(new Rect(x + 34, 594, 392, 46), owned ? "Đã sở hữu" : "Mở khóa  •  3 sao", !owned && save.Available >= 3, !owned && save.Available >= 3))
                {
                    if (save.Buy(i)) { Cue("plant"); Persist(); }
                }
            }
            if (Btn(new Rect(80, 898, 240, 52), "Về menu")) screen = "menu";
        }

        void Intro()
        {
            GUI.enabled = true;
            Overlay();
            Sprite("ancient", new Rect(890, 200, 230, 230));
            ShadowText(new Rect(465, 224, 420, 64), "LỜI GỌI CỦA CÂY MẸ", title, gold);
            string[] lines =
            {
                "Dòng suối chảy qua những tán cây. Ở trung tâm Đại Ngàn, Cây Cổ Thụ vẫn tỏa sáng.\n\nRồi tiếng máy vang lên. Một cây nhỏ ngã xuống. Ánh sáng xanh gọi Linh Hồn Rừng đến trước An.",
                "Linh Hồn Rừng: ‘Nếu Cây Mẹ ngã xuống, sự sống ở Đại Ngàn cũng sẽ tắt. Hãy dùng Sinh Khí để đánh thức những người bảo vệ khu rừng.’\n\nAn: ‘Tôi sẽ giữ con đường này. Chỉ cho tôi cách bắt đầu.’"
            };
            Text(new Rect(465, 430, 670, 235), lines[introStep], label);
            if (Btn(new Rect(465, 706, 670, 56), introStep == 0 ? "Lắng nghe Linh Hồn Rừng" : "Bắt đầu hướng dẫn", true, true))
            {
                introStep++;
                if (introStep >= 2) introStep = -1;
            }
        }

        void Overlay()
        {
            Fill(new Rect(0, 0, 1600, 1000), new Color(0.01f, 0.03f, 0.025f, 0.86f));
            vfx.DrawRoundedBox(new Rect(415, 175, 770, 650), new Color(0.06f, 0.14f, 0.12f, 0.98f), gold, 2f);
        }

        void PausePanel()
        {
            Overlay();
            ShadowText(new Rect(465, 220, 670, 60), "ĐẠI NGÀN ĐANG CHỜ", title, ink);
            Text(new Rect(465, 305, 670, 70), "Tất cả đồng hồ, địch, hiệu ứng và tài nguyên đã dừng.", label);
            if (Btn(new Rect(465, 440, 670, 62), "Tiếp tục", true, true)) game.TogglePause();
            if (Btn(new Rect(465, 524, 670, 62), "Chơi lại")) StartStage(game.Level.index);
            if (Btn(new Rect(465, 608, 670, 62), "Menu chính")) screen = "menu";
        }

        void ResultPanel()
        {
            Overlay();
            bool won = game.State == Phase.Victory;
            int stars = won ? Rules.Stars(game.Hp, game.MaxHp) : 0;
            ShadowText(new Rect(465, 212, 670, 90), won ? (game.Level.index == 5 ? "KHU RỪNG ĐÃ ĐƯỢC BẢO VỆ" : "ĐẠI NGÀN VẪN ĐỨNG VỮNG") : "HÃY THỬ LẠI", title, won ? mint : new Color(0.95f, 0.56f, 0.48f));
            Text(new Rect(465, 314, 670, 78), game.Message, label);
            vfx.DrawStarRow(new Vector2(465, 398), stars, 3, 38f, 10f, gold, new Color(0.28f, 0.36f, 0.32f));
            Text(new Rect(465, 452, 670, 100),
                "Địch tiêu diệt: " + game.Kills + "   •   Tháp đã trồng: " + game.Planted +
                "\nHP cây: " + Mathf.CeilToInt(game.Hp) + " / " + game.MaxHp + "   •   Thời gian: " + (int)(game.Elapsed / 60) + "p " + (int)(game.Elapsed % 60) + "g" +
                "\nThưởng wave thực nhận: " + game.RewardTotal + " Sinh Khí", label, gold);
            if (Btn(new Rect(465, 578, 670, 56), won && game.Level.index < 5 ? "Chương tiếp theo" : "Thử lại", true, true))
                StartStage(won && game.Level.index < 5 ? game.Level.index + 1 : game.Level.index);
            if (Btn(new Rect(465, 650, 324, 52), "Chọn màn")) screen = "levels";
            if (Btn(new Rect(811, 650, 324, 52), "Menu chính")) screen = "menu";
        }

        void Help()
        {
            Overlay();
            ShadowText(new Rect(465, 215, 670, 60), "GIỮ LẤY NGUỒN SỐNG", title, gold);
            Text(new Rect(465, 295, 670, 355),
                "• Trồng tháp trên ô xanh; Quả Nổ dùng ô vàng sát đường. Ô tím ô nhiễm không thể xây.\n\n" +
                "• Nhấp một tháp để nâng cấp, đổi ưu tiên hoặc bán. Dùng Nấm Băng cùng Cây Độc để giữ địch trong vùng bắn.\n\n" +
                "• Sinh Khí chỉ tự hồi trong wave. Sửa cây giữa các đợt. Kỹ năng mở từ màn 3 (Q / W / E).\n\n" +
                "• Phím 1–5 chọn nhanh tháp, Space bắt đầu wave, Esc hủy thao tác hoặc tạm dừng.", label);
            if (Btn(new Rect(465, 712, 670, 56), "Đã hiểu", true, true)) showHelp = false;
        }

        void Settings()
        {
            Overlay();
            ShadowText(new Rect(465, 225, 670, 60), "CÀI ĐẶT", title, gold);
            if (Btn(new Rect(465, 355, 670, 60), "Nhạc nền: " + (save.music ? "Bật" : "Tắt"), true, save.music))
            {
                save.music = !save.music;
                if (save.music && music.clip != null) music.Play();
                else music.Stop();
                Persist();
            }
            if (Btn(new Rect(465, 440, 670, 60), "Hiệu ứng âm thanh: " + (save.sfx ? "Bật" : "Tắt"), true, save.sfx))
            {
                save.sfx = !save.sfx;
                Persist();
            }
            if (Btn(new Rect(465, 525, 670, 60), "Rung màn hình: " + (save.shake ? "Bật" : "Tắt"), true, save.shake))
            {
                save.shake = !save.shake;
                Persist();
            }
            if (Btn(new Rect(465, 712, 670, 56), "Đóng", true, true)) showSettings = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindObjectOfType<GuardianGame>() == null) new GameObject("Eco Guardian").AddComponent<GuardianGame>();
        }
    }
}
