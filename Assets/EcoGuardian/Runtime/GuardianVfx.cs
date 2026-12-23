using System;
using System.Collections.Generic;
using UnityEngine;
using EcoGuardian.Core;

namespace EcoGuardian
{
    /// <summary>
    /// Presentation-only animation, environmental prop, procedural texture, and combat VFX layer.
    /// Never modifies Simulation rules or state.
    /// </summary>
    public sealed class GuardianVfx
    {
        public Texture2D SoftCircle { get; private set; }
        public Texture2D CrispRing { get; private set; }
        public Texture2D DashedRing { get; private set; }
        public Texture2D RoundedPanel { get; private set; }
        public Texture2D StarFilled { get; private set; }
        public Texture2D StarEmpty { get; private set; }
        public Texture2D IceCrystal { get; private set; }
        public Texture2D EnergyOrb { get; private set; }
        public Texture2D ArmorShield { get; private set; }

        sealed class Burst
        {
            public int pad, kind, seed;
            public V from, to;
            public float born, duration;
        }

        sealed class Popup
        {
            public V pos;
            public string text;
            public Color color;
            public float born, duration;
        }

        sealed class DeathGhost
        {
            public EnemyKind kind;
            public V pos;
            public float born, duration;
            public bool flipX;
        }

        public struct PropItem
        {
            public int col, row;
            public V pos;
            public float size;
            public float phase;
        }

        struct AmbientMote
        {
            public float x, y, vx, vy, phase, size;
            public bool isLeaf;
        }

        readonly Dictionary<int, int> prevShots = new Dictionary<int, int>();
        readonly Dictionary<int, int> prevLevels = new Dictionary<int, int>();
        readonly Dictionary<int, int> prevAdaptKey = new Dictionary<int, int>();
        readonly Dictionary<int, float> plantAnim = new Dictionary<int, float>();
        readonly Dictionary<int, float> shotAnim = new Dictionary<int, float>();
        readonly Dictionary<int, V> shotTarget = new Dictionary<int, V>();
        readonly Dictionary<int, float> bloomAnim = new Dictionary<int, float>();

        readonly Dictionary<int, float> prevEnemyHp = new Dictionary<int, float>();
        readonly Dictionary<int, V> prevEnemyPos = new Dictionary<int, V>();
        readonly Dictionary<int, EnemyKind> prevEnemyKind = new Dictionary<int, EnemyKind>();
        readonly Dictionary<int, bool> enemyFlipX = new Dictionary<int, bool>();
        readonly Dictionary<int, float> hitFlash = new Dictionary<int, float>();
        readonly Dictionary<int, float> dmgPopupCooldown = new Dictionary<int, float>();

        readonly HashSet<Fx> seenEffects = new HashSet<Fx>();
        readonly List<Burst> bursts = new List<Burst>();
        readonly List<Popup> popups = new List<Popup>();
        readonly List<DeathGhost> deaths = new List<DeathGhost>();
        readonly List<PropItem> props = new List<PropItem>();
        readonly AmbientMote[] motes = new AmbientMote[26];

        bool texturesReady;
        bool motesInit;
        int cachedStage = -1;
        int prevWave;
        float simTime;
        float uiTime;
        float waveBannerStart = -10f;
        string waveBannerTitle = "";
        string waveBannerSub = "";

        public void Reset(int stage)
        {
            prevShots.Clear();
            prevLevels.Clear();
            prevAdaptKey.Clear();
            plantAnim.Clear();
            shotAnim.Clear();
            shotTarget.Clear();
            bloomAnim.Clear();
            prevEnemyHp.Clear();
            prevEnemyPos.Clear();
            prevEnemyKind.Clear();
            enemyFlipX.Clear();
            hitFlash.Clear();
            dmgPopupCooldown.Clear();
            seenEffects.Clear();
            bursts.Clear();
            popups.Clear();
            deaths.Clear();
            prevWave = 0;
            simTime = 0;
            waveBannerStart = -10f;
            EnsureProps(stage);
        }

        public void EnsureTextures()
        {
            if (texturesReady) return;
            texturesReady = true;
            SoftCircle = BuildSoftCircle(128);
            CrispRing = BuildRing(256, 2.8f, false);
            DashedRing = BuildRing(256, 3.0f, true);
            RoundedPanel = BuildRoundedPanel(64, 10f);
            StarFilled = BuildStar(64, true);
            StarEmpty = BuildStar(64, false);
            IceCrystal = BuildIceCrystal(64);
            EnergyOrb = BuildEnergyOrb(64);
            ArmorShield = BuildArmorShield(64);
            InitMotes();
        }

        void InitMotes()
        {
            if (motesInit) return;
            motesInit = true;
            var r = new System.Random(1337);
            for (int i = 0; i < motes.Length; i++)
            {
                bool leaf = i % 3 == 0;
                motes[i] = new AmbientMote
                {
                    x = (float)r.NextDouble(),
                    y = (float)r.NextDouble(),
                    vx = leaf ? 0.012f + (float)r.NextDouble() * 0.014f : ((float)r.NextDouble() - 0.5f) * 0.016f,
                    vy = leaf ? 0.018f + (float)r.NextDouble() * 0.016f : ((float)r.NextDouble() - 0.5f) * 0.012f,
                    phase = (float)(r.NextDouble() * Math.PI * 2),
                    size = leaf ? 6f + (float)r.NextDouble() * 4f : 5f + (float)r.NextDouble() * 6f,
                    isLeaf = leaf
                };
            }
        }

