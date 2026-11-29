# Phase 4 — Post-Apocalyptic Military Outpost
## Gói concept art — Dark Anime Pixel Survival

### Nội dung
- `Phase4_Full_Atlas.png`: concept atlas tổng thể.
- `01_Mutated_Zombies.png`: vùng concept mutant zombie.
- `02_Military_Environment_Tiles.png`: vùng concept môi trường quân sự/bunker.
- `03_Military_Props_and_Vehicles.png`: vùng concept props và phương tiện.
- `04_Weapons_Gear_and_Loot.png`: vùng concept vũ khí, gear và loot.
- `05_Combat_VFX_and_Hazards.png`: vùng concept VFX và hazard.
- `06_HUD_and_Icons.png`: vùng concept HUD và icon.

### Giới hạn quan trọng
Đây là **concept atlas và các ảnh crop tham khảo**, chưa phải spritesheet production-ready.
Các crop được cắt theo vùng bố cục tổng thể, không bảo đảm mỗi sprite đã được tách riêng hoặc có padding đồng nhất.

- Nền tối trong ảnh là nền vẽ, **không phải alpha transparency**.
- Chưa xác thực alpha channel trong từng sprite; ảnh hiện được lưu RGB.
- Chưa chuẩn hóa frame grid, pivot, orientation, kích thước frame hoặc pixels-per-unit.
- Các pose nhỏ trong atlas chỉ thể hiện hướng concept; chưa xác nhận đủ animation idle/move/attack/hurt/death.
- Không dùng trực tiếp các crop làm Sprite Atlas/Animation Clips trong Unity.

### Art direction đã áp dụng
- Góc nhìn top-down, dark anime pixel art.
- Nền lạnh: xám bê tông, xanh thép, olive quân đội, nâu gỉ.
- Điểm nhấn: đỏ/cam cảnh báo, xanh độc, vàng loot.
- Silhouette mutant và props quân sự được ưu tiên dễ nhận diện.

### Checklist trước khi import Unity
- [ ] Duyệt concept và thống nhất silhouette với phong cách Phase 1–2.
- [ ] Chọn palette nhỏ và kiểm tra tương phản trong gameplay.
- [ ] Vẽ/tách từng sprite riêng trên nền trong suốt thật.
- [ ] Chuẩn hóa kích thước sprite và frame grid.
- [ ] Xác định pivot, hướng nhìn và naming convention.
- [ ] Kiểm tra alpha channel thực tế.
- [ ] Xác thực PPU bằng mockup theo ADR-0006; không tự mặc định 16 PPU là giá trị cuối.
- [ ] Thiết lập Point filtering và kiểm tra mipmaps ngoài ý muốn.
- [ ] Tạo Sprite Atlas/Animation Clips sau khi chuẩn hóa frame.
- [ ] Kiểm tra trong scene Unity ở kích thước gameplay.

### Phân loại nội dung
Phase 4 là phần mở rộng đề xuất, nằm ngoài cấu trúc MVP ba stage hiện tại.
Mutant roster, hazard và các props mới trong gói này là đề xuất mỹ thuật, chưa tự động trở thành gameplay đã được chốt.
