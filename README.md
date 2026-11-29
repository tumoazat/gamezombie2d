# ☣️ OUTPOST: EXTINCTION (Game Zombie 2D)

> **Dark Anime Pixel Art — Tactical Survival Roguelite (Top-Down Shooter)**  
> Trải nghiệm sinh tồn chiến thuật nghẹt thở với kho vũ khí nâng cấp, thanh thể lực Stamina, cơ chế đẩy quái cận chiến và Boss khổng lồ 5 tuyệt chiêu.

---

## 🌐 1. Chơi Trực Tiếp Trên Web (Chơi Ngay Không Cần Cài Đặt)

Game đã được tối ưu hóa hoàn chỉnh chạy mượt mà **60 FPS** trực tiếp trên trình duyệt máy tính:

👉 **Link chơi trực tiếp:** [https://gamezombie2d.vercel.app](https://gamezombie2d.vercel.app)

*(Hỗ trợ tốt nhất trên Chrome, Edge, Firefox, Brave, Safari trên máy tính PC / Laptop).*

---

## 📸 2. Hình Ảnh Trải Nghiệm Thực Tế (Screenshots)

| Giao Diện Màn Hình Chờ Sẵn Sàng (Start Menu) | Giao Diện Chiến Đấu Sinh Tồn & HUD Chiến Thuật |
| :---: | :---: |
| ![Start Menu](docs/images/start_menu_ready.jpg) | ![In-game Combat](docs/images/in_game_combat.jpg) |
| *Hình 1: Màn hình khởi đầu sau khi nạp đủ 14/14 tài nguyên (100%), hiển thị nhân vật nữ Anime và Boss The Bio-Titan kèm nút bắt đầu chiến dịch.* | *Hình 2: Trận địa sinh tồn thực tế với thanh máu (HP: 140), thanh thể lực Stamina (100/100), tài nguyên chế tạo đạn [C], kho súng và góc nhìn Top-Down 2D.* |

---

## 🎮 3. Tổng Quan Trò Chơi (Game Overview)

- **Thể loại:** 2D Top-Down Shooter, Roguelite Sinh Tồn, Quản Lý Tài Nguyên Chiến Thuật.
- **Phong cách đồ họa:** Dark Anime Pixel Art (Palette màu u tối hậu tận thế, ánh sáng đổ bóng động, hiệu ứng chấn động màn hình và máu me chân thực).
- **Trải nghiệm cốt lõi:** Sinh tồn áp lực cao — đạn dược cực kỳ khan hiếm, quái vật đông đúc và hung hãn, nhân vật có giới hạn thể lực (Stamina) và đòn đẩy văng cận chiến sinh tử khi bị áp sát.

---

## 🕹️ 3. Hệ Thống Điều Khiển & Phím Tắt

| Phím / Thao Tác | Hành Động | Tác Dụng Chiến Thuật |
| :--- | :--- | :--- |
| `W`, `A`, `S`, `D` | Di chuyển nhân vật | Tốc độ cơ bản 3.2 m/s. Khi ngắm bắn giảm còn 72% để tăng độ chính xác. |
| `Chuột (Mouse)` | Ngắm bắn hồng tâm | Điều hướng góc nhìn và đường đạn 360 độ. |
| `Chuột Trái (LMB)` | Bắn súng | Xả đạn theo chế độ bắn của súng, tiêu hao thể lực theo độ giật. |
| `Space` | Lăn né (Dodge Roll) | **Bất tử (I-Frames 0.35s)**, tốn **35 Stamina**. Cực kỳ quan trọng để né Boss giậm đè hoặc húc! |
| `Q` | **Đẩy Văng Cận Chiến** | **Khi bị quái áp sát:** Tung đòn cận chiến **đẩy lùi cực mạnh (92px) và làm choáng 0.45s** bầy quái phía trước! |
| `R` | Nạp đạn (Reload) | Nạp lại băng đạn của vũ khí đang cầm. |
| `1`, `2`, `3` | Đổi vũ khí | `[1]` Súng lục M1911, `[2]` Shotgun tầm gần, `[3]` Tiểu liên Vector SMG. |
| `C` | **Chế tạo đạn dã chiến** | **Giới hạn 3 lần mỗi màn**. Dùng Phế liệu (Scrap) & Thuốc súng nhặt từ quái/thùng. |
| `H` | Dùng Medkit | Bơm máu khẩn cấp khi cạn HP (máu tối đa 100 HP). |
| `E` | Tương tác | Nâng cấp súng tại Bàn Chế Tạo (Workbench) hoặc mở Cổng Thoát Hiểm (Exit Gate). |
| `M` | Bật / Tắt Âm Thanh | Chuyển đổi nhanh Mute / Unmute toàn bộ âm thanh và nhạc nền ngầm. |

---

## ⚔️ 4. Cơ Chế Lối Chơi Chiến Thuật Nổi Bật

### 4.1. Thể Lực (Stamina) & Phòng Thủ Cận Chiến [Q]
- **Máu sinh tồn:** Cố định ở mức **`100 HP`**. Chỉ vài cú cào của quái hoặc một đòn dậm của Boss là người chơi có thể ngã xuống.
- **Thanh Stamina (100 điểm):**
  - **Lăn né (Space):** Tiêu tốn **35 Stamina**. Khi kiệt sức sẽ không thể lăn né và tốc độ chạy bị giảm **20%**.
  - **Đẩy lùi cận chiến (Q):** Tiêu tốn **20 Stamina**. Giải cứu người chơi trong gang tấc khi bị bầy zombie bao vây dồn vào góc tường.
  - **Hồi phục:** Tự động hồi phục nhanh sau 0.45s ngừng tiêu tốn.

### 4.2. Kinh Tế Đạn Dược & Chế Tạo Giới Hạn
- Đạn dược không tự nạp đầy giữa các màn. Người chơi phải tự lục lọi phế liệu và thuốc súng rơi ra từ xác quái và hòm tiếp tế.
- **Giới hạn chế tạo đạn:** Mỗi màn chỉ được phép craft nhanh tối đa **3 lần** (`CRAFT: x/3`), buộc người chơi phải tiết kiệm đạn súng lục, dùng Shotgun dọn cụm quái đông và dụ quái lại gần các thùng phuy đỏ để kích nổ.

### 4.3. Cổng Sẵn Sàng (Ready-Gate) Giữa Các Màn
- Sau khi chọn Thẻ Đột Biến nâng cấp giữa các màn, **toàn bộ nhân vật và bầy quái vật đều tạm thời đóng băng đứng im**, banner thông báo chỉ xuất hiện ngắn gọn và mờ đi nhanh chóng để không che khuất màn hình.
- Người chơi có thời gian quan sát thế trận, định vị kẻ địch và chủ động bấm phím hoặc click chuột để bắt đầu cuộc chiến khi đã sẵn sàng!

### 4.4. Hệ Thống Âm Thanh Đa Tầng & Không Gian (2D Spatial Audio)
- **Tổng hợp âm thanh thủ tục (Procedural Web Audio):** Tải trang tức thì 0 giây, không tốn băng thông tải file MP3 nặng.
- **Tiếng súng phân tầng chân thực:**
  - Súng lục: Crack đanh gọn + sweep nén đạn.
  - Shotgun: Dải trầm Sub-bass rung màng loa + quầng nổ rộng + tiếng lên đạn cơ khí giòn giã.
  - Vector SMG: Nhịp đạn xả tốc độ cao dồn dập.
- **Âm thanh định vị không gian 2D (Stereo Panning):** Tiếng zombie gầm gừ, tiếng khạc axit hay tiếng nổ tự động căn chỉnh tai nghe (trái / phải) theo tọa độ quái vật trên màn hình, giúp người chơi phán đoán hướng hiểm họa.
- **Nhạc nền Dark Ambient Drone & Heartbeat Pulse:** Sóng âm ma mị kết hợp nhịp đập tim căng thẳng, có thể bật/tắt tức thì bằng phím `[M]`.

---

## 🗺️ 5. Chiến Dịch 3 Tầng × 3 Màn & Thẻ Biến Dị Nâng Cấp

Chiến dịch gồm **9 màn chơi (1-1 đến 3-3)** leo thang độ khó qua 3 phân khu căn cứ quân sự:

```
[TẦNG 1: Vành Đai Ngoại Vi]  --->  [TẦNG 2: Khu Cách Ly Bị Vỡ]  --->  [TẦNG 3: Lõi Sinh Học Bio-Titan]
      (1-1, 1-2, 1-3)                     (2-1, 2-2, 2-3)                          (3-1, 3-2, 3-3: Trùm Cuối)
```

### Hệ thống Thẻ Biến Dị Nâng Cấp (Buff & Debuff):
Sau mỗi màn chơi, bạn được chọn 1 trong 3 thẻ biến dị với lợi thế mạnh mẽ kèm theo đánh đổi:
1. **Huyết Thanh Cuồng Nộ:** Tăng mạnh sát thương vũ khí nhưng giảm máu tối đa và tốn thêm thể lực khi bắn.
2. **Giáp Titan Gia Cường:** Tăng thêm máu và kháng sát thương, đổi lại chạy chậm hơn đôi chút.
3. **Kỹ Sư Quân Nhu:** Tăng thêm lượt chế tạo đạn mỗi màn và tăng lượng đạn chế tạo, đổi lại tốn thêm thể lực khi xả súng.
4. **Ký Sinh Hút Máu:** Hồi máu và thể lực mỗi khi hạ quái, đổi lại máu của quái vật màn sau sẽ trâu hơn.
5. **Đạn Siêu Thanh Xuyên Phá:** Bắn xuyên qua nhiều mục tiêu và đẩy lùi mạnh, đổi lại thời gian nạp đạn lâu hơn.

---

## 👹 6. Hệ Thống Quái Vật & Boss Khổng Lồ Bio-Titan

- **Shambler:** Xác sống lê bước, số lượng đông đảo.
- **Runner:** Zombie đột biến tốc độ cao, lao bổ tới mục tiêu.
- **Tank:** Thể xác sống khổng lồ, máu dày, đòn đánh gây chấn động.
- **Acid Spitter:** Bắn cầu độc tầm xa tạo bãi axit sát thương theo thời gian.
- **Armored Juggernaut:** Zombie bọc giáp chống bạo động, giảm 65% sát thương mặt trước.
- **Cleanup Soldier:** Lính đặc nhiệm chính phủ phản trắc trang bị súng trường tự động xả đạn tầm trung.
- **THE BIO-TITAN (TRÙM CUỐI TẦNG 3-3):** Thể biến dị tối thượng với **5 bộ chiêu thức có vùng cảnh báo (Telegraph)**:
  1. `Leap Slam (Bật Nhảy Đè Bẹp)`: Khóa vị trí người chơi bằng vòng tròn đỏ dưới chân, nhảy vọt lên không trung và giậm nổ kinh hoàng tại điểm đáp. Bắt buộc phải bấm Space lăn né đúng thời điểm!
  2. `Bulldozer Charge (Húc Ủi Tốc Độ)`: Kẻ đường băng cảnh báo đỏ và lao thẳng xuyên qua bản đồ.
  3. `Toxic Mortar (Mưa Cầu Axit)`: Phun mưa bọc độc rải thảm các bãi axit nhớp nháp.
  4. `Seismic Slam (Chấn Động Tỏa Đạn)`: Giậm đất tạo sóng xung kích và bắn ra vòng đạn gai độc 360 độ.
  5. `Arm Sweep (Quét Tay Càn Quét)`: Vung cánh tay biến dị quét góc rộng 180 độ phía trước gây hất văng người chơi.

---

## 🛠️ 7. Hướng Dẫn Mở & Chạy Dự Án trong Unity Editor

Dành cho nhà phát triển muốn can thiệp trực tiếp vào mã nguồn C# và Unity Editor:

1. Khởi động **Unity Hub**, chọn **Add project from disk** và trỏ đến thư mục `gamezombie2d`.
2. Khuyến nghị sử dụng **Unity 6 (6000.5.1f1)** hoặc phiên bản Unity 6 bất kỳ.
3. Khi mở xong dự án, trên thanh menu trên cùng của Unity, click chọn:  
   👉 **`Tools -> Build Combat Prototype Scene`**
4. Scene chiến đấu hoàn chỉnh với đầy đủ ánh sáng URP 2D, Camera Follow, Canvas HUD và Boss Prefabs sẽ được thiết lập tự động.
5. Nhấn nút **Play** trên thanh công cụ Unity để chạy game trực tiếp!

---
*Game được thiết kế và xây dựng hoàn chỉnh cả phiên bản Unity Engine và Web HTML5 Canvas.*
