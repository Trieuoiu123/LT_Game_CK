using System;
using UnityEngine;
using EcoGuardian.Core;

namespace EcoGuardian
{
    /// <summary>
    /// Painted-forest Encyclopedia / Bestiary modal ("Sổ tay Đại Ngàn") documenting all
    /// 9 machine enemies/bosses and all 5 guardian towers with their Tier-3 evolution branches.
    /// Also exposes shared enemy display names/tags for spawn-portal Wave Previews.
    /// </summary>
    public sealed class GuardianBestiary
    {
        int tab; // 0 = Enemies, 1 = Towers
        int selectedIndex;

        static readonly string[] EnemyNames =
        {
            "Trinh Sát", "Máy Cưa Gỗ", "Drone Tốc Độ", "Xe Ủi Giáp",
            "Máy Gây Nhiễu", "Cơ Giới Hạng Nặng", "Bồn Độc Hóa Chất", "Xe Phóng Hỏa",
            "Titan Lumber-X"
        };

        static readonly string[] EnemyTags =
        {
            "Nhẹ", "Trung bình", "Nhanh", "Giáp 30%",
            "Gây nhiễu", "Mini-Boss", "Boss Màn 2", "Boss Màn 3",
            "Đại Boss"
        };

        static readonly string[] EnemyDescs =
        {
            "Robot trinh sát nhẹ, thường đi thành đàn đông ở các đợt đầu.",
            "Máy khai thác thân bền hơn, gây sát thương đáng kể nếu lọt qua tuyến.",
            "Bay nhanh qua khu rừng, dễ vượt khỏi tầm bắn nếu thiếu làm chậm.",
            "Bọc thép dày giảm 30% sát thương trực tiếp (không chặn độc và xuyên giáp).",
            "Phát sóng EMP làm giảm 30% tốc bắn các tháp tấn công trong bán kính 2.5 ô.",
            "Cơ giới chỉ huy bọc thép, kháng một nửa thời lượng làm chậm và trói chân.",
            "Trùm hóa chất với lượng máu lớn, đi kèm đội hình tháp tùng đông đảo.",
            "Trùm lửa mang theo mối đe dọa cháy rừng trên các ô đất chiến lược.",
            "Cỗ máy hủy diệt 3 giai đoạn: triệu hồi quân, tung Shockwave khóa tháp và Overdrive khi còn dưới 30% HP."
        };

        static readonly string[] EnemyCounters =
        {
            "Khắc chế: Cây Gai Cấp 2–3 (nhánh Gai Bắn Chùm).",
            "Khắc chế: Phối hợp Cây Gai + Nấm Băng ở khúc cua.",
            "Khắc chế: Nấm Băng làm chậm kết hợp Quả Nổ ở điểm giao nhau.",
            "Khắc chế: Cây Độc (bỏ qua giáp) hoặc Gai Xuyên Giáp (Nhánh A).",
            "Khắc chế: Tập trung dứt điểm sớm bằng Gai Xuyên Giáp hoặc kỹ năng Rễ Đại Ngàn.",
            "Khắc chế: Dồn sát thương độc + Gai Xuyên Giáp, dùng Rễ Đại Ngàn khi gần Cây Mẹ.",
            "Khắc chế: Hoa Sinh Khí nuôi kinh tế sớm + Quả Nổ / Cây Độc kéo máu.",
            "Khắc chế: Giữ Mưa Rừng (Q) để dập lửa ngay khi có cảnh báo bùng cháy.",
            "Khắc chế: Kích hoạt Sức Mạnh Cổ Thụ (E), trói chân ở pha 3 và rải đủ Cây Độc + Gai."
        };

        static readonly string[] EnemySprites =
        {
            "enemy_scout", "enemy_lumber", "enemy_drone", "enemy_bulldozer",
            "enemy_jammer", "enemy_heavy", "enemy_toxic", "enemy_fire", "enemy_titan"
        };

        static readonly string[] TowerSprites = { "thorn", "frost", "bloom", "bomb", "poison" };

        static readonly string[] TowerNames = { "Cây Gai", "Nấm Băng", "Hoa Sinh Khí", "Quả Nổ", "Cây Độc" };

        static readonly string[] TowerRoles =
        {
            "Tấn công chủ lực • Tầm xa, tốc bắn cao",
            "Khống chế • Làm chậm & đóng băng",
            "Kinh tế • Tạo Sinh Khí mỗi 10 giây",
            "Bẫy AoE • Đặt trên ô vàng sát đường",
            "Sát thương theo thời gian • Bỏ qua giáp"
        };

