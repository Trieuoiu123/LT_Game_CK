# Các giới hạn hiện tại

Dự án đã được kiểm tra và chạy thử tự động trên **Unity 2022.3.62f1 LTS** (EditMode 33/33, PlayMode 4/4, `ProjectValidation.Validate`) cùng bộ kiểm thử lõi .NET và BrowserDemo. Tuy nhiên đây vẫn chưa phải bản release đóng gói `.exe` hoàn chỉnh đã qua chơi thử cân bằng của con người.

## Đã khắc phục trong đợt nâng cấp 18/12/2026

- **Sửa lỗi dữ liệu màn chơi Unity YAML (`Level01..05.asset`):** Trước đó các trường `trap`/`polluted` dùng `true`/`false` thay vì `1`/`0` khiến Unity deserialization đọc toàn bộ ô bẫy thành `false` và ô ô nhiễm ở Màn 2 bị tính thành ô xây được (`13` thay vì `10`). Đã sửa toàn bộ 5 file `.asset` và bổ sung assertion kiểm tra số ô bẫy trong `UnityImportTests`.
- **Sửa lỗi chính xác dấu phẩy động trên Unity Mono JIT (`Simulation.cs` / `Definitions.cs`):** Chuyển kiểm tra ngưỡng HP của Titan (`70%`, `30%`) và tính sao (`80%`, `50%`) sang so sánh nhân nguyên (`hp * 10f <= maxHp * 7f`), tránh sai số `0.7f` trên Mono khiến `Titan 70 percent transition` bị trượt ngưỡng.
- **Tự động khôi phục file lưu từ `.bak`:** `GuardianGame.LoadSaveFromDisk` (và `localStorage` phía `BrowserDemo`) tự động khôi phục từ bản `.bak` khi bản lưu chính bị hỏng JSON.
- **Đồng bộ mỹ thuật, animation và VFX:**
  - Thay toàn bộ sprite cây mẹ (`ancient.png`) và 9 loại địch/boss (`enemy_*.png`) từ hình học phẳng sang phong cách painted đồng bộ với `turrets-painted.png`; bổ sung `battlefield-painted.png` cho Unity, `props-painted.png` (8 vật thể môi trường) và `fx-spritesheet.png` (4×4 frame lửa, nổ, băng, độc).
  - Bổ sung bóng tiếp đất, vòng nâng cấp cấp 1–3, hoạt ảnh nhún/giật khi trồng/nâng/bắn, flash trúng đòn, lật hướng theo đường đi, hiệu ứng chết, chữ nổi sát thương/Sinh Khí, dòng suối Màn 2, đom đóm/lá bay và banner chuyển wave.
  - Khử cấp phát `GUIStyle` / `AudioClip` mỗi khung hình trong `GuardianGame.cs`; vẽ icon sao/băng/khiên bằng texture thủ tục thay cho ký tự Unicode dễ lỗi font.

## Đã bổ sung thêm trong đợt hoàn thiện đồ án (20–23/12/2026)

- **Hệ thống âm thanh CC0 hoàn chỉnh:** BGM 2 kênh A/B crossfade `1.2s` (`bgm_menu.ogg`, `bgm_battle.wav`, `bgm_boss.ogg`), ambience rừng/gió (`forest.wav`, `ambience_stream.ogg`), thanh chỉnh âm lượng lưu qua `PlayerPrefs`, cùng 13 SFX chiến đấu & giao diện (bắn theo từng loại tháp, va chạm, nổ bom, địch chết, UI click, nâng/bán, kỹ năng, cảnh báo boss, thắng/thua).
- **5 layout bản đồ khác nhau hoàn toàn** trong `Campaign.cs` & tái tạo đồng bộ `Level01..05.asset`.
- **Tốc độ trận `1x / 2x` (phím `F`)** & **Wave Preview** trực tiếp tại từng cổng spawn và sidebar.
- **Nhánh tiến hóa Cấp 3 (`PathA` / `PathB`)** cho cả 5 tháp, **thống kê sát thương / hạ gục / Sinh Khí** trên từng tháp, và **Sổ tay Đại Ngàn (Bestiary)**.
- **Độ khó Thường / Khó** (`+25%` HP địch, `-20` Sinh Khí khởi đầu, lưu huy hiệu `hardCleared`), **Chế độ Vô tận (Endless Mode)** tự sinh wave leo thang + Boss mỗi 5 wave (kèm nút tiếp tục từ thắng Chương 5 và lưu `bestEndlessWave`), và **mở sẵn cả 5 chương + Endless trên giao diện chọn màn** (vẫn giữ `SaveData.unlocked = 1` và kiểm tra khóa ở API `StartStage(int)` để giữ nguyên test cũ).
- **Thực Vật Thích Nghi (Adaptive Flora):** cơ chế sinh thái độc bản giúp từng tháp tự tích XP theo loại địch gặp nhiều nhất, lên 3 bậc (`12 / 30 / 60` XP) và tự đổi hướng linh hoạt giữa **Phá Giáp / Phản Xạ / Kháng Nhiễu / Diệt Boss / Cộng Sinh**; hiển thị tối giản bằng thanh tiến độ trong bảng chọn tháp + chữ nổi/vòng sáng khi thích nghi (giữ sạch bản đồ).

## Các phần còn lại cần hoàn thiện trước khi phát hành

- **Chơi thử và cân bằng đủ 5 màn trong Unity bởi người chơi thực tế:** Thời lượng mục tiêu 20–40 phút chưa đo thực tế. Bot chiến thuật đã thắng từng màn 1–5 trong mô phỏng lõi, nhưng chưa thay thế cảm nhận tay người chơi.
- **Dựng Tilemap / Prefab trong Editor (nếu chuyển sang pipeline scene kéo-thả):** Hiện bản đồ dựng bằng painted backdrop + đường đi/ô xây/vật thể render theo tọa độ `LevelData`; bố cục đường đi vẫn dùng trục chính dùng chung và mở rộng nhánh qua từng màn.
- **Cinematic mở/kết và âm thanh theo màn:** Hội thoại mở/kết và panel kết thúc đã có; cinematic lướt camera, máy chặt cây và cử chỉ nhân vật An chưa dựng thành timeline animation. Nhạc nền vẫn dùng chung một track `forest.wav`; chưa có nhạc riêng từng màn hoặc voice-over.
- **Browser E2E (Playwright) tại máy cục bộ & kiểm thử trang live:** `Tests/BrowserE2E/node_modules` chưa cài trên máy này (nên không chạy lại Playwright cục bộ trong lượt này; các bài test bridge .NET, unit JS và build Blazor WASM Release đều đã đạt).
- **Đóng gói và chạy thử Windows `.exe` trên máy sạch:** Chưa chạy `Eco Guardian → Build Windows Demo` để tạo và nghiệm thu file binary trên máy không cài Editor.

Xem [PLAN.vi.md](PLAN.vi.md) để biết thứ tự hoàn thiện và [TEST_PLAN.vi.md](TEST_PLAN.vi.md) để nghiệm thu trước khi tạo release.