        public void EnsureProps(int stage)
        {
            if (cachedStage == stage && props.Count > 0) return;
            cachedStage = stage;
            props.Clear();
            var level = Campaign.Create(Mathf.Clamp(stage, 1, 5));
            var r = new System.Random(7109 + stage * 313);
            var treePos = new V(19, 5);
            // Curated painterly prop slots (col, row) in 4x2 props-painted.png:
            // (0,0) mossy boulder, (1,0) rune pillar, (2,0) mossy stump, (3,0) glowing mushrooms
            // (0,1) fern tuft, (1,1) tree canopy, (2,1) stone arch, (3,1) corruption crystal
            int[] cols = { 0, 1, 2, 3, 0, 1, 0, 3, 0, 1 };
            int[] rows = { 0, 0, 0, 0, 1, 1, 1, 0, 0, 1 };

            for (int attempts = 0; attempts < 260 && props.Count < 24; attempts++)
            {
                float gx = 0.25f + (float)r.NextDouble() * 18.8f;
                float gy = 0.25f + (float)r.NextDouble() * 9.8f;
                var candidate = new V(gx, gy);
                if (V.Distance(candidate, treePos) < 2.25f) continue;
                bool blocked = false;
                foreach (var route in level.routes)
                {
                    for (int i = 1; i < route.points.Count; i++)
                    {
                        if (Campaign.SegmentDistance(candidate, route.points[i - 1], route.points[i]) < 0.96f)
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (blocked) break;
                }
                if (blocked) continue;
                foreach (var pad in level.pads)
                {
                    if (V.Distance(candidate, pad.position) < 1.12f) { blocked = true; break; }
                }
                if (blocked) continue;
                foreach (var existing in props)
                {
                    if (V.Distance(candidate, existing.pos) < 1.25f) { blocked = true; break; }
                }
                if (blocked) continue;

                int pick = r.Next(cols.Length);
                int c = cols[pick];
                int row = rows[pick];
                // Stage-specific thematic weighting
                if (stage == 2 && r.NextDouble() < 0.35) { c = 3; row = 0; } // glowing mushrooms near poisoned stream
                if (stage >= 4 && r.NextDouble() < 0.25) { c = 1; row = 0; } // ancient rune stones
                float baseSize = (c == 1 && row == 1) ? 74f : (c == 0 && row == 1) ? 50f : 56f;
                props.Add(new PropItem
                {
                    col = c,
                    row = row,
                    pos = candidate,
                    size = baseSize + (float)r.NextDouble() * 14f,
                    phase = (float)(r.NextDouble() * Math.PI * 2)
                });
            }
        }

        public void Sync(Simulation sim, float dt, float unscaledDt)
        {
            EnsureTextures();
            EnsureProps(sim.Level.index);
            uiTime += unscaledDt;
            simTime = sim.Elapsed;

            if (sim.State != Phase.Paused)
            {
                for (int i = 0; i < motes.Length; i++)
                {
                    var m = motes[i];
                    float sway = Mathf.Sin(uiTime * 1.4f + m.phase) * 0.008f;
                    m.x += (m.vx + sway) * unscaledDt;
                    m.y += m.vy * unscaledDt;
                    if (m.x < -0.02f) m.x = 1.02f;
                    if (m.x > 1.02f) m.x = -0.02f;
                    if (m.y < -0.02f) m.y = 1.02f;
                    if (m.y > 1.02f) m.y = -0.02f;
                    motes[i] = m;
                }
            }

            if (sim.Wave > prevWave)
            {
                prevWave = sim.Wave;
                waveBannerStart = uiTime;
                if (sim.Endless)
                {
                    waveBannerTitle = "VÔ TẬN • ĐỢT " + sim.Wave;
                    waveBannerSub = sim.Wave % 5 == 0
                        ? "CẢNH BÁO: ĐỢT BOSS VÔ TẬN!"
                        : "Bảo vệ Cây Mẹ • " + sim.Remaining + " mục tiêu";
                }
                else
                {
                    waveBannerTitle = "ĐỢT TẤN CÔNG " + sim.Wave + " / 5";
                    waveBannerSub = sim.Wave == 5
                        ? (sim.Level.index == 5 ? "CẢNH BÁO: TITAN LUMBER-X TIẾN VÀO RỪNG!" : "Đợt cuối cùng • Giữ vững phòng tuyến!")
                        : "Bảo vệ Cây Mẹ • " + sim.Remaining + " mục tiêu";
                }
            }

            var activePads = new HashSet<int>();
            foreach (var t in sim.Towers)
            {
                activePads.Add(t.pad);
                if (!prevLevels.TryGetValue(t.pad, out int oldLvl))
                {
                    plantAnim[t.pad] = simTime;
                    prevLevels[t.pad] = t.level;
                    prevShots[t.pad] = t.shots;
                    prevAdaptKey[t.pad] = ((int)t.adaptation << 4) | t.adaptationTier;
                    bursts.Add(new Burst { pad = t.pad, kind = 30, from = sim.Level.pads[t.pad].position, to = sim.Level.pads[t.pad].position, born = simTime, duration = 0.45f, seed = t.pad * 13 });
                }
                else
                {
                    if (t.level > oldLvl)
                    {
                        plantAnim[t.pad] = simTime;
                        prevLevels[t.pad] = t.level;
                        var p = sim.Level.pads[t.pad].position;
                        popups.Add(new Popup { pos = new V(p.x, p.y - 0.55f), text = "CẤP " + t.level + "!", color = new Color(0.98f, 0.85f, 0.45f), born = simTime, duration = 0.95f });
                        bursts.Add(new Burst { pad = t.pad, kind = 31, from = p, to = p, born = simTime, duration = 0.5f, seed = t.level * 29 + t.pad });
                    }
                    int adaptKey = ((int)t.adaptation << 4) | t.adaptationTier;
                    if (prevAdaptKey.TryGetValue(t.pad, out int oldAdapt) && t.adaptationTier > 0 && adaptKey != oldAdapt)
                    {
                        var p = sim.Level.pads[t.pad].position;
                        string label = "THÍCH NGHI: " + Rules.AdaptationName[(int)t.adaptation].ToUpper() + " " + Rules.AdaptationRoman(t.adaptationTier) + "!";
                        popups.Add(new Popup { pos = new V(p.x, p.y - 0.78f), text = label, color = new Color(0.48f, 0.96f, 0.84f), born = simTime, duration = 1.25f });
                        bursts.Add(new Burst { pad = t.pad, kind = 32, from = p, to = p, born = simTime, duration = 0.65f, seed = adaptKey });
                    }
                    prevAdaptKey[t.pad] = adaptKey;
                    int oldShots = prevShots.TryGetValue(t.pad, out int sVal) ? sVal : 0;
                    prevShots[t.pad] = t.shots;
                    if (t.shots > oldShots && t.kind != TowerKind.Bloom)
                    {
                        shotAnim[t.pad] = simTime;
                    }
                }
            }

            // Cleanup sold/removed towers
            var toRemovePads = new List<int>();
            foreach (int p in prevLevels.Keys) if (!activePads.Contains(p)) toRemovePads.Add(p);
            foreach (int p in toRemovePads) { prevLevels.Remove(p); prevShots.Remove(p); prevAdaptKey.Remove(p); plantAnim.Remove(p); shotAnim.Remove(p); shotTarget.Remove(p); bloomAnim.Remove(p); }

            // Consume new simulation Fx events once
            foreach (var fx in sim.Effects)
            {
                if (!seenEffects.Add(fx)) continue;
                if (fx.kind < 5)
                {
                    // Find matching tower pad
                    int matchPad = -1;
                    for (int i = 0; i < sim.Towers.Count; i++)
                    {
                        var padPos = sim.Level.pads[sim.Towers[i].pad].position;
                        if (V.Distance(padPos, fx.from) < 0.1f) { matchPad = sim.Towers[i].pad; break; }
                    }
                    if (matchPad >= 0) shotTarget[matchPad] = fx.to;
                    bursts.Add(new Burst { pad = matchPad, kind = fx.kind, from = fx.from, to = fx.to, born = simTime, duration = 0.62f, seed = bursts.Count * 17 + fx.kind });
                }
                else if (fx.kind == 13) // Bloom harvest
                {
                    int matchPad = -1; int gain = 15;
                    foreach (var t in sim.Towers)
                    {
                        if (V.Distance(sim.Level.pads[t.pad].position, fx.from) < 0.1f)
                        {
                            matchPad = t.pad;
                            gain = new[] { 15, 20, 30 }[t.level - 1];
                            break;
                        }
                    }
                    if (matchPad >= 0) bloomAnim[matchPad] = simTime;
                    popups.Add(new Popup { pos = new V(fx.from.x, fx.from.y - 0.55f), text = "+" + gain, color = new Color(0.98f, 0.84f, 0.36f), born = simTime, duration = 1.0f });
                    bursts.Add(new Burst { pad = matchPad, kind = 13, from = fx.from, to = fx.to, born = simTime, duration = 0.7f, seed = 99 });
                }
                else if (fx.kind == 14) // Bomb blast
                {
                    bursts.Add(new Burst { pad = -1, kind = 14, from = fx.from, to = fx.to, born = simTime, duration = 0.68f, seed = bursts.Count * 31 });
                }
                else if (fx.kind == 10 || fx.kind == 11 || fx.kind == 12) // Rain / Roots / Shockwave
                {
                    bursts.Add(new Burst { pad = -1, kind = fx.kind, from = fx.from, to = fx.to, born = simTime, duration = 0.85f, seed = fx.kind * 41 });
                }
                else if (fx.kind == 20) // Enemy killed
                {
                    bursts.Add(new Burst { pad = -1, kind = 20, from = fx.from, to = fx.to, born = simTime, duration = 0.48f, seed = bursts.Count * 23 });
                }
            }
            // Trim seenEffects safely (only keep live ones)
            seenEffects.RemoveWhere(f => !sim.Effects.Contains(f));

            // Track enemies for facing, hit-flash, damage popups, and death ghosts
            var aliveIds = new HashSet<int>();
            foreach (var e in sim.Enemies)
            {
                if (e.removed) continue;
                aliveIds.Add(e.id);
                if (prevEnemyPos.TryGetValue(e.id, out V oldPos))
                {
                    float dx = e.position.x - oldPos.x;
                    if (Mathf.Abs(dx) > 0.001f) enemyFlipX[e.id] = dx < 0;
                }
                else
                {
                    var pts = sim.Level.routes[e.route].points;
                    if (pts.Count > 1) enemyFlipX[e.id] = pts[1].x < pts[0].x;
                }
                prevEnemyPos[e.id] = e.position;
                prevEnemyKind[e.id] = e.kind;

                if (prevEnemyHp.TryGetValue(e.id, out float oldHp) && e.hp < oldHp - 0.1f)
                {
                    hitFlash[e.id] = simTime;
                    float dmg = oldHp - e.hp;
                    float lastPop = dmgPopupCooldown.TryGetValue(e.id, out float lp) ? lp : -10f;
                    if (simTime - lastPop > 0.28f && dmg >= 2f && popups.Count < 45)
                    {
                        dmgPopupCooldown[e.id] = simTime;
                        popups.Add(new Popup
                        {
                            pos = new V(e.position.x + (((e.id * 7) % 5) - 2) * 0.06f, e.position.y - 0.42f),
                            text = "-" + Mathf.RoundToInt(dmg),
                            color = e.poisonTime > 0 ? new Color(0.68f, 0.96f, 0.48f) : new Color(0.98f, 0.95f, 0.85f),
                            born = simTime,
                            duration = 0.65f
                        });
                    }
                }
                prevEnemyHp[e.id] = e.hp;
            }

            var goneIds = new List<int>();
            foreach (int id in prevEnemyHp.Keys) if (!aliveIds.Contains(id)) goneIds.Add(id);
            foreach (int id in goneIds)
            {
                if (prevEnemyPos.TryGetValue(id, out V lastPos) && prevEnemyKind.TryGetValue(id, out EnemyKind kind))
                {
                    // If died away from Ancient Tree, spawn death ghost & gold reward popup
                    if (V.Distance(lastPos, new V(19, 5)) > 0.35f)
                    {
                        bool flip = enemyFlipX.TryGetValue(id, out bool fl) && fl;
                        deaths.Add(new DeathGhost { kind = kind, pos = lastPos, born = simTime, duration = 0.35f, flipX = flip });
                        int reward = Rules.Enemies[(int)kind].reward;
                        if (popups.Count < 48)
                        {
                            popups.Add(new Popup
                            {
                                pos = new V(lastPos.x, lastPos.y - 0.4f),
                                text = "+" + reward,
                                color = new Color(0.98f, 0.83f, 0.42f),
                                born = simTime,
                                duration = 0.85f
                            });
                        }
                    }
                }
                prevEnemyHp.Remove(id);
                prevEnemyPos.Remove(id);
                prevEnemyKind.Remove(id);
                enemyFlipX.Remove(id);
                hitFlash.Remove(id);
                dmgPopupCooldown.Remove(id);
            }

            bursts.RemoveAll(b => simTime - b.born > b.duration);
            if (bursts.Count > 110) bursts.RemoveRange(0, bursts.Count - 110);
            popups.RemoveAll(p => simTime - p.born > p.duration);
            deaths.RemoveAll(d => simTime - d.born > d.duration);
        }

        public Vector2 TowerScaleAndRecoil(int pad, out float recoilY, out float swayAngle)
        {
            float sx = 1f, sy = 1f;
            recoilY = 0f;
            swayAngle = Mathf.Sin(uiTime * 2.1f + pad * 1.1f) * 1.6f;

            if (plantAnim.TryGetValue(pad, out float pBorn))
            {
                float age = simTime - pBorn;
                if (age >= 0 && age < 0.38f)
                {
                    float t = age / 0.38f;
                    float wave = Mathf.Sin(t * Mathf.PI * 2.5f) * (1f - t) * 0.24f;
                    sx = 1f - wave;
                    sy = 1f + wave;
                }
            }
            if (shotAnim.TryGetValue(pad, out float sBorn))
            {
                float age = simTime - sBorn;
                if (age >= 0 && age < 0.16f)
                {
                    float k = Mathf.Sin((age / 0.16f) * Mathf.PI);
                    recoilY = k * 5.5f;
                    sx *= 1f + k * 0.08f;
                    sy *= 1f - k * 0.08f;
                }
            }
            if (bloomAnim.TryGetValue(pad, out float bBorn))
            {
                float age = simTime - bBorn;
                if (age >= 0 && age < 0.5f)
                {
                    float k = Mathf.Sin((age / 0.5f) * Mathf.PI);
                    sx *= 1f + k * 0.14f;
                    sy *= 1f + k * 0.14f;
                }
            }
            return new Vector2(sx, sy);
        }

        public bool IsEnemyFlashing(int id)
        {
            return hitFlash.TryGetValue(id, out float t) && simTime - t >= 0 && simTime - t < 0.11f;
        }

        public bool IsEnemyFlipped(int id)
        {
            return enemyFlipX.TryGetValue(id, out bool f) && f;
        }

        public void DrawRoundedBox(Rect r, Color fill, Color border, float borderPx = 1.5f)
        {
            EnsureTextures();
            GUI.color = border;
            GUI.DrawTexture(r, RoundedPanel);
            GUI.color = fill;
            GUI.DrawTexture(new Rect(r.x + borderPx, r.y + borderPx, Mathf.Max(1, r.width - borderPx * 2), Mathf.Max(1, r.height - borderPx * 2)), RoundedPanel);
            GUI.color = Color.white;
        }

        public void DrawCrispRing(Vector2 center, float radius, Color color, bool dashed = false)
        {
            EnsureTextures();
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2, radius * 2), dashed ? DashedRing : CrispRing);
            GUI.color = Color.white;
        }