        public static string EnemyName(EnemyKind kind)
        {
            int i = (int)kind;
            return i >= 0 && i < EnemyNames.Length ? EnemyNames[i] : kind.ToString();
        }

        public static string EnemyShortTag(EnemyKind kind)
        {
            int i = (int)kind;
            return i >= 0 && i < EnemyTags.Length ? EnemyTags[i] : "";
        }

        public void Draw(
            GuardianVfx vfx,
            BattlefieldHud.Palette pal,
            BattlefieldHud.Styles st,
            BattlefieldHud.FillRectFn fill,
            BattlefieldHud.TextFn text,
            BattlefieldHud.ShadowTextFn shadowText,
            BattlefieldHud.DrawSpriteFn sprite,
            BattlefieldHud.DrawButtonFn btn,
            Action onClose)
        {
            fill(new Rect(0, 0, 1600, 1000), new Color(0.01f, 0.03f, 0.025f, 0.88f));
            var box = new Rect(220, 110, 1160, 780);
            vfx.DrawRoundedBox(box, new Color(0.055f, 0.135f, 0.115f, 0.98f), pal.gold, 2f);

            shadowText(new Rect(box.x + 36, box.y + 20, 680, 50), "SỔ TAY ĐẠI NGÀN", st.title, pal.gold);
            if (btn(new Rect(box.x + box.width - 156, box.y + 22, 120, 44), "Đóng", true, true))
            {
                onClose?.Invoke();
                return;
            }

            if (btn(new Rect(box.x + 36, box.y + 82, 260, 44), "Địch & Boss (9)", true, tab == 0))
            {
                tab = 0;
                selectedIndex = 0;
            }
            if (btn(new Rect(box.x + 310, box.y + 82, 280, 44), "Tháp & Tiến hóa (5)", true, tab == 1))
            {
                tab = 1;
                selectedIndex = 0;
            }

            fill(new Rect(box.x + 36, box.y + 138, box.width - 72, 1.5f), new Color(0.28f, 0.44f, 0.36f, 0.7f));

            var listRect = new Rect(box.x + 36, box.y + 154, 340, 594);
            var detailRect = new Rect(box.x + 398, box.y + 154, 726, 594);
            vfx.DrawRoundedBox(listRect, new Color(0.04f, 0.10f, 0.085f, 0.92f), pal.panelBorder, 1.2f);
            vfx.DrawRoundedBox(detailRect, new Color(0.07f, 0.16f, 0.135f, 0.95f), pal.panelBorder, 1.5f);

            if (tab == 0) DrawEnemyTab(listRect, detailRect, vfx, pal, st, fill, text, sprite, btn);
            else DrawTowerTab(listRect, detailRect, vfx, pal, st, fill, text, sprite, btn);
        }

