# ☣️ OUTPOST: EXTINCTION (Game Zombie 2D)

> **Dark Anime Pixel Art - Tactical Survival Roguelite (Top-Down Shooter)**  
> Phát triển song song trên nền tảng **Unity 6 (URP 2D)** và phiên bản **HTML5 Canvas Web Edition (60 FPS mượt mà)**.

---

## 🎮 1. Tổng Quan Trò Chơi (Game Overview)

- **Thể loại:** 2D Top-Down Shooter, Survival Roguelite, Resource Management.
- **Phong cách đồ họa:** Dark Anime Pixel Art (độ phân giải sprite sắc nét, palette màu u tối, hiệu ứng máu me mờ ảo và ánh sáng volumetric phong cách hậu tận thế).
- **Góc nhìn:** Top-Down 2D cố định, chuột điều hướng hồng tâm (Crosshair Aiming) và bàn phím điều khiển di chuyển chiến thuật.
- **Trải nghiệm cốt lõi (Core Hook):** Nhịp độ sinh tồn căng thẳng cao độ — đạn dược cực kỳ khan hiếm, quái vật đông đúc có hành vi phối hợp, nhân vật có giới hạn thể lực (Stamina), yêu cầu người chơi tính toán từng viên đạn, lùa góc bắn và ra quyết định đánh đổi Buff/Debuff sinh tử giữa các màn.

---

## 🕹️ 2. Hệ Thống Điều Khiển (Controls)

| Phím / Thao Tác | Hành Động | Ghi Chú Chiến Thuật |
| :--- | :--- | :--- |
| `W`, `A`, `S`, `D` | Di chuyển nhân vật | Tốc độ chiến thuật (3.2 m/s). Di chuyển lùi/ngang khi ngắm bắn bị giảm còn 72%. |
| `Chuột (Mouse)` | Ngắm bắn & Xoay góc nhìn | Tâm ngắm động theo vị trí con trỏ chuột. |
| `Chuột trái (LMB)` | Bắn súng | Tiêu hao đạn trong băng và tiêu tốn một lượng nhỏ Stamina. |
| `Space` | Lăn né (Dodge Roll) | **I-Frames (Bất tử 0.35s)**. Tiêu tốn **35 Stamina**. Không thể lăn khi kiệt sức. |
| `R` | Nạp đạn (Reload) | Có thời gian chờ nạp theo từng loại vũ khí. |
| `1`, `2`, `3` | Đổi vũ khí | `[1]` Handgun M1911, `[2]` Shotgun M870, `[3]` Tiểu liên Vector SMG. |
| `C` | Chế tạo đạn nhanh | **Giới hạn 3 lần mỗi màn**. Tiêu hao Scrap & Thuốc súng nhặt được. |
| `Q` | Dùng Medkit | Bơm máu khẩn cấp khi thấp máu (tối đa 100 HP). |
| `E` | Tương tác | Lục lọi hòm tiếp tế, bàn chế tạo, mở cổng thoát hiểm. |

---

## ⚔️ 3. Cơ Chế Lối Chơi Cốt Lõi (Core Gameplay Loops)

### 3.1. Thể Lực (Stamina) & Sinh Tồn Chiến Thuật
- **Máu tối đa:** Cố định ở mức **`100 HP`** chuẩn mực sinh tồn. Chỉ 3–4 đòn cào của quái hoặc một cú giậm của Boss là có thể kết liễu nhân vật.
- **Hệ thống Stamina (100 Điểm):**
  - **Lăn né (Dodge):** Tốn **35 Stamina**.
  - **Bắn súng:** Tốn thể lực do độ giật và sự tập trung (`Pistol: 3.5`, `Shotgun: 11`, `SMG: 2.2`).
  - **Trạng thái Kiệt sức (Exhaustion):** Khi Stamina chạm đáy, nhân vật bị chậm đi **20%** tốc độ chạy và không thể thực hiện lăn né.
  - **Hồi phục:** Bắt đầu tự hồi phục sau **0.45s** ngừng thao tác tiêu tốn.

### 3.2. Kinh Tế Đạn Dược & Cơ Chế Craft Hạn Chế
- Quái vật và hòm gỗ sẽ rơi ra **Phế liệu kim loại (Scrap Metal)** và **Thuốc súng (Gunpowder)**.
- Người chơi có thể tự chế tạo đạn ngay trên chiến trường (`Phím C`), nhưng **bị giới hạn nghiêm ngặt tối đa 3 lần mỗi màn** (`CRAFT: x/3`).
- Đòi hỏi người chơi phải:
  - Tận dụng bẫy nổ (Thùng phuy đỏ).
  - Bắn xuyên nhiều mục tiêu bằng Shotgun.
  - Sử dụng Handgun để tỉa lẻ và giữ SMG cho các tình huống bị bao vây.