        public void DrawContactShadow(Vector2 groundCenter, float width, float height, float alpha = 0.45f)
        {
            EnsureTextures();
            GUI.color = new Color(0.02f, 0.04f, 0.03f, alpha);
            GUI.DrawTexture(new Rect(groundCenter.x - width * 0.5f, groundCenter.y - height * 0.5f, width, height), SoftCircle);
            GUI.color = Color.white;
        }

        public void DrawStarRow(Vector2 topLeft, int filled, int total, float size, float gap, Color filledColor, Color emptyColor)
        {
            EnsureTextures();
            for (int i = 0; i < total; i++)
            {
                bool on = i < filled;
                GUI.color = on ? filledColor : emptyColor;
                GUI.DrawTexture(new Rect(topLeft.x + i * (size + gap), topLeft.y, size, size), on ? StarFilled : StarEmpty);
            }
            GUI.color = Color.white;
        }

        public static Color TowerAffinityColor(TowerKind kind)
        {
            switch (kind)
            {
                case TowerKind.Thorn: return new Color(0.56f, 0.92f, 0.50f);
                case TowerKind.Frost: return new Color(0.46f, 0.88f, 1.00f);
                case TowerKind.Bloom: return new Color(0.98f, 0.82f, 0.36f);
                case TowerKind.Bomb: return new Color(1.00f, 0.58f, 0.28f);
                case TowerKind.Poison: return new Color(0.68f, 0.96f, 0.42f);
                default: return new Color(0.56f, 0.90f, 0.68f);
            }
        }