        void DrawEnemyTab(
            Rect listRect, Rect detailRect,
            GuardianVfx vfx, BattlefieldHud.Palette pal, BattlefieldHud.Styles st,
            BattlefieldHud.FillRectFn fill, BattlefieldHud.TextFn text,
            BattlefieldHud.DrawSpriteFn sprite, BattlefieldHud.DrawButtonFn btn)
        {
            for (int i = 0; i < EnemyNames.Length; i++)
            {
                float y = listRect.y + 14 + i * 62;
                if (btn(new Rect(listRect.x + 12, y, listRect.width - 24, 52), EnemyNames[i] + "  •  " + EnemyTags[i], true, selectedIndex == i))
                    selectedIndex = i;
            }

            int idx = Mathf.Clamp(selectedIndex, 0, EnemyNames.Length - 1);
            var spec = Rules.Enemies[idx];
            bool isBoss = idx >= (int)EnemyKind.Heavy;

            vfx.DrawRoundedBox(new Rect(detailRect.x + 28, detailRect.y + 28, 176, 176), new Color(0.04f, 0.09f, 0.08f), isBoss ? pal.gold : pal.panelBorder, 1.6f);
            sprite(EnemySprites[idx], new Rect(detailRect.x + 42, detailRect.y + 42, 148, 148));

            text(new Rect(detailRect.x + 228, detailRect.y + 30, 470, 38), EnemyNames[idx], st.title, isBoss ? pal.gold : pal.ink);
            vfx.DrawRoundedBox(new Rect(detailRect.x + 228, detailRect.y + 78, 140, 26), new Color(0.14f, 0.24f, 0.20f), isBoss ? pal.gold : pal.mint, 1f);
            text(new Rect(detailRect.x + 228, detailRect.y + 78, 140, 26), EnemyTags[idx], st.badge, isBoss ? pal.gold : pal.mint);

            text(new Rect(detailRect.x + 228, detailRect.y + 118, 468, 86), EnemyDescs[idx], st.label, pal.ink);

            float sy = detailRect.y + 240;
            DrawStatBar(new Rect(detailRect.x + 30, sy, 316, 48), "Máu (HP)", spec.hp.ToString("0"), Mathf.Clamp01(Mathf.Log10(spec.hp + 1f) / 3.8f), pal.mint, vfx, pal, st, fill, text);
            DrawStatBar(new Rect(detailRect.x + 378, sy, 316, 48), "Tốc độ", spec.speed.ToString("0.00") + " ô/s", Mathf.Clamp01(spec.speed / 2.0f), new Color(0.55f, 0.88f, 1f), vfx, pal, st, fill, text);
            DrawStatBar(new Rect(detailRect.x + 30, sy + 64, 316, 48), "Giáp giảm ST", Mathf.RoundToInt(spec.armor * 100f) + "%", Mathf.Clamp01(spec.armor / 0.5f), pal.gold, vfx, pal, st, fill, text);
            DrawStatBar(new Rect(detailRect.x + 378, sy + 64, 316, 48), "ST lên Cây Mẹ", spec.damage + " HP", Mathf.Clamp01(spec.damage / 100f), new Color(0.95f, 0.45f, 0.36f), vfx, pal, st, fill, text);
            DrawStatBar(new Rect(detailRect.x + 30, sy + 128, 316, 48), "Thưởng tiêu diệt", "+" + spec.reward + " Sinh Khí", Mathf.Clamp01(spec.reward / 200f), pal.gold, vfx, pal, st, fill, text);
            DrawStatBar(new Rect(detailRect.x + 378, sy + 128, 316, 48), "Kháng khống chế", isBoss ? "50% (Boss)" : "Không", isBoss ? 0.5f : 0f, new Color(0.76f, 0.58f, 0.96f), vfx, pal, st, fill, text);

            var tipBox = new Rect(detailRect.x + 30, detailRect.y + 458, detailRect.width - 60, 102);
            vfx.DrawRoundedBox(tipBox, new Color(0.05f, 0.14f, 0.11f), pal.mint, 1.4f);
            text(new Rect(tipBox.x + 18, tipBox.y + 12, tipBox.width - 36, 24), "MẸO CHIẾN THUẬT", st.smallBold, pal.mint);
            text(new Rect(tipBox.x + 18, tipBox.y + 40, tipBox.width - 36, 52), EnemyCounters[idx], st.label, pal.ink);
        }

