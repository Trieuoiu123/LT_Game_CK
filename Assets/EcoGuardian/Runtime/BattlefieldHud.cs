using System;
using UnityEngine;
using EcoGuardian.Core;

namespace EcoGuardian
{
    /// <summary>
    /// Encapsulates the painted-forest gameplay HUD, elapsed timer, Titan boss bar,
    /// bottom tower selection cards, and right-hand tactical sidebar.
    /// </summary>
    public sealed class BattlefieldHud
    {
        public struct Palette
        {
            public Color ink, muted, gold, mint, panelBg, panelBorder, cardBg;
        }

        public struct Styles
        {
            public GUIStyle label, subtitle, small, smallCenter, smallBold, title, badge;
        }

        public delegate bool DrawButtonFn(Rect r, string text, bool enabled = true, bool accent = false);
        public delegate void DrawSpriteFn(string name, Rect r, Color? tint = null);
        public delegate void FillRectFn(Rect r, Color c);
        public delegate void TextFn(Rect r, string s, GUIStyle style = null, Color? color = null);
        public delegate void ShadowTextFn(Rect r, string s, GUIStyle style, Color color);

        public void DrawTopHud(
            Simulation game,
            int gameSpeed,
            GuardianVfx vfx,
            Palette pal,
            Styles st,
            FillRectFn fill,
            TextFn text,
            ShadowTextFn shadowText,
            DrawButtonFn btn,
            Action onOpenBestiary,
            Action onToggleSpeed,
            Action onPause)
        {
            shadowText(new Rect(48, 18, 520, 44), "ECO GUARDIAN", st.title, pal.ink);
            string diffSuffix = game.Difficulty == Difficulty.Hard ? "  •  KHÓ" : "";
            string chapterLine = game.Endless
                ? "CHẾ ĐỘ VÔ TẬN  •  " + game.Level.title + diffSuffix
                : "CHƯƠNG " + game.Level.index.ToString("00") + "  •  " + game.Level.title + diffSuffix;
            text(new Rect(50, 68, 780, 28), chapterLine, st.subtitle, game.Difficulty == Difficulty.Hard ? new Color(1f, 0.56f, 0.42f) : pal.gold);
            if (btn(new Rect(1074, 26, 136, 48), "Sổ tay")) onOpenBestiary?.Invoke();
            if (btn(new Rect(1222, 26, 146, 48), "Tốc độ: " + gameSpeed + "x", true, gameSpeed > 1)) onToggleSpeed?.Invoke();
            if (btn(new Rect(1380, 26, 172, 48), "Tạm dừng  [Esc]")) onPause?.Invoke();

            // Top HUD bar with HP bar, Wave counter, Elapsed Timer pill, and Sinh Khí orb
            vfx.DrawRoundedBox(new Rect(48, 114, 1120, 54), pal.panelBg, pal.panelBorder, 1.5f);

            float hpPct = Mathf.Clamp01(game.Hp / Mathf.Max(1f, game.MaxHp));
            Color hpCol = hpPct >= 0.5f ? pal.mint : hpPct >= 0.25f ? pal.gold : new Color(0.92f, 0.36f, 0.30f);
            text(new Rect(66, 125, 92, 30), "CÂY MẸ", st.smallBold, hpCol);
            vfx.DrawRoundedBox(new Rect(146, 131, 152, 18), new Color(0.03f, 0.07f, 0.06f), new Color(0.22f, 0.34f, 0.28f), 1f);
            fill(new Rect(149, 134, 146 * hpPct, 12), hpCol);
            text(new Rect(308, 125, 110, 30), Mathf.CeilToInt(game.Hp) + " / " + game.MaxHp, st.smallBold, pal.ink);

            string waveText = game.Endless
                ? "VÔ TẬN WAVE " + game.Wave + "   •   CÒN " + game.Remaining + " ĐỊCH"
                : "WAVE " + game.Wave + " / 5   •   CÒN " + game.Remaining + " ĐỊCH";
            text(new Rect(434, 125, 310, 30), waveText, st.smallCenter, pal.ink);

            // Elapsed match timer pill moved up from bottom hint bar
            int mins = (int)(game.Elapsed / 60f);
            int secs = (int)(game.Elapsed % 60f);
            vfx.DrawRoundedBox(new Rect(768, 124, 126, 32), new Color(0.04f, 0.10f, 0.09f), new Color(0.32f, 0.48f, 0.40f), 1f);
            text(new Rect(768, 125, 126, 30), mins + "p " + secs.ToString("00") + "g", st.smallCenter, pal.mint);

            GUI.color = pal.gold;
            GUI.DrawTexture(new Rect(936, 129, 22, 22), vfx.EnergyOrb);
            GUI.color = Color.white;
            text(new Rect(964, 125, 188, 32), game.Energy + " Sinh Khí", st.label, pal.gold);
        }