        public void DrawProps(Texture2D propsTex, Func<V, Vector2> toScreen)
        {
            if (propsTex == null) return;
            EnsureTextures();
            foreach (var pr in props)
            {
                var p = toScreen(pr.pos);
                DrawContactShadow(new Vector2(p.x, p.y + pr.size * 0.22f), pr.size * 0.85f, pr.size * 0.32f, 0.38f);
                float sway = (pr.row == 1 && (pr.col == 0 || pr.col == 1)) ? Mathf.Sin(uiTime * 1.7f + pr.phase) * 1.4f : 0f;
                var old = GUI.matrix;
                if (Mathf.Abs(sway) > 0.01f) GUIUtility.RotateAroundPivot(sway, new Vector2(p.x, p.y + pr.size * 0.2f));
                var uv = new Rect(pr.col * 0.25f, (1 - pr.row) * 0.5f, 0.25f, 0.5f);
                GUI.color = new Color(0.92f, 0.96f, 0.93f, 0.96f);
                GUI.DrawTextureWithTexCoords(new Rect(p.x - pr.size * 0.5f, p.y - pr.size * 0.68f, pr.size, pr.size), propsTex, uv);
                GUI.matrix = old;
            }
            GUI.color = Color.white;
        }

        public void DrawFireAnim(Texture2D fxSheet, Vector2 center, float size)
        {
            EnsureTextures();
            GUI.color = new Color(1f, 0.48f, 0.14f, 0.35f + 0.12f * Mathf.Sin(uiTime * 11f));
            GUI.DrawTexture(new Rect(center.x - size * 0.6f, center.y - size * 0.35f, size * 1.2f, size * 0.7f), SoftCircle);
            if (fxSheet != null)
            {
                int frame = Mathf.FloorToInt(uiTime * 10f) % 4;
                // Unity DrawTextureWithTexCoords uses bottom-left Y=0. Row 0 (top) -> y=0.75.
                var uv = new Rect(frame * 0.25f, 0.75f, 0.25f, 0.25f);
                GUI.color = Color.white;
                GUI.DrawTextureWithTexCoords(new Rect(center.x - size * 0.5f, center.y - size * 0.85f, size, size), fxSheet, uv);
            }
            GUI.color = Color.white;
        }

