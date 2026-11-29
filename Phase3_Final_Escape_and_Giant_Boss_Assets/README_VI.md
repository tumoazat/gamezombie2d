# Phase 3 – Final Escape & Giant Boss

## Nội dung
Bộ concept atlas cho Stage 3 của MVP gốc, theo phong cách Dark Anime Pixel Survival, góc nhìn top-down.

- `Phase3_Full_Atlas.png`: atlas tổng.
- `01_Giant_Boss.png`: Giant Boss, các pose concept và hình ảnh weak point.
- `02_Boss_Attacks_and_Telegraphs.png`: cảnh báo vùng tròn, cone, lane, impact và hazard.
- `03_Government_Cleanup_Force.png`: lính Cleanup Force và các pose chiến đấu concept.
- `04_Final_Escape_Environment.png`: đường, nền bê tông, tường, hàng rào, barricade và exit gate.
- `05_Props_and_Lighting.png`: xe bỏ lại, thùng, thiết bị, đèn pha và cảnh báo.
- `06_Combat_VFX.png`: impact, bụi, hit effects, muzzle/projectile effects, smoke và explosion.
- `07_HUD_and_Objectives.png`: boss health bar, phase/weak-point cues, warning và exit/objective UI.

## Lưu ý quan trọng
Đây là **concept atlas**, không phải bộ sprite production-ready. Các PNG nhóm là crop tham khảo theo dải hình ảnh của atlas, chưa phải sprite extraction từng phần tử.

Ảnh hiện tại có nền tối và không có alpha trong suốt thực. Không được xem nền tối là transparency. Trước khi import vào Unity cần:
1. Tách từng sprite riêng và làm sạch alpha thật.
2. Chuẩn hóa frame grid, kích thước, pivot và hướng nhìn.
3. Xác nhận PPU theo cấu hình dự án và kiểm tra ở gameplay camera zoom.
4. Dùng Point Filtering; không bật mipmaps ngoài chủ đích.
5. Test texture bleeding, khoảng cách frame và silhouette.
6. Tạo Sprite Atlas/Animation Clips sau khi đã xác định frame layout.

Tham chiếu ADR-0006 cho pixel rendering/readability và ADR-0008 cho hit resolution. Weak point là tín hiệu trực quan; damage, HP, immunity và hit-zone logic thuộc gameplay systems, không hard-code vào sprite.

## Ranh giới thiết kế
GDD xác định Stage 3 là Final Escape and Giant Boss, với boss telegraphs, weak points, health phases, defeat rules và áp lực từ Government Cleanup Force. MVP chỉ cần lính đơn giản hoặc scripted encounters.

Tên boss, giải phẫu cụ thể, số phase, bộ chiêu, địa điểm chính xác, loại phương tiện/cơ chế extraction và phần thưởng riêng chưa được chốt. Hình ảnh trong atlas là đề xuất concept, không tự động trở thành gameplay canon.