        public void DrawTitanBossBar(Simulation game, GuardianVfx vfx, Palette pal, Styles st, FillRectFn fill, TextFn text)
        {
            foreach (var e in game.Enemies)
            {
                if (!e.removed && e.kind == EnemyKind.Titan)
                {
                    vfx.DrawRoundedBox(new Rect(520, 42, 560, 48), new Color(0.10f, 0.06f, 0.06f, 0.94f), e.phase == 3 ? new Color(0.96f, 0.35f, 0.25f) : pal.gold, 1.5f);
                    text(new Rect(520, 46, 560, 20), "TITAN LUMBER-X  •  GIAI ĐOẠN " + e.phase + (e.phase == 3 ? " (OVERDRIVE)" : ""), st.badge, e.phase == 3 ? new Color(1f, 0.55f, 0.45f) : pal.gold);
                    fill(new Rect(536, 68, 528, 12), new Color(0.16f, 0.12f, 0.12f));
                    fill(new Rect(536, 68, 528 * Mathf.Clamp01(e.hp / e.maxHp), 12), e.phase == 3 ? new Color(0.92f, 0.34f, 0.26f) : pal.gold);
                    fill(new Rect(536 + 528 * 0.70f, 66, 2, 16), new Color(1f, 1f, 1f, 0.65f));
                    fill(new Rect(536 + 528 * 0.30f, 66, 2, 16), new Color(1f, 1f, 1f, 0.65f));
                    break;
                }
            }
        }

        public void DrawTowerBar(
            Simulation game,
            string[] towerNames,
            string[] towerSprites,
            int choosing,
            Vector2 pointer,
            GuardianVfx vfx,
            Palette pal,
            Styles st,
            DrawSpriteFn drawSprite,
            TextFn text,
            DrawButtonFn btn,
            Action<int> onToggleTower)
        {
            for (int i = 0; i < 5; i++)
            {
                float x = 48 + i * 228;
                bool unlocked = Rules.TowerUnlocked((TowerKind)i, game.Level.index);
                bool affordable = unlocked && game.Energy >= Rules.Build[i];
                bool isSel = choosing == i;
                var cardR = new Rect(x, 826, 216, 120);
                bool hoverCard = unlocked && cardR.Contains(pointer);
                vfx.DrawRoundedBox(cardR,
                    isSel ? new Color(0.18f, 0.36f, 0.27f) : (hoverCard ? new Color(0.11f, 0.23f, 0.19f) : pal.cardBg),
                    isSel ? pal.gold : (unlocked ? (hoverCard ? pal.mint : pal.panelBorder) : new Color(0.16f, 0.22f, 0.19f)), 1.5f);

                vfx.DrawRoundedBox(new Rect(x + 6, 832, 20, 18), new Color(0.04f, 0.10f, 0.08f), pal.panelBorder, 1f);
                text(new Rect(x + 6, 832, 20, 18), (i + 1).ToString(), st.badge, unlocked ? pal.gold : pal.muted);

                drawSprite(towerSprites[i], new Rect(x + 12, 842, 62, 70), unlocked ? (affordable ? Color.white : new Color(0.68f, 0.68f, 0.68f)) : new Color(0.32f, 0.36f, 0.34f));
                text(new Rect(x + 80, 838, 130, 26), towerNames[i], st.smallBold, unlocked ? pal.ink : pal.muted);
                text(new Rect(x + 80, 864, 130, 22), unlocked ? Rules.Build[i] + " Sinh Khí" : "Mở màn " + (i == 1 ? 2 : 3), st.small, affordable ? pal.gold : (unlocked ? new Color(0.88f, 0.48f, 0.42f) : pal.muted));

                if (btn(new Rect(x + 8, 910, 200, 30), isSel ? "ĐANG CHỌN" : "TRỒNG", unlocked && game.State != Phase.Paused, isSel))
                    onToggleTower?.Invoke(i);
            }
        }

        public void DrawBottomHint(Styles st, TextFn text)
        {
            text(new Rect(48, 962, 1120, 26), "Ô xanh: tháp   •   Ô vàng: Quả Nổ   •   Phím 1–5 chọn tháp   •   Q/W/E kỹ năng   •   F tốc độ 1x/2x   •   Space bắt đầu   •   Esc hủy", st.small);
        }