### 3.3. Vật Cản Cứng & Môi Trường Tương Tác
- Nhân vật và Zombie chịu ảnh hưởng của hệ thống vật lý **Solid Collider**. Không thể đi xuyên qua thùng gỗ, barricade bao cát, bàn chế tạo hay cửa sắt phong tỏa.
- **Thùng phuy thuốc súng:** Bắn trúng sẽ phát nổ sau tích tắc, gây sát thương diện rộng dọn dẹp bầy quái nhưng cũng có thể thổi bay người chơi nếu đứng quá gần.

---

## 🗺️ 4. Chiến Dịch 3 Tầng × 3 Màn & Thẻ Đổi Đời (Roguelite Draft)

Chiến dịch gồm **9 màn chơi** leo thang độ khó qua 3 phân khu căn cứ quân sự:

```
[Floor 1: Vành Đai Ngoại Vi] ---> [Floor 2: Khu Cách Ly Bị Vỡ] ---> [Floor 3: Lõi Phòng Thí Nghiệm Bio-Titan]
    (1-1, 1-2, 1-3)                       (2-1, 2-2, 2-3)                            (3-1, 3-2, 3-3: Boss)
```

### Hệ thống Thẻ Buff / Debuff giữa các màn:
Mỗi khi dọn sạch một màn và bước qua cổng thoát hiểm, người chơi được lựa chọn 1 trong 3 thẻ biến dị nâng cấp. Mỗi thẻ mang lại **lợi thế cực lớn kèm theo tác dụng phụ (Trade-off)**:

1. **Huyết Thanh Adrenaline (Adrenaline Overdrive):**  
   `+30% Tốc độ di chuyển` | *Đánh đổi: Nhận thêm +25% sát thương khi dính đòn.*
2. **Kỹ Sư Đạn Dược (Field Engineer):**  
   `+2 Lượt chế tạo đạn mỗi màn & +50% sản lượng đạn` | *Đánh đổi: Tốn thêm +20% thể lực khi xả súng.*
3. **Giáp Hợp Kim Gia Cường (Reinforced Kevlar):**  
   `+50 Máu tối đa & Kháng 20% sát thương` | *Đánh đổi: Giảm 15% tốc độ di chuyển cơ bản.*
4. **Xạ Thủ Bất Tử (Glass Cannon Hollow-Point):**  
   `+40% Sát thương súng & Đạn xuyên phá` | *Đánh đổi: Giảm 30 HP tối đa.*
5. **Tiêu Hao Sinh Học (Vampiric Leech):**  
   `Hồi 2 HP mỗi khi hạ gục 1 zombie` | *Đánh đổi: Stamina hồi chậm đi 25%.*

---

## 🧟 5. Hệ Thống Kẻ Địch & Boss Khổng Lồ

| Kẻ Địch | Đặc Điểm Nhận Diện | Hành Vi & Lối Khắc Chế |
| :--- | :--- | :--- |
| **Shambler** | Xác sống cơ bản | Di chuyển chậm, số lượng cực đông. Ưu tiên headshot bằng súng lục để tiết kiệm đạn. |
| **Runner** | Thể đột biến tốc độ | Lao tới chớp nhoáng khi phát hiện mục tiêu. Cần giữ khoảng cách hoặc bắn gãy chân. |
| **Tank Zombie** | Xác sống cơ bắp | Lượng máu dày, đòn đánh gây choáng. Cần bắn thả diều (kite) và dụ vào thùng nổ. |
| **Acid Spitter** | Zombie phun độc tầm xa | Bắn cầu axit tạo vùng ô nhiễm sát thương theo thời gian. Cần ưu tiên tiêu diệt trước. |
| **Armored Juggernaut** | Lính biến dị mặc giáp chống bạo động | Giáp trước mặt giảm 70% sát thương đạn. Bắt buộc phải lăn vòng ra sau lưng hoặc dùng Shotgun cự ly gần. |
| **Cleanup Soldier** | Đội đặc nhiệm dọn dẹp | Trang bị súng trường tự động, biết núp góc và bắn xả đạn tầm trung. |
| **BIO-TITAN (BOSS)** | Siêu quái vật khổng lồ (Khu Lõi 3-3) | Kích thước khổng lồ, sở hữu **5 bộ chiêu thức nguy hiểm**: |

