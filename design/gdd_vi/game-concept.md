# Ý Tưởng Trò Chơi: Dark Anime Pixel Zombie Survival

## Bản Sắc Cốt Lõi (Core Identity)

| Thuộc tính | Giá trị |
| --- | --- |
| **Tên dự án** | Dark Anime Pixel Zombie Survival |
| **Thể loại** | Bắn súng sinh tồn góc nhìn Top-Down đồ họa Pixel |
| **Ý tưởng then chốt (Elevator Pitch)** | Game bắn súng diệt zombie top-down phong cách pixel phát triển trên Unity, kết hợp cảm giác căng thẳng nghẹt thở kiểu Resident Evil và sự trực quan, sắc nét kiểu Guardian Tales. Người chơi điều khiển nhân vật chính vượt qua 2 khu vực thảm họa và màn trốn thoát cuối cùng đối đầu Boss khổng lồ; thu thập phế liệu, nâng cấp súng, chế tạo công cụ sinh tồn để sống sót trước đám xác sống và lực lượng quân sự dọn dẹp hiện trường đang tìm cách thủ tiêu mọi nhân chứng. |
| **Hành động cốt lõi (Core Verb)** | Chế tạo vũ khí và sinh tồn (Build and survive) |
| **Trải nghiệm giả tưởng (Core Fantasy)** | Bắt đầu là một người sống sót bị săn đuổi, dần phát triển sức mạnh để càn quét các khu vực nhiễm độc, tùy biến súng theo ý thích và tiêu diệt quái vật đột biến khổng lồ. |
| **Điểm khác biệt độc đáo (Unique Hook)** | Trải nghiệm kinh dị sinh tồn trong phong cách pixel anime đen tối dễ nhìn, nơi niềm vui lớn nhất đến từ việc tự do lắp ráp nâng cấp súng trong vòng lặp chiến đấu 3 màn chơi cô đọng. |
| **Mục tiêu cảm xúc chính (Primary Aesthetic)** | Thử thách (Challenge) |
| **Mục tiêu cảm xúc phụ (Secondary Aesthetic)** | Thể hiện cá tính (Expression qua cách build súng) |
| **Quy mô dự kiến (Scope)** | Nhỏ - Vừa (Vài tuần phát triển cho bản MVP hoàn chỉnh) |
| **Nền tảng mục tiêu** | Đa nền tảng (PC/Console/Mobile - ưu tiên PC trước) |
| **Engine** | Unity 6.5 (C#) |

---

## Tóm Tắt Sáng Tạo (Creative Brief)

Mục tiêu là tạo ra một tựa game sinh tồn zombie căng thẳng nhưng điều khiển mượt mà, dễ nhìn và dễ làm chủ. Cảm xúc người chơi xoay quanh việc tiêu diệt zombie, lùng sục nhặt linh kiện, độ súng và chế tạo các công cụ hữu ích thay vì chỉ trốn chạy tuyệt vọng.
- **Nguồn cảm hứng:**
  - *Resident Evil:* Áp lực tài nguyên, không khí căng thẳng và sự nguy hiểm của quái vật.
  - *Guardian Tales:* Tính trực quan sắc nét của đồ họa pixel và cảm giác điều khiển mượt mà.
  - *The Last of Us:* Áp lực kép từ cả quái vật lẫn lực lượng con người truy sát.
  - *Nobihaza:* Không khí kinh dị học đường/viện nghiên cứu cổ điển.

---

## Vòng Lặp Trò Chơi (Game Loops)

### Vòng lặp 30 giây (Micro Loop)
- Di chuyển mượt mà qua các góc hành lang nguy hiểm.
- Bắn, né tránh (dodge roll), căn khoảng cách với zombie.
- Nhặt đạn dược, phế liệu và linh kiện từ xác quái hoặc ngăn tủ.
- Đưa ra quyết định: xả đạn tiêu diệt hay né tránh để tiết kiệm tài nguyên.

### Vòng lặp 5 phút (Short Loop)
- Dọn sạch một cụm phòng hoặc hoàn thành một mục tiêu phụ.
- Tìm chìa khóa hoặc gạt cần mở khóa lối đi tắt (shortcut).
- Ghé bàn thợ (Workbench) để nâng cấp một nhánh súng.
- Điều chỉnh chiến thuật phù hợp với các loại quái vật mới xuất hiện.

### Vòng lặp Màn chơi & Phiên chơi (Session Loop)
- Bắt đầu màn chơi, thăm dò tuyến đường và thu thập tài nguyên.
- Hoàn thành mục tiêu lớn, đối mặt với cao trào chạm trán (Ambush / Boss).
- Chuyển tiếp sang màn kế tiếp với khẩu súng mạnh hơn và sự tự tin cao hơn.

---

## Bốn Trụ Cột Thiết Kế (4 Design Pillars)

1. **Độ Súng Là Niềm Vui Lớn Nhất (Gun Building Is The Fun):**
   - Sự tiến bộ của vũ khí phải nhìn thấy rõ và cảm nhận rõ qua từng phát bắn, âm thanh và hiệu ứng.
2. **Căng Thẳng Nhưng Không Tuyệt Vọng (Tension Without Helplessness):**
   - Game luôn duy trì độ khó và áp lực sinh tồn, nhưng người chơi luôn có lối thoát bằng kỹ năng né tránh, di chuyển hoặc phục hồi.
3. **Khám Phá Gọn Gàng, Phần Thưởng Xứng Đáng (Compact Exploration, Meaningful Rewards):**
   - Không làm thế giới mở loãng nội dung. Mỗi căn phòng mở khóa đều có ý nghĩa: đạn, linh kiện hiếm hoặc lối đi tắt an toàn.
4. **Kỷ Luật Phạm Vi Dự Án (First-Game Scope Discipline):**
   - Mọi tính năng đều phải phục vụ trực tiếp cho vòng lặp cốt lõi của bản MVP 3 màn chơi. Cắt giảm các hệ thống rườm rà trước khi làm phình to kiến trúc.

---

## Cấu Trúc 3 Màn Chơi (3-Stage Structure)

1. **Stage 1: Khu Vực Bùng Phát (Initial Outbreak Zone):**
   - Dạy cơ chế di chuyển, ngắm bắn, né tránh, nhặt đồ và nâng cấp cơ bản.
   - Kẻ địch: Zombie đi chậm và một vài con zombie chạy nhanh.
2. **Stage 2: Khu Vực Leo Thang (Escalation Zone):**
   - Gia tăng áp lực tài nguyên, zombie đông hơn và xuất hiện Zombie Chống Chịu (Tank).
   - Mở khóa nâng cấp súng sâu hơn (Shotgun, SMG).
3. **Stage 3: Trốn Thoát & Đại Chiến Boss (Final Escape & Giant Boss):**
   - Đỉnh điểm căng thẳng: Vừa né tránh hỏa lực súng trường của lính chính phủ, vừa đối đầu Boss Bio-Titan khổng lồ để lên trực thăng thoát hiểm.