        public void DrawSidebar(
            Simulation game,
            Tower selected,
            int skill,
            string[] towerNames,
            string[] skillNames,
            string nextWaveSummary,
            GuardianVfx vfx,
            Palette pal,
            Styles st,
            FillRectFn fill,
            TextFn text,
            DrawButtonFn btn,
            Action onStartWave,
            Action onRepair,
            Action<Tower> onCyclePriority,
            Action<Tower, TowerBranch> onUpgrade,
            Action<Tower> onSell,
            Action<int> onSkill)
        {
            const float x = 1200;
            vfx.DrawRoundedBox(new Rect(x, 114, 352, 832), pal.panelBg, pal.panelBorder, 1.5f);
            text(new Rect(x + 16, 126, 320, 32), game.State == Phase.Prepare ? "GIAI ĐOẠN CHUẨN BỊ" : "BẢO VỆ ĐẠI NGÀN", st.subtitle, pal.gold);
            fill(new Rect(x + 16, 162, 320, 1), new Color(0.28f, 0.44f, 0.36f, 0.65f));

            text(new Rect(x + 16, 172, 320, 74), game.Message, st.label);

            vfx.DrawRoundedBox(new Rect(x + 14, 254, 324, 102), new Color(0.08f, 0.19f, 0.16f, 0.92f), game.Tutorial < 4 ? pal.mint : new Color(0.24f, 0.38f, 0.32f), 1.5f);
            if (game.Tutorial < 4)
            {
                string stepText = game.Tutorial == 0 ? "BƯỚC 1/3 • Chọn Cây Gai rồi nhấp một ô xanh."
                                : game.Tutorial == 1 ? "BƯỚC 2/3 • Nhấn Bắt đầu wave 1 để thử nghiệm."
                                : "BƯỚC 3/3 • Nhấp tháp đã trồng rồi Nâng cấp.";
                text(new Rect(x + 26, 266, 300, 82), stepText, st.smallBold, pal.mint);
            }
            else
            {
                text(new Rect(x + 26, 266, 300, 82), game.Level.subtitle, st.small, pal.ink);
            }

            if (game.State == Phase.Prepare)
            {
                text(new Rect(x + 16, 362, 320, 22), "Đợt tiếp theo tự động sau: " + Mathf.CeilToInt(game.PrepareLeft) + " giây", st.small, pal.gold);
                if (!string.IsNullOrEmpty(nextWaveSummary))
                    text(new Rect(x + 16, 384, 320, 20), "Đợt tới: " + nextWaveSummary, st.badge, pal.mint);
                if (btn(new Rect(x + 14, 410, 324, 48), game.Wave == 0 ? "Bắt đầu wave 1" : "Bắt đầu sớm  +10", true, true))
                    onStartWave?.Invoke();
                if (btn(new Rect(x + 14, 466, 324, 38), "Sửa Cây Mẹ +15 HP  •  60", !game.Repaired && game.Hp < game.MaxHp && game.Energy >= 60))
                    onRepair?.Invoke();
            }
            else if (selected == null)
            {
                text(new Rect(x + 16, 376, 320, 60), "Nhấp vào một tháp trên bản đồ để nâng cấp, tiến hóa, đổi ưu tiên hoặc bán.", st.small);
            }

            if (selected != null)
            {
                var t = selected;
                string evoSuffix = t.level == 3 && t.branch != TowerBranch.None
                    ? " (" + Rules.BranchName[(int)t.kind, (int)t.branch - 1] + ")"
                    : "";
                Color borderCol = t.level == 3 && t.branch == TowerBranch.PathB ? new Color(0.52f, 0.90f, 1f) : pal.mint;
                vfx.DrawRoundedBox(new Rect(x + 14, 498, 324, 272), new Color(0.08f, 0.20f, 0.17f, 0.96f), borderCol, 1.5f);
                text(new Rect(x + 24, 505, 304, 24), towerNames[(int)t.kind] + " • Cấp " + t.level + evoSuffix, st.smallBold, borderCol);

                string stats = t.kind == TowerKind.Bloom
                    ? "Tạo " + game.BloomHarvestAmount(t) + " Sinh Khí / 10s" + (t.level == 3 && t.branch == TowerBranch.PathB ? " (+15% tốc bắn)" : "")
                    : "ST: " + game.DamageValue(t).ToString("0.#") + "  •  Tầm: " + game.Range(t).ToString("0.#") + "  •  " + game.Interval(t).ToString("0.0") + "s";
                text(new Rect(x + 24, 529, 304, 20), stats, st.small, pal.ink);

                string perf = t.kind == TowerKind.Bloom
                    ? "Đã tạo: +" + t.energyProduced + " Sinh Khí"
                    : "Tổng ST: " + Mathf.RoundToInt(t.totalDamage) + "   •   Hạ: " + t.kills;
                text(new Rect(x + 24, 549, 304, 18), perf, st.smallBold, pal.gold);

                // Minimalist Adaptive Flora status & XP progress bar inside selected tower panel
                float curXp = t.AdaptationProgress();
                float nextXp = t.NextAdaptationThreshold();
                float adaptPct = t.adaptationTier >= 3 ? 1f : Mathf.Clamp01(curXp / Mathf.Max(1f, nextXp));
                Color adaptCol = t.adaptationTier >= 3 ? pal.gold : new Color(0.46f, 0.96f, 0.84f);
                string adaptTitle = t.adaptationTier > 0
                    ? "Thích nghi: " + Rules.AdaptationName[(int)t.adaptation] + " " + Rules.AdaptationRoman(t.adaptationTier) + " (" + Rules.AdaptationBonusText(t.adaptation, t.adaptationTier) + ")"
                    : "Thích nghi: " + Rules.AdaptationBonusText(AdaptationKind.None, 0) + " (" + Mathf.FloorToInt(curXp) + "/" + Mathf.RoundToInt(nextXp) + ")";
                text(new Rect(x + 24, 569, 304, 16), adaptTitle, st.badge, adaptCol);
                fill(new Rect(x + 24, 587, 304, 6), new Color(0.03f, 0.08f, 0.07f));
                if (adaptPct > 0f) fill(new Rect(x + 24, 587, 304 * adaptPct, 6), adaptCol);

                if (btn(new Rect(x + 24, 598, 304, 30), "Ưu tiên: " + new[] { "Gần cây", "Gần nhất", "Máu cao" }[(int)t.priority], t.kind != TowerKind.Bloom && t.kind != TowerKind.Bomb))
                    onCyclePriority?.Invoke(t);

                if (t.level == 2)
                {
                    int upCost = Rules.Upgrade[(int)t.kind, 1];
                    bool canEvo = game.Energy >= upCost;
                    text(new Rect(x + 24, 632, 304, 18), "TIẾN HÓA CẤP 3  •  " + upCost + " SINH KHÍ", st.badge, pal.gold);
                    if (btn(new Rect(x + 24, 652, 148, 36), "A: " + Rules.BranchName[(int)t.kind, 0], canEvo, canEvo))
                        onUpgrade?.Invoke(t, TowerBranch.PathA);
                    if (btn(new Rect(x + 180, 652, 148, 36), "B: " + Rules.BranchName[(int)t.kind, 1], canEvo, false))
                        onUpgrade?.Invoke(t, TowerBranch.PathB);
                    text(new Rect(x + 24, 690, 148, 28), Rules.BranchDesc[(int)t.kind, 0], st.badge, pal.muted);
                    text(new Rect(x + 180, 690, 148, 28), Rules.BranchDesc[(int)t.kind, 1], st.badge, pal.muted);
                    if (btn(new Rect(x + 24, 724, 304, 34), "Bán +" + (int)(t.spent * 0.6f), game.Tutorial >= 4))
                        onSell?.Invoke(t);
                }
                else
                {
                    string upLabel = t.level == 3 ? "Đã tiến hóa tối đa" : "Nâng cấp • " + Rules.Upgrade[(int)t.kind, t.level - 1];
                    bool canUp = t.level < 3 && game.Energy >= Rules.Upgrade[(int)t.kind, Math.Min(1, t.level - 1)];
                    if (btn(new Rect(x + 24, 646, 182, 46), upLabel, canUp, canUp))
                        onUpgrade?.Invoke(t, TowerBranch.None);
                    if (btn(new Rect(x + 214, 646, 114, 46), "Bán +" + (int)(t.spent * 0.6f), game.Tutorial >= 4))
                        onSell?.Invoke(t);
                }
            }

            text(new Rect(x + 16, 774, 320, 24), "KỸ NĂNG CỦA AN", st.smallBold, pal.gold);
            string[] keys = { "Q", "W", "E" };
            for (int i = 0; i < 3; i++)
            {
                bool unlocked = Rules.SkillUnlocked((Skill)i, game.Level.index);
                float y = 804 + i * 44;
                var sr = new Rect(x + 14, y, 324, 38);
                bool readySkill = unlocked && game.State == Phase.Combat && game.Cooldowns[i] <= 0 && game.Energy >= Rules.SkillCost[i];
                string labelText = unlocked
                    ? "[" + keys[i] + "] " + skillNames[i] + "  •  " + Rules.SkillCost[i] + (game.Cooldowns[i] > 0 ? "  (" + Mathf.CeilToInt(game.Cooldowns[i]) + "s)" : "")
                    : skillNames[i] + "  •  Mở màn " + (3 + i);

                if (btn(sr, labelText, readySkill, skill == i))
                    onSkill?.Invoke(i);

                if (unlocked && game.Cooldowns[i] > 0)
                {
                    float frac = Mathf.Clamp01(game.Cooldowns[i] / Rules.SkillCooldown[i]);
                    fill(new Rect(sr.x + 2, sr.y + sr.height - 4, (sr.width - 4) * frac, 2.5f), pal.gold);
                }
            }
        }
    }
}