        void DrawTowerTab(
            Rect listRect, Rect detailRect,
            GuardianVfx vfx, BattlefieldHud.Palette pal, BattlefieldHud.Styles st,
            BattlefieldHud.FillRectFn fill, BattlefieldHud.TextFn text,
            BattlefieldHud.DrawSpriteFn sprite, BattlefieldHud.DrawButtonFn btn)
        {
            for (int i = 0; i < TowerNames.Length; i++)
            {
                float y = listRect.y + 14 + i * 74;
                string unlock = i == 0 || i == 3 ? "Màn 1" : i == 1 ? "Màn 2" : "Màn 3";
                if (btn(new Rect(listRect.x + 12, y, listRect.width - 24, 62), TowerNames[i] + "  •  " + Rules.Build[i] + " SK (" + unlock + ")", true, selectedIndex == i))
                    selectedIndex = i;
            }

            int idx = Mathf.Clamp(selectedIndex, 0, TowerNames.Length - 1);
            vfx.DrawRoundedBox(new Rect(detailRect.x + 28, detailRect.y + 28, 176, 176), new Color(0.04f, 0.09f, 0.08f), pal.mint, 1.6f);
            sprite(TowerSprites[idx], new Rect(detailRect.x + 42, detailRect.y + 38, 148, 152));

            text(new Rect(detailRect.x + 228, detailRect.y + 30, 470, 38), TowerNames[idx], st.title, pal.mint);
            text(new Rect(detailRect.x + 228, detailRect.y + 78, 468, 32), TowerRoles[idx], st.subtitle, pal.gold);
            text(new Rect(detailRect.x + 228, detailRect.y + 122, 468, 76),
                "Chi phí xây: " + Rules.Build[idx] + " Sinh Khí\n" +
                "Nâng Cấp 2: " + Rules.Upgrade[idx, 0] + " SK  •  Tiến hóa Cấp 3: " + Rules.Upgrade[idx, 1] + " SK\n" +
                "Hoàn tiền khi bán: 60% tổng Sinh Khí đã đầu tư.",
                st.small, pal.ink);

            text(new Rect(detailRect.x + 30, detailRect.y + 238, 660, 28), "HAI NHÁNH TIẾN HÓA CẤP 3 (CHỌN 1 TRONG 2)", st.subtitle, pal.gold);

            var cardA = new Rect(detailRect.x + 30, detailRect.y + 276, 322, 184);
            var cardB = new Rect(detailRect.x + 374, detailRect.y + 276, 322, 184);
            DrawBranchCard(cardA, "NHÁNH A", Rules.BranchName[idx, 0], Rules.BranchDesc[idx, 0], Rules.Upgrade[idx, 1], pal.gold, vfx, pal, st, text);
            DrawBranchCard(cardB, "NHÁNH B", Rules.BranchName[idx, 1], Rules.BranchDesc[idx, 1], Rules.Upgrade[idx, 1], new Color(0.52f, 0.90f, 1f), vfx, pal, st, text);

            var adaptBox = new Rect(detailRect.x + 30, detailRect.y + 476, detailRect.width - 60, 92);
            vfx.DrawRoundedBox(adaptBox, new Color(0.045f, 0.14f, 0.125f, 0.96f), new Color(0.46f, 0.96f, 0.84f), 1.4f);
            text(new Rect(adaptBox.x + 16, adaptBox.y + 10, adaptBox.width - 32, 22), "THỰC VẬT THÍCH NGHI (TỰ TIẾN HÓA 3 BẬC: 12 / 30 / 60 XP)", st.smallBold, new Color(0.46f, 0.96f, 0.84f));
            text(new Rect(adaptBox.x + 16, adaptBox.y + 34, adaptBox.width - 32, 48),
                "Mỗi tháp tự học và chuyển hướng theo địch gặp nhiều nhất:\nPhá Giáp (Xe Ủi) • Phản Xạ (Scout/Drone) • Kháng Nhiễu (Jammer) • Diệt Boss (Titan) • Cộng Sinh (Hoa Sinh Khí).",
                st.small, pal.ink);
        }

        void DrawBranchCard(
            Rect r, string badgeLabel, string name, string desc, int cost, Color accent,
            GuardianVfx vfx, BattlefieldHud.Palette pal, BattlefieldHud.Styles st, BattlefieldHud.TextFn text)
        {
            vfx.DrawRoundedBox(r, new Color(0.05f, 0.12f, 0.105f, 0.96f), accent, 1.8f);
            vfx.DrawRoundedBox(new Rect(r.x + 16, r.y + 14, 92, 22), new Color(0.10f, 0.18f, 0.15f), accent, 1f);
            text(new Rect(r.x + 16, r.y + 14, 92, 22), badgeLabel, st.badge, accent);
            text(new Rect(r.x + 16, r.y + 44, r.width - 32, 32), name, st.label, accent);
            text(new Rect(r.x + 16, r.y + 82, r.width - 32, 60), desc, st.small, pal.ink);
            text(new Rect(r.x + 16, r.y + r.height - 34, r.width - 32, 22), "Chi phí: " + cost + " Sinh Khí", st.smallBold, pal.gold);
        }

        void DrawStatBar(
            Rect r, string labelText, string valueText, float pct, Color barColor,
            GuardianVfx vfx, BattlefieldHud.Palette pal, BattlefieldHud.Styles st,
            BattlefieldHud.FillRectFn fill, BattlefieldHud.TextFn text)
        {
            text(new Rect(r.x, r.y, r.width * 0.58f, 22), labelText, st.small, pal.muted);
            text(new Rect(r.x + r.width * 0.52f, r.y, r.width * 0.48f, 22), valueText, st.smallBold, pal.ink);
            vfx.DrawRoundedBox(new Rect(r.x, r.y + 26, r.width, 14), new Color(0.03f, 0.07f, 0.06f), pal.panelBorder, 1f);
            float fw = Mathf.Max(0f, (r.width - 4f) * Mathf.Clamp01(pct));
            if (fw > 0f) fill(new Rect(r.x + 2f, r.y + 28f, fw, 10f), barColor);
        }
    }
}