        public void DrawDeaths(Func<TowerKind, Texture2D> _, Dictionary<EnemyKind, Texture2D> enemyTex, Func<V, Vector2> toScreen, float cell)
        {
            foreach (var d in deaths)
            {
                float t = Mathf.Clamp01((simTime - d.born) / d.duration);
                float alpha = 1f - t;
                float size = (d.kind == EnemyKind.Titan ? 104f : d.kind >= EnemyKind.Heavy ? 78f : 48f) * (1f - t * 0.45f);
                var p = toScreen(d.pos);
                if (enemyTex.TryGetValue(d.kind, out var tex) && tex != null)
                {
                    GUI.color = new Color(1f, 0.85f, 0.65f, alpha * 0.85f);
                    var r = d.flipX ? new Rect(p.x + size * 0.5f, p.y - size * 0.5f, -size, size) : new Rect(p.x - size * 0.5f, p.y - size * 0.5f, size, size);
                    GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
                }
            }
            GUI.color = Color.white;
        }

        public void DrawCombatBursts(Texture2D fxSheet, Func<V, Vector2> toScreen, float cell)
        {
            EnsureTextures();
            foreach (var b in bursts)
            {
                float age = simTime - b.born;
                if (age < 0 || age > b.duration) continue;

                // Plant / Upgrade / Adaptation leaf-gold-cyan burst
                if (b.kind == 30 || b.kind == 31 || b.kind == 32)
                {
                    float t = age / b.duration;
                    var p = toScreen(b.from);
                    Color c = b.kind == 32 ? new Color(0.46f, 0.96f, 0.84f, 1f - t)
                            : b.kind == 31 ? new Color(0.98f, 0.84f, 0.42f, 1f - t)
                            : new Color(0.55f, 0.92f, 0.65f, 1f - t);
                    DrawCrispRing(p, (0.3f + t * (b.kind == 32 ? 1.05f : 0.7f)) * cell, c, false);
                    if (b.kind == 32)
                        DrawCrispRing(p, (0.15f + t * 0.65f) * cell, new Color(0.98f, 0.92f, 0.62f, (1f - t) * 0.85f), true);
                    continue;
                }

                // Bloom harvest ripple
                if (b.kind == 13)
                {
                    float t = age / b.duration;
                    var p = toScreen(b.from);
                    DrawCrispRing(p, (0.25f + t * 0.85f) * cell, new Color(0.98f, 0.82f, 0.36f, 1f - t));
                    continue;
                }

                // Rain / Roots / Shockwave / Death
                if (b.kind == 10 || b.kind == 11 || b.kind == 12 || b.kind == 20)
                {
                    float t = age / b.duration;
                    var p = toScreen(b.to);
                    float maxR = b.kind == 10 ? 3f : b.kind == 11 ? 2f : b.kind == 12 ? 3f : 0.75f;
                    Color c = b.kind == 10 ? new Color(0.48f, 0.86f, 1f, 1f - t)
                            : b.kind == 11 ? new Color(0.45f, 0.92f, 0.56f, 1f - t)
                            : b.kind == 12 ? new Color(1f, 0.52f, 0.24f, 1f - t)
                            : new Color(0.98f, 0.78f, 0.45f, 1f - t);
                    DrawCrispRing(p, (0.15f + t * 0.85f) * cell * maxR, c);
                    if (b.kind == 10)
                    {
                        for (int i = 0; i < 8; i++)
                        {
                            float a = i * Mathf.PI * 0.25f + b.seed;
                            float d = (0.2f + (i % 3) * 0.28f) * cell * 2.4f;
                            var rp = p + new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d - (1f - t) * 28f);
                            DrawThickSegment(rp, rp + new Vector2(-3f, 12f), 2f, new Color(0.65f, 0.92f, 1f, 1f - t));
                        }
                    }
                    continue;
                }

                // Bomb AoE explosion
                if (b.kind == 14)
                {
                    float t = age / b.duration;
                    var p = toScreen(b.from);
                    DrawCrispRing(p, (0.3f + t * 1.6f) * cell, new Color(1f, 0.68f, 0.28f, 1f - t));
                    if (fxSheet != null)
                    {
                        int frame = Mathf.Clamp(Mathf.FloorToInt(t * 4f), 0, 3);
                        float sz = cell * (1.8f + t * 1.1f);
                        GUI.color = new Color(1f, 1f, 1f, 1f - t * 0.4f);
                        // Row 1 (second from top) -> y = 0.50 in bottom-left UVs
                        GUI.DrawTextureWithTexCoords(new Rect(p.x - sz * 0.5f, p.y - sz * 0.5f, sz, sz), fxSheet, new Rect(frame * 0.25f, 0.5f, 0.25f, 0.25f));
                    }
                    continue;
                }

                // Tower projectile (0=Thorn, 1=Frost, 4=Poison)
                var start = toScreen(b.from) + new Vector2(0, -18f);
                var end = toScreen(b.to);
                Color col = b.kind == 1 ? new Color(0.55f, 0.92f, 1f) : b.kind == 4 ? new Color(0.66f, 0.96f, 0.42f) : new Color(0.92f, 0.94f, 0.62f);

                // Muzzle flash
                if (age < 0.12f)
                {
                    float ma = 1f - age / 0.12f;
                    float ms = 18f + age * 140f;
                    GUI.color = new Color(col.r, col.g, col.b, ma * 0.85f);
                    GUI.DrawTexture(new Rect(start.x - ms * 0.5f, start.y - ms * 0.5f, ms, ms), SoftCircle);
                }

                const float flight = 0.24f;
                if (age <= flight)
                {
                    float t = age / flight;
                    Vector2 cur = Vector2.Lerp(start, end, t);
                    if (b.kind == 4) cur.y -= Mathf.Sin(t * Mathf.PI) * 20f;
                    Vector2 dir = (end - start).normalized;
                    DrawThickSegment(cur - dir * 18f, cur, b.kind == 1 ? 3.5f : 2.5f, new Color(col.r, col.g, col.b, 0.78f));
                    GUI.color = col;
                    float head = b.kind == 4 ? 12f : 10f;
                    GUI.DrawTexture(new Rect(cur.x - head * 0.5f, cur.y - head * 0.5f, head, head), SoftCircle);
                }
                else if (fxSheet != null && (b.kind == 1 || b.kind == 4))
                {
                    float ht = Mathf.Clamp01((age - flight) / (b.duration - flight));
                    int frame = Mathf.Clamp(Mathf.FloorToInt(ht * 4f), 0, 3);
                    float sz = cell * (0.95f + ht * 0.4f);
                    // Row 2 (Frost) -> y=0.25; Row 3 (Poison) -> y=0.0
                    float rowY = b.kind == 1 ? 0.25f : 0f;
                    GUI.color = new Color(1f, 1f, 1f, 1f - ht * 0.4f);
                    GUI.DrawTextureWithTexCoords(new Rect(end.x - sz * 0.5f, end.y - sz * 0.5f, sz, sz), fxSheet, new Rect(frame * 0.25f, rowY, 0.25f, 0.25f));
                }
                else
                {
                    float ht = Mathf.Clamp01((age - flight) / (b.duration - flight));
                    DrawCrispRing(end, 6f + ht * 24f, new Color(col.r, col.g, col.b, 1f - ht));
                }
            }
            GUI.color = Color.white;
        }

        public void DrawPopups(Func<V, Vector2> toScreen, GUIStyle style)
        {
            foreach (var pop in popups)
            {
                float t = Mathf.Clamp01((simTime - pop.born) / pop.duration);
                var p = toScreen(pop.pos);
                p.y -= t * 28f;
                float alpha = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
                var shadow = new Color(0.02f, 0.05f, 0.04f, alpha * 0.9f);
                var old = style.normal.textColor;
                style.normal.textColor = shadow;
                GUI.Label(new Rect(p.x - 44, p.y - 11, 90, 26), pop.text, style);
                style.normal.textColor = new Color(pop.color.r, pop.color.g, pop.color.b, alpha);
                GUI.Label(new Rect(p.x - 45, p.y - 12, 90, 26), pop.text, style);
                style.normal.textColor = old;
            }
        }

        public void DrawAmbientLife(Rect bounds, int stage)
        {
            EnsureTextures();
            for (int i = 0; i < motes.Length; i++)
            {
                var m = motes[i];
                float x = bounds.x + m.x * bounds.width;
                float y = bounds.y + m.y * bounds.height;
                float pulse = 0.45f + 0.55f * Mathf.Sin(uiTime * 2.8f + m.phase);
                if (m.isLeaf)
                {
                    GUI.color = stage == 3
                        ? new Color(0.95f, 0.55f, 0.25f, 0.32f + pulse * 0.25f)
                        : new Color(0.55f, 0.85f, 0.48f, 0.28f + pulse * 0.22f);
                    GUI.DrawTexture(new Rect(x, y, m.size, m.size * 0.6f), SoftCircle);
                }
                else
                {
                    Color glow = stage == 3 ? new Color(1f, 0.62f, 0.25f, 0.25f + pulse * 0.38f)
                               : stage == 4 ? new Color(0.75f, 0.65f, 1f, 0.22f + pulse * 0.32f)
                               : new Color(0.68f, 0.96f, 0.72f, 0.22f + pulse * 0.36f);
                    GUI.color = glow;
                    GUI.DrawTexture(new Rect(x - m.size * 0.5f, y - m.size * 0.5f, m.size, m.size), SoftCircle);
                }
            }
            GUI.color = Color.white;
        }

        public void DrawWaveBanner(Rect boardBounds, GUIStyle titleStyle, GUIStyle subStyle)
        {
            float age = uiTime - waveBannerStart;
            if (age < 0 || age > 2.4f) return;
            float alpha = age < 0.3f ? age / 0.3f : age > 1.8f ? (2.4f - age) / 0.6f : 1f;
            float w = 520f, h = 76f;
            float bx = boardBounds.x + (boardBounds.width - w) * 0.5f;
            float by = boardBounds.y + 22f - (1f - Mathf.Min(1f, age / 0.25f)) * 12f;
            DrawRoundedBox(new Rect(bx, by, w, h), new Color(0.05f, 0.13f, 0.11f, 0.88f * alpha), new Color(0.84f, 0.71f, 0.41f, 0.85f * alpha), 2f);

            var oldT = titleStyle.normal.textColor;
            var oldS = subStyle.normal.textColor;
            titleStyle.normal.textColor = new Color(0.96f, 0.84f, 0.52f, alpha);
            GUI.Label(new Rect(bx, by + 8f, w, 34f), waveBannerTitle, titleStyle);
            subStyle.normal.textColor = new Color(0.78f, 0.92f, 0.84f, alpha);
            GUI.Label(new Rect(bx, by + 40f, w, 26f), waveBannerSub, subStyle);
            titleStyle.normal.textColor = oldT;
            subStyle.normal.textColor = oldS;
        }

        static void DrawThickSegment(Vector2 a, Vector2 b, float thickness, Color c)
        {
            var old = GUI.matrix;
            float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            GUIUtility.RotateAroundPivot(angle, a);
            GUI.color = c;
            GUI.DrawTexture(new Rect(a.x, a.y - thickness * 0.5f, (b - a).magnitude, thickness), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.matrix = old;
        }

        static Texture2D BuildSoftCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = size * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = d >= 1f ? 0f : Mathf.Pow(1f - d, 1.8f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static Texture2D BuildRing(int size, float thickness, bool dashed)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = size * 0.5f;
            float radius = half - thickness - 2f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = y + 0.5f - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float d = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - radius);
                    float a = Mathf.Clamp01(1f - (d - thickness * 0.35f) / 1.8f);
                    if (dashed && a > 0f)
                    {
                        float ang = Mathf.Atan2(dy, dx);
                        if (Mathf.Sin(ang * 24f) < 0.05f) a = 0f;
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static Texture2D BuildRoundedPanel(int size, float radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float dist = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    float a = Mathf.Clamp01(radius - dist + 0.7f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static Texture2D BuildStar(int size, bool filled)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = size * 0.5f;
            float outerR = half * 0.86f;
            float innerR = half * 0.39f;
            var poly = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float r = i % 2 == 0 ? outerR : innerR;
                float ang = -Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                poly[i] = new Vector2(half + Mathf.Cos(ang) * r, half - Mathf.Sin(ang) * r);
            }
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var pt = new Vector2(x + 0.5f, y + 0.5f);
                    bool inside = PointInPolygon(pt, poly);
                    float edgeDist = DistanceToPolygon(pt, poly);
                    float a = filled
                        ? (inside ? Mathf.Clamp01(edgeDist + 0.7f) : Mathf.Clamp01(0.7f - edgeDist))
                        : Mathf.Clamp01(2.2f - edgeDist);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static Texture2D BuildIceCrystal(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = size * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = y + 0.5f - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 0f;
                    if (dist < half * 0.85f)
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            float ang = k * Mathf.PI / 3f;
                            float proj = Mathf.Abs(dx * (-Mathf.Sin(ang)) + dy * Mathf.Cos(ang));
                            a = Mathf.Max(a, Mathf.Clamp01(2.4f - proj));
                        }
                        if (dist < half * 0.3f) a = Mathf.Max(a, 0.9f);
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static Texture2D BuildEnergyOrb(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = size * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = Mathf.Abs(y + 0.5f - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - half) / half;
                    float diamond = dx * 1.25f + dy * 0.9f;
                    float radial = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Max(diamond < 0.85f ? 1f : 0f, radial < 0.95f ? Mathf.Pow(1f - radial / 0.95f, 2.2f) * 0.6f : 0f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static Texture2D BuildArmorShield(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = size * 0.5f;
            var poly = new[]
            {
                new Vector2(half, size * 0.1f),
                new Vector2(size * 0.84f, size * 0.24f),
                new Vector2(size * 0.78f, size * 0.66f),
                new Vector2(half, size * 0.9f),
                new Vector2(size * 0.22f, size * 0.66f),
                new Vector2(size * 0.16f, size * 0.24f),
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var pt = new Vector2(x + 0.5f, y + 0.5f);
                    bool inside = PointInPolygon(pt, poly);
                    float d = DistanceToPolygon(pt, poly);
                    float a = inside ? Mathf.Clamp01(d + 0.8f) : Mathf.Clamp01(0.8f - d);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static bool PointInPolygon(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if (((poly[i].y > p.y) != (poly[j].y > p.y)) &&
                    (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y + 1e-6f) + poly[i].x))
                    inside = !inside;
            }
            return inside;
        }

        static float DistanceToPolygon(Vector2 p, Vector2[] poly)
        {
            float best = float.PositiveInfinity;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                Vector2 a = poly[j], b = poly[i], ab = b - a;
                float n = Vector2.Dot(ab, ab);
                float t = n <= 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / n);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }
    }
}
