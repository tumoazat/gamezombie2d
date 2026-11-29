# Phase 2 — Escalation Zone Assets

## Nội dung
- `Phase2_Full_Atlas.png`: atlas đầy đủ.
- `01_Heavy_and_Fast_Zombies.png`: zombie giáp nặng và zombie tốc độ cao.
- `02_Toxic_Zombie_and_Attacks.png`: zombie phun dịch độc và hiệu ứng tấn công.
- `03_Weapons_and_Upgrades.png`: súng, phụ kiện và vật phẩm nâng cấp/loot.
- `04_Combat_VFX_and_Telegraphs.png`: hiệu ứng bắn/trúng đòn, vùng cảnh báo và dấu hiệu nguy hiểm.
- `05_Escalation_Zone_Environment.png`: sàn, tường, cửa phong tỏa, lưới, đồ đạc và props.
- `06_HUD_and_Warning_Icons.png`: icon HUD, khóa/mở khóa và cảnh báo.

## Lưu ý quan trọng
Đây là concept atlas được tạo bằng AI để định hướng mỹ thuật và dựng prototype, không phải spritesheet production đã chuẩn hóa.
Các ảnh crop chỉ chia nhóm theo vùng của atlas; chúng chưa tách từng sprite/frame, chưa chuẩn hóa kích thước frame, pivot, hướng nhìn hay animation.
Nền caro tối trong ảnh là nền hiển thị, không được đảm bảo là alpha transparency. Cần tách nền và làm sạch alpha thủ công trước khi import.
Trước khi sản xuất hàng loạt, hãy kiểm tra PPU theo ADR-0006, dùng Point filtering và tránh mipmaps ngoài ý muốn.
Bộ này không bao gồm Unity prefabs, animation clips/controllers, collider, gameplay scripts, âm thanh hoặc quy trình import tự động.

## Cơ sở thiết kế
Game Concept xác định Stage 2 là `Escalation Zone`: áp lực zombie mạnh hơn, kiểu tấn công nguy hiểm hơn, kinh tế tài nguyên chặt hơn, cùng phần thưởng nâng cấp giá trị cao và khám phá theo tuyến đường.
Spec chưa khóa một địa điểm cụ thể cho Stage 2; kiến trúc khu vực phong tỏa/cơ sở nội bộ trong atlas là diễn giải hình ảnh để tạo khác biệt và hỗ trợ gameplay.
