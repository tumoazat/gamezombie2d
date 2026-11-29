# Phase 1 — Combat Prototype Asset Pack

## Nội dung
- `Phase1_Full_Atlas.png`: atlas tổng hợp bản vẽ Phase 1.
- `01_Player_Survivor.png`: player survivor và các pose/animation gợi ý.
- `02_Zombie_Trio.png`: Slow, Fast và Tank zombie.
- `03_Weapons_and_Attachments.png`: vũ khí và phụ kiện.
- `04_Combat_VFX_and_Telegraphs.png`: muzzle flash, impact, blood, explosion và vùng cảnh báo.
- `05_Environment_Tiles_and_Props.png`: floor, wall, door, rubble, crate và props.
- `06_HUD_and_UI_Icons.png`: icon HUD, thanh máu, đạn, reload, dodge, interact và crosshair.

## Art direction
Dark anime pixel survival, top-down readability, nền tối và silhouette nhân vật/địch có độ tương phản cao.

## Lưu ý kỹ thuật quan trọng
Đây là **concept atlas được tạo bằng AI**, dùng để duyệt art direction và làm prototype thị giác.
Các vùng crop là ảnh phân nhóm tiện xem, **không phải sprite sheet production đã được chuẩn hóa từng frame**.

Trước khi đưa vào Unity:
1. Vẽ/sửa lại từng sprite thành frame độc lập theo grid nhất quán.
2. Xóa nền checkerboard bằng quy trình tách nền thủ công/alpha cleanup; hiện không nên giả định nền là alpha trong suốt.
3. Chuẩn hóa pivot, kích thước frame, hướng nhìn và thứ tự animation.
4. Chốt PPU theo ADR-0006: đề xuất ban đầu 16 PPU, kiểm tra mockup trước khi import hàng loạt.
5. Import gameplay sprites với Point filtering, không dùng compression/mipmap làm nhòe pixel.
6. Tạo Sprite Atlas/Animation Clips trong Unity sau khi đã slicing và kiểm tra từng frame.

## Gợi ý tích hợp
- Player: tách animation Idle/Move/Aim/Shoot/Dodge/Hurt/Death.
- Zombie: tách riêng Slow/Fast/Tank; không dùng chung timing animation.
- VFX: đặt sorting layer cao hơn actor nhưng giới hạn độ che phủ để không che telegraph.
- Environment: chỉ dùng tile crop làm tham chiếu; cần dựng lại tile grid chuẩn trước khi ghép map.

## Phạm vi
Bản này bao phủ các nhóm hình ảnh Phase 1 ở mức concept/prototype. Chưa bao gồm prefab Unity, animation controller, collision, gameplay scripts, âm thanh hoặc cấu hình import tự động.
