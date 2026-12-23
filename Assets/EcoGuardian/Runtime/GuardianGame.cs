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
        readonly Dictionary<EnemyKind, Texture2D> enemyTexCache = new Dictionary<EnemyKind, Texture2D>();
        readonly HashSet<Fx> seenAudioFx = new HashSet<Fx>();
        readonly List<float> pendingImpactTimers = new List<float>();
        readonly GuardianVfx vfx = new GuardianVfx();
        readonly PathRenderer pathRenderer = new PathRenderer();
        readonly BuildPadView buildPadView = new BuildPadView();
        readonly BattlefieldHud hud = new BattlefieldHud();
        readonly GuardianBestiary bestiary = new GuardianBestiary();

        readonly string[] towerNames = { "Cây Gai", "Nấm Băng", "Hoa Sinh Khí", "Quả Nổ", "Cây Độc" };
        readonly string[] skillNames = { "Mưa Rừng", "Rễ Đại Ngàn", "Sức Mạnh Cổ Thụ" };
        readonly string[] enemySprites = { "enemy_scout", "enemy_lumber", "enemy_drone", "enemy_bulldozer", "enemy_jammer", "enemy_heavy", "enemy_toxic", "enemy_fire", "enemy_titan" };
        readonly string[] towerSprites = { "thorn", "frost", "bloom", "bomb", "poison" };

        SaveData save;
        Simulation game;
        string screen = "menu";
        int choosing = -1, skill = -1;
        Tower selected;
        public string entryScreen = "menu";
        bool resultSaved, showHelp, showSettings, showBestiary, titanSeen, endlessNewRecord;
        int gameSpeed = 1, endlessRecordBeforeRun;
        Difficulty selectedDifficulty = Difficulty.Normal;
        float shakeLeft;
        int introStep = -1;
        float menuTime;
        int lastKills, lastWave;
        Phase lastState = Phase.Prepare;
        AudioSource music, sound;
        AudioBank audioBank;
        GuardianAudioController audioController;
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
                    try { File.WriteAllText(savePath, JsonUtility.ToJson(backup, true)); }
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

            // Keep exactly two AudioSource components directly on GuardianGame (required by SceneSmokeTests).
            // Additional crossfade/ambience AudioSources live on a child GameObject created by GuardianAudioController.
            music = gameObject.AddComponent<AudioSource>();
            sound = gameObject.AddComponent<AudioSource>();
            audioBank = new AudioBank(sound);
            audioController = new GuardianAudioController(transform, music, audioBank);
            audioController.SetMusicEnabled(save.music);
            audioController.SetSfxEnabled(save.sfx);

            screen = entryScreen;
            game = new Simulation(Campaign.Create(1), save);
            lastState = game.State;
            vfx.Reset(1);
            SyncAudioState(true);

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

        void OnDestroy()
        {
            pathRenderer.Dispose();
            buildPadView.Dispose();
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

        void Update()
        {
            float unscaled = Time.unscaledDeltaTime;
            menuTime += unscaled;
            if (warningTimer > 0) warningTimer = Mathf.Max(0, warningTimer - unscaled);
            SyncAudioState();
            audioController?.Tick(unscaled);

            if (screen == "play")
            {
                shakeLeft = Mathf.Max(0, shakeLeft - unscaled);
                if (introStep >= 0) return;

                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    if (showHelp) { showHelp = false; audioBank?.PlayUiClick(); }
                    else if (showSettings) { showSettings = false; audioBank?.PlayUiClick(); }
                    else if (showBestiary) { showBestiary = false; audioBank?.PlayUiClick(); }
                    else if (choosing >= 0 || skill >= 0 || selected != null) { choosing = -1; skill = -1; selected = null; }
                    else { game.TogglePause(); audioBank?.PlayUiClick(); }
                }
                if (Input.GetMouseButtonDown(1)) { choosing = -1; skill = -1; selected = null; }

                HandleHotkeys();

                float remaining = Mathf.Min(unscaled, 0.25f) * gameSpeed;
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
                SyncCombatAudio(simDelta);

                if (!titanSeen && game.Enemies.Exists(e => e.kind == EnemyKind.Titan)) { titanSeen = true; shakeLeft = 1f; }
                if (game.TreeFlash > 0) shakeLeft = Mathf.Max(shakeLeft, 0.22f);
                if (game.Kills > lastKills) { audioBank?.PlayKill(); lastKills = game.Kills; }
                if (game.Wave > lastWave)
                {
                    lastWave = game.Wave;
                    if (IsBossOrHeavyWave(game.Wave)) audioBank?.PlayBossWarning();
                    else audioBank?.PlayWaveStart();
                }

                if (game.State != lastState)
                {
                    if (lastState == Phase.Combat && game.State == Phase.Prepare && game.Wave > 0) audioBank?.PlayWaveClear();
                    else if (game.State == Phase.Victory) audioBank?.PlayVictory();
                    else if (game.State == Phase.Defeat) audioBank?.PlayDefeat();
                    lastState = game.State;
                }

                if (game.Endless && game.Wave > 0 && save.bestEndlessWave > endlessRecordBeforeRun)
                {
                    endlessNewRecord = true;
                    endlessRecordBeforeRun = save.bestEndlessWave;
                    Persist();
                }

                if ((game.State == Phase.Victory || (game.Endless && game.State == Phase.Defeat)) && !resultSaved) { Persist(); resultSaved = true; }
            }
        }

        void SyncCombatAudio(float simDelta)
        {
            if (game == null || audioBank == null) return;

            foreach (var fx in game.Effects)
            {
                if (!seenAudioFx.Add(fx)) continue;
                if (fx.kind == 0 || fx.kind == 1 || fx.kind == 4)
                {
                    audioBank.PlayShoot((TowerKind)fx.kind);
                    if (pendingImpactTimers.Count < 16)
                        pendingImpactTimers.Add(0.24f);
                }
                else if (fx.kind == 14)
                {
                    audioBank.PlayBombExplode();
                }
                else if (fx.kind == 32)
                {
                    audioBank.PlayAdapt();
                }
            }
            seenAudioFx.RemoveWhere(f => !game.Effects.Contains(f));

            if (simDelta > 0f)
            {
                for (int i = pendingImpactTimers.Count - 1; i >= 0; i--)
                {
                    pendingImpactTimers[i] -= simDelta;
                    if (pendingImpactTimers[i] <= 0f)
                    {
                        pendingImpactTimers.RemoveAt(i);
                        audioBank.PlayProjectileHit();
                    }
                }
            }
        }

        void HandleHotkeys()
        {
            if (showHelp || showSettings || showBestiary || game.State == Phase.Paused || game.State == Phase.Victory || game.State == Phase.Defeat) return;
            for (int i = 0; i < 5; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) && Rules.TowerUnlocked((TowerKind)i, game.Level.index))
                {
                    choosing = choosing == i ? -1 : i;
                    skill = -1;
                    selected = null;
                    audioBank.PlayUiClick();
                }
            }
            if (Input.GetKeyDown(KeyCode.Q)) TryArmOrCastSkill(0);
            if (Input.GetKeyDown(KeyCode.W)) TryArmOrCastSkill(1);
            if (Input.GetKeyDown(KeyCode.E)) TryArmOrCastSkill(2);
            if (Input.GetKeyDown(KeyCode.F)) { gameSpeed = gameSpeed == 1 ? 2 : 1; audioBank?.PlayUiClick(); }
            if (Input.GetKeyDown(KeyCode.Space) && game.State == Phase.Prepare)
            {
                game.StartWave();
            }
        }

        bool IsBossOrHeavyWave(int waveNumber)
        {
            return game != null && game.IsBossWave(waveNumber);
        }

        void TryArmOrCastSkill(int idx)
        {
            if (!Rules.SkillUnlocked((Skill)idx, game.Level.index) || game.State != Phase.Combat || game.Cooldowns[idx] > 0 || game.Energy < Rules.SkillCost[idx]) return;
            if (idx == 2)
            {
                if (game.Cast(Skill.Ancient, new V())) audioBank.PlaySkill();
            }
            else
            {
                skill = skill == idx ? -1 : idx;
                choosing = -1;
                selected = null;
                audioBank.PlayUiClick();
            }
        }

        public Simulation Session { get { return game; } }

        public void StartStage(int stage)
        {
            StartStageMode(stage, false, Difficulty.Normal, false);
        }

        public void StartStageMode(int stage, bool bypassLock, Difficulty difficulty, bool endless)
        {
            if (stage < 1 || stage > 5 || (!bypassLock && stage > save.unlocked)) return;
            var asset = Resources.Load<LevelData>("Levels/Level" + stage.ToString("00"));
            game = new Simulation(asset != null ? asset.configuration : Campaign.Create(stage), save, 42, difficulty, endless);
            vfx.Reset(stage);
            seenAudioFx.Clear();
            pendingImpactTimers.Clear();
            pathRenderer.EnsureStage(game.Level, Cell);
            screen = "play";
            selected = null;
            choosing = -1;
            skill = -1;
            gameSpeed = 1;
            resultSaved = false;
            lastKills = 0;
            lastWave = 0;
            lastState = game.State;
            titanSeen = false;
            endlessRecordBeforeRun = save.bestEndlessWave;
            endlessNewRecord = false;
            introStep = (stage == 1 && !endless) ? 0 : -1;
            SyncAudioState(true);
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

        BattlefieldHud.Palette CurrentPalette()
        {
            return new BattlefieldHud.Palette
            {
                ink = ink, muted = muted, gold = gold, mint = mint,
                panelBg = panelBg, panelBorder = panelBorder, cardBg = cardBg
            };
        }

        BattlefieldHud.Styles CurrentStyles()
        {
            return new BattlefieldHud.Styles
            {
                label = label, subtitle = subtitle, small = small,
                smallCenter = smallCenter, smallBold = smallBold, title = title, badge = badge
            };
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
            bool overlay = showHelp || showSettings || showBestiary;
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
            if (showBestiary) bestiary.Draw(vfx, CurrentPalette(), CurrentStyles(), Fill, Text, ShadowText, Sprite, Btn, () => showBestiary = false);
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
            if (hit) audioBank.PlayUiClick();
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

        void Sprite(string name, Rect r, Color? tint = null)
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
            GUI.DrawTexture(r, t, ScaleMode.ScaleToFit);
            GUI.color = Color.white;
        }

        Vector2 Pos(V v) { return new Vector2(BX + (v.x + 0.5f) * Cell, BY + (v.y + 0.5f) * Cell); }

        void DrawMap(bool interactive)
        {
            var bounds = new Rect(BX, BY, Cell * 20, Cell * 11);
            var localBounds = new Rect(0, 0, bounds.width, bounds.height);
            Func<V, Vector2> toLocal = v => new Vector2((v.x + 0.5f) * Cell, (v.y + 0.5f) * Cell);
            var mouseV = new V((pointer.x - BX) / Cell - 0.5f, (pointer.y - BY) / Cell - 0.5f);
            int hoveredPad = (interactive && bounds.Contains(pointer)) ? FindPad(mouseV) : -1;
            int hoveredPortal = -1;
            if (interactive && bounds.Contains(pointer) && (game.Endless || game.Wave < game.Level.waves.Count))
            {
                for (int i = 0; i < game.Level.routes.Count; i++)
                {
                    if (V.Distance(PathRenderer.PortalGridPos(game.Level.routes[i]), mouseV) < 0.72f)
                    {
                        hoveredPortal = i;
                        break;
                    }
                }
            }
            var propsSheet = Art("props-painted");

            pathRenderer.EnsureStage(game.Level, Cell);
            vfx.DrawRoundedBox(new Rect(BX - 10, BY - 10, bounds.width + 20, bounds.height + 20), new Color(0.05f, 0.12f, 0.10f), new Color(0.32f, 0.48f, 0.36f), 2f);

            // Clipped battlefield layer: terrain, smooth trails, stream, props, rune pads,
            // AND all range/aura/hover rings are strictly masked inside the battlefield frame.
            GUI.BeginGroup(bounds);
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

            Color stageWash = game.Level.index == 2 ? new Color(0.05f, 0.14f, 0.18f, 0.16f)
                            : game.Level.index == 3 ? new Color(0.24f, 0.08f, 0.04f, 0.18f)
                            : game.Level.index == 4 ? new Color(0.08f, 0.06f, 0.18f, 0.16f)
                            : game.Level.index == 5 ? new Color(0.04f, 0.12f, 0.12f, 0.18f)
                            : new Color(0f, 0f, 0f, 0f);
            if (stageWash.a > 0) Fill(localBounds, stageWash);

            pathRenderer.DrawStream(localBounds, menuTime, vfx.SoftCircle);
            pathRenderer.DrawTrails(localBounds);

            if (game.State == Phase.Prepare && game.Wave < 5)
                pathRenderer.DrawPrepareRouteOverlay(menuTime, 0.92f);

            vfx.DrawProps(propsSheet, toLocal);
            pathRenderer.DrawSpawnPortals(game.Level, propsSheet, vfx, toLocal, menuTime, badge, hoveredPortal, interactive && game.State == Phase.Prepare && (game.Endless || game.Wave < game.Level.waves.Count));
            buildPadView.DrawPads(game, interactive ? choosing : -1, hoveredPad, menuTime, propsSheet, vfx, toLocal);

            // Enemy ground auras (Jammer EMP & Boss Shockwave) clipped inside battlefield
            foreach (var e in game.Enemies)
            {
                if (e.removed) continue;
                var lp = toLocal(e.position);
                if (e.kind == EnemyKind.Jammer)
                    vfx.DrawCrispRing(lp, Cell * 2.5f, new Color(0.66f, 0.52f, 0.92f, 0.35f), true);
                if (e.shockWarning > 0)
                {
                    float sp = 1f - e.shockWarning / 2f;
                    GUI.color = new Color(1f, 0.48f, 0.22f, 0.18f + sp * 0.22f);
                    GUI.DrawTexture(new Rect(lp.x - Cell * 3f, lp.y - Cell * 3f, Cell * 6f, Cell * 6f), vfx.SoftCircle);
                    GUI.color = Color.white;
                    vfx.DrawCrispRing(lp, Cell * 3f, new Color(1f, 0.52f, 0.25f, 0.9f));
                }
            }

            // Strictly clipped range preview indicators (selected tower, placement hover, skill AoE)
            if (interactive)
            {
                if (selected != null)
                {
                    var sp = toLocal(game.Level.pads[selected.pad].position);
                    float sr = game.Range(selected) * Cell;
                    GUI.color = new Color(0.62f, 0.88f, 0.68f, 0.12f);
                    GUI.DrawTexture(new Rect(sp.x - sr, sp.y - sr, sr * 2, sr * 2), vfx.SoftCircle);
                    vfx.DrawCrispRing(sp, sr, new Color(0.75f, 0.92f, 0.68f, 0.78f), true);
                }

                if (bounds.Contains(pointer) && (choosing >= 0 || skill >= 0))
                {
                    var localPointer = pointer - new Vector2(BX, BY);
                    if (skill >= 0)
                    {
                        float sr = (skill == 0 ? 3 : 2) * Cell;
                        GUI.color = new Color(0.45f, 0.85f, 1f, 0.16f);
                        GUI.DrawTexture(new Rect(localPointer.x - sr, localPointer.y - sr, sr * 2, sr * 2), vfx.SoftCircle);
                        vfx.DrawCrispRing(localPointer, sr, new Color(0.55f, 0.90f, 1f, 0.88f), true);
                    }
                    else
                    {
                        int p = hoveredPad;
                        bool valid = p >= 0 && !game.Level.pads[p].polluted && game.Level.pads[p].trap == (choosing == 3)
                                     && !game.Towers.Exists(t => t.pad == p) && game.Energy >= Rules.Build[choosing]
                                     && !game.IsBurning(game.Level.pads[p].position);
                        var center = p >= 0 ? toLocal(game.Level.pads[p].position) : localPointer;
                        float r = (choosing == 3 ? 1.5f : 3f) * Cell;
                        Color rc = valid ? mint : new Color(0.95f, 0.42f, 0.36f);
                        GUI.color = new Color(rc.r, rc.g, rc.b, 0.14f);
                        GUI.DrawTexture(new Rect(center.x - r, center.y - r, r * 2, r * 2), vfx.SoftCircle);
                        vfx.DrawCrispRing(center, r, new Color(rc.r, rc.g, rc.b, 0.84f), true);
                        Sprite(towerSprites[choosing], new Rect(center.x - 38, center.y - 62, 76, 76), new Color(1, 1, 1, 0.72f));
                    }
                }
            }
            GUI.EndGroup();

            // Towers (~18% larger for crisp readability, oval drop shadow, elemental rim glow)
            foreach (var t in game.Towers)
            {
                var p = Pos(game.Level.pads[t.pad].position);
                vfx.DrawContactShadow(p + new Vector2(0, 14), 70 + t.level * 6, 26 + t.level * 2, 0.58f);

                // Subtle elemental rim/base glow
                Color affinity = GuardianVfx.TowerAffinityColor(t.kind);
                float baseGlowPulse = 0.5f + 0.5f * Mathf.Sin(menuTime * 2.6f + t.pad);
                float baseGlowAlpha = (t.level == 3 ? 0.34f : t.level == 2 ? 0.24f : 0.16f) + baseGlowPulse * 0.08f;
                GUI.color = new Color(affinity.r, affinity.g, affinity.b, baseGlowAlpha);
                GUI.DrawTexture(new Rect(p.x - 36, p.y - 18, 72, 46), vfx.SoftCircle);
                GUI.color = Color.white;

                Color tierColor = t.level == 3
                    ? (t.branch == TowerBranch.PathB ? new Color(0.45f, 0.88f, 1f) : gold)
                    : t.level == 2 ? mint : new Color(0.45f, 0.62f, 0.52f, 0.7f);
                if (t.level >= 2) vfx.DrawCrispRing(p + new Vector2(0, 8), 26f + t.level * 2f, new Color(tierColor.r, tierColor.g, tierColor.b, t.level == 3 ? 0.78f : 0.50f));
                if (game.UltimateLeft > 0 && t.kind != TowerKind.Bloom && t.kind != TowerKind.Bomb)
                {
                    float up = 0.5f + 0.5f * Mathf.Sin(menuTime * 7f + t.pad);
                    GUI.color = new Color(1f, 0.85f, 0.42f, 0.28f + up * 0.22f);
                    GUI.DrawTexture(new Rect(p.x - 44, p.y - 44, 88, 88), vfx.SoftCircle);
                    GUI.color = Color.white;
                }
                if (game.Tutorial == 2 && t.kind == TowerKind.Thorn)
                {
                    float tp = 0.5f + 0.5f * Mathf.Sin(menuTime * 6f);
                    vfx.DrawCrispRing(p, 38f + tp * 5f, new Color(gold.r, gold.g, gold.b, 0.6f + tp * 0.4f));
                }

                Vector2 animScale = vfx.TowerScaleAndRecoil(t.pad, out float recoilY, out float sway);
                float baseSize = 86f + t.level * 6f; // ~18% scaled up vs previous 72+5*lvl
                float w = baseSize * animScale.x;
                float h = baseSize * animScale.y;
                var oldMat = GUI.matrix;
                GUIUtility.RotateAroundPivot(sway * 0.5f, p + new Vector2(0, 14));
                Color tTint = t.locked > 0 ? new Color(0.62f, 0.66f, 0.74f) : t.jammed ? new Color(0.84f, 0.76f, 0.96f) : Color.white;
                Sprite(towerSprites[(int)t.kind], new Rect(p.x - w * 0.5f, p.y - h + 32 + recoilY, w, h), tTint);
                GUI.matrix = oldMat;

                for (int lv = 0; lv < t.level; lv++)
                {
                    float ox = p.x - (t.level - 1) * 5.5f + lv * 11f;
                    GUI.color = tierColor;
                    GUI.DrawTexture(new Rect(ox - 4.5f, p.y + 22f, 9f, 9f), vfx.SoftCircle);
                }
                GUI.color = Color.white;

                if (t.kind == TowerKind.Bomb && game.State == Phase.Combat)
                {
                    float frac = Mathf.Clamp01(t.clock / game.Interval(t));
                    Fill(new Rect(p.x - 16, p.y + 17, 32, 3), new Color(0.1f, 0.14f, 0.12f));
                    Fill(new Rect(p.x - 16, p.y + 17, 32 * frac, 3), frac >= 0.98f ? gold : new Color(0.85f, 0.58f, 0.30f));
                }

                if (t.locked > 0)
                {
                    vfx.DrawRoundedBox(new Rect(p.x - 32, p.y - 78, 64, 18), new Color(0.22f, 0.10f, 0.08f, 0.92f), new Color(0.95f, 0.45f, 0.30f), 1f);
                    Text(new Rect(p.x - 32, p.y - 78, 64, 18), "KHÓA " + t.locked.ToString("0.0"), badge, new Color(1f, 0.72f, 0.52f));
                }
                else if (t.jammed)
                {
                    vfx.DrawRoundedBox(new Rect(p.x - 28, p.y - 76, 56, 18), new Color(0.18f, 0.12f, 0.28f, 0.92f), new Color(0.76f, 0.58f, 0.95f), 1f);
                    Text(new Rect(p.x - 28, p.y - 76, 56, 18), "NHIỄU", badge, new Color(0.86f, 0.72f, 1f));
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

            // Enemies (with dark oval drop shadow, facing flip, bobbing, hit-flash, status badges, framed HP bars)
            foreach (var e in game.Enemies)
            {
                if (e.removed) continue;
                var p = Pos(e.position);
                bool hover = e.kind == EnemyKind.Speed || e.kind == EnemyKind.Jammer;
                float size = e.kind == EnemyKind.Titan ? 106f : e.Boss ? 80f : 50f;
                float bob = hover ? Mathf.Sin(menuTime * 4.5f + e.id) * 4.5f : Mathf.Abs(Mathf.Sin(e.progress * 10f)) * 2.5f;

                vfx.DrawContactShadow(p + new Vector2(0, hover ? size * 0.44f : size * 0.32f), size * 0.84f, size * 0.31f, hover ? 0.36f : 0.54f);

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

            vfx.DrawDeaths(null, enemyTexCache, Pos, Cell);

            // Ancient Mother Tree
            var tree = Pos(new V(19, 5));
            vfx.DrawContactShadow(tree + new Vector2(0, 20), 144, 46, 0.60f);
            float treeGlow = 0.24f + 0.1f * Mathf.Sin(menuTime * 2.2f);
            GUI.color = game.TreeFlash > 0 ? new Color(1f, 0.45f, 0.35f, 0.45f) : new Color(0.45f, 0.95f, 0.72f, treeGlow);
            GUI.DrawTexture(new Rect(tree.x - 86, tree.y - 105, 172, 172), vfx.SoftCircle);
            float treeScale = 1f + Mathf.Sin(menuTime * 2.1f) * 0.014f;
            float tw = 166f * treeScale;
            Sprite("ancient", new Rect(tree.x - tw * 0.5f, tree.y - tw + 30f, tw, tw), game.TreeFlash > 0 ? new Color(1f, 0.62f, 0.58f) : Color.white);

            vfx.DrawCombatBursts(fxSheet, Pos, Cell);
            vfx.DrawPopups(Pos, popupStyle);
            GUI.BeginGroup(bounds);
            vfx.DrawAmbientLife(localBounds, game.Level.index);
            GUI.EndGroup();

            if (!interactive) return;

            vfx.DrawWaveBanner(bounds, bannerTitle, bannerSub);
            if (hoveredPortal >= 0 && (game.Endless || game.Wave < game.Level.waves.Count))
                DrawWavePreviewTooltip(bounds, hoveredPortal);

            if (Event.current.type == EventType.MouseUp && Event.current.button == 0 && bounds.Contains(pointer) && GUI.enabled && game.State != Phase.Paused && game.State != Phase.Victory && game.State != Phase.Defeat)
            {
                if (skill >= 0) { if (game.Cast((Skill)skill, mouseV)) { audioBank.PlaySkill(); skill = -1; } }
                else
                {
                    int p = hoveredPad;
                    if (choosing >= 0) { if (game.Plant((TowerKind)choosing, p)) audioBank.PlayPlant(); }
                    else
                    {
                        var found = game.Towers.Find(t => t.pad == p);
                        if (found != selected) audioBank.PlayUiClick();
                        selected = found;
                    }
                }
                Event.current.Use();
            }
        }

        int FindPad(V p)
        {
            for (int i = 0; i < game.Level.pads.Count; i++)
                if (V.Distance(game.Level.pads[i].position, p) < 0.52f) return i;
            return -1;
        }

        Dictionary<EnemyKind, int> NextWaveCountsForLane(int lane)
        {
            var counts = new Dictionary<EnemyKind, int>();
            int nextWave = game.Wave + 1;
            if (!game.Endless && nextWave > game.Level.waves.Count) return counts;
            var def = game.GetWaveDefinition(nextWave);
            if (def == null || def.groups == null) return counts;
            int routeCount = Mathf.Max(1, game.Level.routes.Count);
            int cursor = 0;
            foreach (var g in def.groups)
            {
                for (int i = 0; i < g.count; i++)
                {
                    int targetLane = g.kind >= EnemyKind.Heavy ? 0 : cursor++ % routeCount;
                    if (targetLane == lane)
                        counts[g.kind] = counts.TryGetValue(g.kind, out int c) ? c + 1 : 1;
                }
            }
            return counts;
        }

        string NextWaveSummary()
        {
            int nextWave = game.Wave + 1;
            if (!game.Endless && nextWave > game.Level.waves.Count) return "";
            var def = game.GetWaveDefinition(nextWave);
            if (def == null || def.groups == null) return "";
            var totals = new Dictionary<EnemyKind, int>();
            foreach (var g in def.groups)
                totals[g.kind] = totals.TryGetValue(g.kind, out int c) ? c + g.count : g.count;
            var parts = new List<string>();
            foreach (var kv in totals)
                parts.Add(kv.Value + " " + GuardianBestiary.EnemyName(kv.Key));
            return string.Join(" • ", parts.ToArray());
        }

        void DrawWavePreviewTooltip(Rect bounds, int lane)
        {
            var counts = NextWaveCountsForLane(lane);
            var portalScreen = Pos(PathRenderer.PortalGridPos(game.Level.routes[lane]));
            int rowCount = Mathf.Max(1, counts.Count);
            float w = 276f;
            float h = 52f + rowCount * 34f;
            float tx = Mathf.Clamp(portalScreen.x + 28f, bounds.x + 8f, bounds.xMax - w - 8f);
            float ty = Mathf.Clamp(portalScreen.y - h * 0.4f, bounds.y + 8f, bounds.yMax - h - 8f);

            vfx.DrawRoundedBox(new Rect(tx, ty, w, h), new Color(0.05f, 0.13f, 0.11f, 0.96f), gold, 1.6f);
            string header = game.Endless
                ? "CỔNG " + (lane + 1) + " • VÔ TẬN ĐỢT " + (game.Wave + 1)
                : "CỔNG " + (lane + 1) + " • ĐỢT " + (game.Wave + 1) + " / 5";
            Text(new Rect(tx + 12, ty + 8, w - 24, 24), header, smallBold, gold);
            Fill(new Rect(tx + 12, ty + 34, w - 24, 1f), new Color(0.35f, 0.52f, 0.42f, 0.7f));

            float ry = ty + 42f;
            if (counts.Count == 0)
            {
                Text(new Rect(tx + 12, ry, w - 24, 26), "Không có địch từ cổng này", small, muted);
                return;
            }
            foreach (var kv in counts)
            {
                var tex = EnemyArt(kv.Key);
                if (tex != null) GUI.DrawTexture(new Rect(tx + 12, ry, 26, 26), tex, ScaleMode.ScaleToFit);
                bool isBoss = kv.Key >= EnemyKind.Heavy;
                Text(new Rect(tx + 44, ry + 2, 148, 24), GuardianBestiary.EnemyName(kv.Key), smallBold, isBoss ? gold : ink);
                Text(new Rect(tx + 190, ry + 2, 74, 24), "x" + kv.Value, labelRight, isBoss ? new Color(1f, 0.58f, 0.42f) : mint);
                ry += 34f;
            }
        }

        void DrawGame()
        {
            var pal = CurrentPalette();
            var st = CurrentStyles();

            hud.DrawTopHud(
                game, gameSpeed, vfx, pal, st, Fill, Text, ShadowText, Btn,
                onOpenBestiary: () => showBestiary = true,
                onToggleSpeed: () => gameSpeed = gameSpeed == 1 ? 2 : 1,
                onPause: () => game.TogglePause());
            DrawMap(true);
            hud.DrawSidebar(
                game, selected, skill, towerNames, skillNames, NextWaveSummary(), vfx, pal, st, Fill, Text, Btn,
                onStartWave: () => { game.StartWave(); },
                onRepair: () => { if (game.Repair()) audioBank.PlayRepair(); },
                onCyclePriority: t => { t.priority = (Priority)(((int)t.priority + 1) % 3); },
                onUpgrade: (t, branch) => { if (game.Upgrade(t, branch)) audioBank.PlayUpgrade(); },
                onSell: t => { if (game.Sell(t)) { audioBank.PlaySell(); selected = null; } },
                onSkill: i =>
                {
                    if (i == 2) { if (game.Cast(Skill.Ancient, new V())) audioBank.PlaySkill(); }
                    else { skill = skill == i ? -1 : i; choosing = -1; selected = null; }
                }
            );
            hud.DrawTowerBar(game, towerNames, towerSprites, choosing, pointer, vfx, pal, st, Sprite, Text, Btn, i =>
            {
                choosing = choosing == i ? -1 : i;
                skill = -1;
                selected = null;
            });
            hud.DrawBottomHint(st, Text);
            hud.DrawTitanBossBar(game, vfx, pal, st, Fill, Text);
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

            string[] opts = { "Chơi tiếp", "Chọn màn", "Nâng cấp vĩnh viễn", "Sổ tay Đại Ngàn", "Hướng dẫn", "Cài đặt", "Thoát" };
            for (int i = 0; i < opts.Length; i++)
            {
                if (Btn(new Rect(100, 392 + i * 58, 420, 48), opts[i], true, i == 0))
                {
                    switch (i)
                    {
                        case 0: StartStage(ContinueStage()); break;
                        case 1: screen = "levels"; break;
                        case 2: screen = "upgrades"; break;
                        case 3: showBestiary = true; break;
                        case 4: showHelp = true; break;
                        case 5: showSettings = true; break;
                        case 6: Application.Quit(); break;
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
            ShadowText(new Rect(80, 48, 860, 56), "HÀNH TRÌNH CỦA AN", title, ink);
            Text(new Rect(82, 108, 920, 30), "Mở sẵn toàn bộ 5 chương & Vô tận. Giữ ≥80% HP cây để đạt 3 sao.", small, mint);

            // Difficulty selector
            if (Btn(new Rect(1060, 58, 190, 46), "Thường", true, selectedDifficulty == Difficulty.Normal))
                selectedDifficulty = Difficulty.Normal;
            if (Btn(new Rect(1264, 58, 256, 46), "Khó (+25% HP, -20 SK)", true, selectedDifficulty == Difficulty.Hard))
                selectedDifficulty = Difficulty.Hard;

            string[] stageIcons = { "thorn", "frost", "poison", "enemy_jammer", "enemy_titan" };

            for (int i = 0; i < 5; i++)
            {
                var l = Campaign.Create(i + 1);
                float y = 162 + i * 108;
                vfx.DrawRoundedBox(new Rect(80, y, 1440, 96), cardBg, panelBorder, 1.5f);
                Sprite(stageIcons[i], new Rect(100, y + 10, 76, 76), Color.white);
                Text(new Rect(198, y + 14, 780, 32), "CHƯƠNG " + (i + 1).ToString("00") + "   •   " + l.title, label, ink);
                Text(new Rect(200, y + 50, 780, 28), l.subtitle, small);
                if (save.hardCleared != null && save.hardCleared[i])
                {
                    vfx.DrawRoundedBox(new Rect(986, y + 32, 98, 30), new Color(0.26f, 0.16f, 0.08f), gold, 1.4f);
                    Text(new Rect(986, y + 32, 98, 30), "KHÓ ✓", badge, gold);
                }
                vfx.DrawStarRow(new Vector2(1110, y + 32), save.stars[i], 3, 30f, 8f, gold, new Color(0.28f, 0.38f, 0.34f));
                if (Btn(new Rect(1300, y + 21, 194, 54), "Chơi", true, true))
                    StartStageMode(i + 1, true, selectedDifficulty, false);
            }

            // Endless Mode card
            float ey = 162 + 5 * 108 + 8;
            vfx.DrawRoundedBox(new Rect(80, ey, 1440, 102), new Color(0.10f, 0.16f, 0.18f, 0.96f), gold, 1.8f);
            Sprite("ancient", new Rect(100, ey + 11, 80, 80), Color.white);
            Text(new Rect(198, ey + 14, 860, 34), "CHẾ ĐỘ VÔ TẬN (ENDLESS)   •   Đền Đại Ngàn", label, gold);
            Text(new Rect(200, ey + 52, 860, 30), "Đợt quái leo thang vô hạn • Boss mỗi 5 đợt • Đang chọn: " + (selectedDifficulty == Difficulty.Hard ? "KHÓ" : "THƯỜNG"), small, mint);
            Text(new Rect(1060, ey + 34, 224, 34), "Kỷ lục: Wave " + save.bestEndlessWave, labelRight, gold);
            if (Btn(new Rect(1300, ey + 24, 194, 54), "Chơi Vô tận", true, true))
                StartStageMode(5, true, selectedDifficulty, true);

            if (Btn(new Rect(80, 912, 240, 50), "Về menu")) screen = "menu";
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
                    if (save.Buy(i)) { audioBank.PlayUpgrade(); Persist(); }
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
            if (Btn(new Rect(465, 524, 670, 62), "Chơi lại")) StartStageMode(game.Level.index, true, game.Difficulty, game.Endless);
            if (Btn(new Rect(465, 608, 670, 62), "Menu chính")) screen = "menu";
        }

        void ResultPanel()
        {
            Overlay();
            if (game.Endless)
            {
                ShadowText(new Rect(465, 208, 670, 86), "KẾT THÚC VÔ TẬN • WAVE " + game.Wave, title, gold);
                if (endlessNewRecord) Text(new Rect(465, 290, 670, 32), "KỶ LỤC MỚI! • ĐÃ LƯU WAVE " + save.bestEndlessWave, subtitle, mint);
                Text(new Rect(465, 330, 670, 66), game.Message, label);
                Text(new Rect(465, 424, 670, 110),
                    "Kỷ lục cao nhất: Wave " + save.bestEndlessWave + "   •   Độ khó: " + (game.Difficulty == Difficulty.Hard ? "KHÓ" : "THƯỜNG") +
                    "\nĐịch tiêu diệt: " + game.Kills + "   •   Tháp đã trồng: " + game.Planted +
                    "\nThời gian: " + (int)(game.Elapsed / 60) + "p " + (int)(game.Elapsed % 60) + "g   •   Thưởng wave: " + game.RewardTotal + " SK", label, gold);
                if (Btn(new Rect(465, 578, 670, 56), "Chơi lại Vô tận", true, true))
                    StartStageMode(5, true, game.Difficulty, true);
                if (Btn(new Rect(465, 650, 324, 52), "Chọn màn")) screen = "levels";
                if (Btn(new Rect(811, 650, 324, 52), "Menu chính")) screen = "menu";
                return;
            }
            bool won = game.State == Phase.Victory;
            int stars = won ? Rules.Stars(game.Hp, game.MaxHp) : 0;
            ShadowText(new Rect(465, 212, 670, 90), won ? (game.Level.index == 5 ? "KHU RỪNG ĐÃ ĐƯỢC BẢO VỆ" : "ĐẠI NGÀN VẪN ĐỨNG VỮNG") : "HÃY THỬ LẠI", title, won ? mint : new Color(0.95f, 0.56f, 0.48f));
            Text(new Rect(465, 314, 670, 78), game.Message, label);
            vfx.DrawStarRow(new Vector2(465, 398), stars, 3, 38f, 10f, gold, new Color(0.28f, 0.36f, 0.32f));
            Text(new Rect(465, 452, 670, 100),
                "Địch tiêu diệt: " + game.Kills + "   •   Tháp đã trồng: " + game.Planted + "   •   " + (game.Difficulty == Difficulty.Hard ? "CHẾ ĐỘ KHÓ" : "THƯỜNG") +
                "\nHP cây: " + Mathf.CeilToInt(game.Hp) + " / " + game.MaxHp + "   •   Thời gian: " + (int)(game.Elapsed / 60) + "p " + (int)(game.Elapsed % 60) + "g" +
                "\nThưởng wave thực nhận: " + game.RewardTotal + " Sinh Khí", label, gold);
            if (won && game.Level.index == 5)
            {
                if (Btn(new Rect(465, 578, 324, 56), "Chơi tiếp Vô tận (Wave 6+)", true, true))
                {
                    if (game.ContinueEndless()) { resultSaved = false; SyncAudioState(); }
                }
                if (Btn(new Rect(811, 578, 324, 56), "Chơi lại", true, false))
                    StartStageMode(5, true, game.Difficulty, false);
            }
            else
            {
                if (Btn(new Rect(465, 578, 670, 56), won && game.Level.index < 5 ? "Chương tiếp theo" : "Thử lại", true, true))
                    StartStageMode(won && game.Level.index < 5 ? game.Level.index + 1 : game.Level.index, true, game.Difficulty, false);
            }
            if (Btn(new Rect(465, 650, 324, 52), "Chọn màn")) screen = "levels";
            if (Btn(new Rect(811, 650, 324, 52), "Menu chính")) screen = "menu";
        }

        void Help()
        {
            Overlay();
            ShadowText(new Rect(465, 215, 670, 60), "GIỮ LẤY NGUỒN SỐNG", title, gold);
            Text(new Rect(465, 295, 670, 355),
                "• Trồng tháp trên ô đá xanh; Quả Nổ dùng ô đá vàng sát đường. Ô tím ô nhiễm không thể xây.\n\n" +
                "• Nhấp một tháp để nâng cấp, đổi ưu tiên hoặc bán. Dùng Nấm Băng cùng Cây Độc để giữ địch trong vùng bắn.\n\n" +
                "• Sinh Khí chỉ tự hồi trong wave. Sửa cây giữa các đợt. Kỹ năng mở từ màn 3 (Q / W / E).\n\n" +
                "• Phím 1–5 chọn nhanh tháp, Space bắt đầu wave, Esc hủy thao tác hoặc tạm dừng.", label);
            if (Btn(new Rect(465, 712, 670, 56), "Đã hiểu", true, true)) showHelp = false;
        }

        void SyncAudioState(bool immediate = false)
        {
            if (audioController == null) return;
            if (screen == "play")
            {
                bool isBossPhase = game != null && game.Wave > 0 && IsBossOrHeavyWave(game.Wave) && game.State != Phase.Victory && game.State != Phase.Defeat;
                audioController.SetMusicTrack(isBossPhase ? "bgm_boss" : "bgm_battle", immediate);
                float streamBlend = (game != null && game.Level != null && game.Level.index == 2) ? 0.55f : 0.25f;
                audioController.SetGameplayAmbience(true, streamBlend);
            }
            else
            {
                audioController.SetMusicTrack("bgm_menu", immediate);
                audioController.SetGameplayAmbience(false, 0f);
            }
        }

        void DrawVolumeRow(Rect row, string labelText, float value, Action<float> onChange)
        {
            int pct = Mathf.RoundToInt(Mathf.Clamp01(value) * 100f);
            Text(new Rect(row.x, row.y, row.width - 70f, 24f), labelText, smallBold, ink);
            Text(new Rect(row.x + row.width - 70f, row.y, 70f, 24f), pct + "%", labelRight, gold);

            float barY = row.y + 30f;
            float btnW = 46f;
            float barX = row.x + btnW + 12f;
            float barW = row.width - (btnW + 12f) * 2f;
            var trackRect = new Rect(barX, barY + 6f, barW, 20f);

            if (Btn(new Rect(row.x, barY, btnW, 32f), "-"))
                onChange?.Invoke(Mathf.Clamp01(Mathf.Round((value - 0.1f) * 10f) / 10f));

            vfx.DrawRoundedBox(trackRect, new Color(0.03f, 0.08f, 0.07f), panelBorder, 1.2f);
            float fillW = Mathf.Max(0f, (trackRect.width - 4f) * Mathf.Clamp01(value));
            if (fillW > 0f) Fill(new Rect(trackRect.x + 2f, trackRect.y + 2f, fillW, trackRect.height - 4f), mint);

            var evt = Event.current;
            if ((evt.type == EventType.MouseDown || evt.type == EventType.MouseDrag) && evt.button == 0 && trackRect.Contains(pointer))
            {
                float newVal = Mathf.Clamp01((pointer.x - trackRect.x) / trackRect.width);
                onChange?.Invoke(newVal);
                evt.Use();
            }

            if (Btn(new Rect(barX + barW + 12f, barY, btnW, 32f), "+"))
                onChange?.Invoke(Mathf.Clamp01(Mathf.Round((value + 0.1f) * 10f) / 10f));
        }

        void Settings()
        {
            Overlay();
            ShadowText(new Rect(465, 210, 670, 56), "CÀI ĐẶT", title, gold);
            if (Btn(new Rect(465, 290, 670, 52), "Nhạc nền: " + (save.music ? "Bật" : "Tắt"), true, save.music))
            {
                save.music = !save.music;
                audioController?.SetMusicEnabled(save.music);
                Persist();
            }
            if (audioController != null)
            {
                DrawVolumeRow(new Rect(465, 354, 670, 64), "Âm lượng nhạc nền", audioController.MusicVolume, v => audioController.SetMusicVolume(v));
            }
            if (Btn(new Rect(465, 434, 670, 52), "Hiệu ứng & môi trường: " + (save.sfx ? "Bật" : "Tắt"), true, save.sfx))
            {
                save.sfx = !save.sfx;
                audioController?.SetSfxEnabled(save.sfx);
                Persist();
            }
            if (audioController != null)
            {
                DrawVolumeRow(new Rect(465, 498, 670, 64), "Âm lượng SFX & môi trường", audioController.SfxVolume, v => audioController.SetSfxVolume(v));
            }
            if (Btn(new Rect(465, 582, 670, 52), "Rung màn hình: " + (save.shake ? "Bật" : "Tắt"), true, save.shake))
            {
                save.shake = !save.shake;
                Persist();
            }
            if (Btn(new Rect(465, 720, 670, 54), "Đóng", true, true)) showSettings = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindObjectOfType<GuardianGame>() == null) new GameObject("Eco Guardian").AddComponent<GuardianGame>();
        }
    }
}