### 5 Tuyệt Chiêu của Boss Bio-Titan:
1. **Ground Slam (Đập Đất Sấm Sét):** Vùng cảnh báo tròn đỏ dưới chân Boss -> Dộng 2 nắm đấm tạo sóng xung kích diện rộng.
2. **Arm Sweep (Quét Tay Hình Quạt):** Vùng cảnh báo nón đỏ phía trước -> Vung cánh tay biến dị quét sạch mục tiêu trong phạm vi 180 độ.
3. **Leap Slam (Bật Nhảy Đè Bẹp):** Khóa vị trí của người chơi bằng **vòng tròn mục tiêu đỏ dưới chân bạn**, Boss nhảy vọt lên không trung theo quỹ đạo parabol và giậm cực mạnh xuống vùng chỉ định. Bắt buộc người chơi phải căn đúng nhịp để lăn né (`Dodge Roll`) thoát khỏi tâm nổ!
4. **Bulldozer Charge (Húc Ủi Tốc Độ):** Kẻ một đường băng đỏ dài xuyên qua bản đồ -> Lao thẳng như xe ủi hất văng mọi vật cản.
5. **Toxic Mortar (Mưa Cầu Axit):** Bắn nhiều bọc mủ độc lên không trung, rải thảm các bãi axit nhớp nháp phong tỏa lối di chuyển của người chơi.

---

## 🚀 6. Hướng Dẫn Trải Nghiệm & Chạy Game

### Cách 1: Chơi Ngay Trên Web (HTML5 Canvas 60 FPS)
Game đã được tối ưu hóa toàn bộ sprite sheet, animations và logic sang phiên bản web độc lập:
- Mở file `web/index.html` trực tiếp bằng trình duyệt hiện đại (Chrome, Edge, Firefox, Brave) hoặc chạy qua bất kỳ static server nào:
```bash
cd web
python -m http.server 8088
# Mở trình duyệt truy cập: http://localhost:8088
```
- Khi đã deploy lên Vercel, game có thể chơi trực tiếp trên mọi thiết bị máy tính thông qua đường link Vercel Production.

### Cách 2: Mở và Chạy trong Unity Editor
- Khởi động **Unity Hub** và mở thư mục dự án `gamezombie2d` (phiên bản Unity `6000.5.1f1` hoặc Unity 6 bất kỳ).
- Trên thanh công cụ Unity, chọn:
  👉 **`Tools -> Build Combat Prototype Scene`**
- Scene hoàn chỉnh với đầy đủ ánh sáng URP 2D, HUD hiển thị thanh Stamina, hệ thống thẻ Buff/Debuff và Boss khổng lồ sẽ được tự động thiết lập.
- Bấm **Play** để bắt đầu chiến đấu!

---

## 📁 7. Cấu Trúc Dự Án (Architecture & Codebase)

```
gamezombie2d/
├── Assets/
│   ├── Scripts/
│   │   ├── Domain/              # Kiến trúc phân tầng thuần C# (Không phụ thuộc Unity API)
│   │   │   ├── AI/              # Logic FSM Zombie, Escalation Director, Boss Moveset, Campaign & Buff Catalog
│   │   │   ├── Combat/          # Tính toán sát thương, độ giật, đạn đạo, kho vũ khí
│   │   │   ├── Player/          # Động cơ di chuyển PlayerMotor, tính toán Stamina & Exhaustion
│   │   │   └── Inventory/       # Logic kho đồ, công thức đạn và giới hạn chế tạo
│   │   └── Presentation/        # Adapter liên kết với Unity GameObject & URP 2D
│   │       ├── PlayerPresenter.cs
│   │       ├── BossPresenter.cs
│   │       ├── TacticalBuffDraftPresenter.cs
│   │       └── HudPresenter.cs
│   ├── Prefabs/                 # Player, Zombie các loại, Boss Bio-Titan, Props, VFX
│   └── Tests/                   # 133 EditMode & PlayMode Unit/Integration Tests
├── web/                         # Phiên bản Web HTML5 độc lập (Không cần server build nặng)
│   ├── index.html               # Giao diện canvas chuẩn pixel, CRT scanline & start overlay
│   ├── game.js                  # Toàn bộ engine game 2D thuần JavaScript Canvas API
│   └── assets/                  # 14 bộ Spritesheets trích xuất nguyên bản từ Unity
├── vercel.json                  # Cấu hình tối ưu deploy Vercel
└── README.md                    # Tài liệu Game Design Document
```

---
*Game được thiết kế và phát triển với mục tiêu mang lại trải nghiệm bắn súng sinh tồn nghẹt thở, đòi hỏi kỹ năng xử lý tình huống và tư duy chiến thuật cao.*
