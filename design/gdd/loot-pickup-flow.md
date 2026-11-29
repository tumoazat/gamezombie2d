# Loot and Pickup Flow

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: Compact Exploration, Meaningful Rewards; Tension Without Helplessness

## Summary

Loot and Pickup Flow quản lý việc rơi vật phẩm khi tiêu diệt kẻ địch, các hòm đồ/ngăn kéo trong môi trường, hiệu ứng phát sáng nhận diện và cơ chế nhặt đồ của người chơi.

> **Quick reference** — Layer: `Core` · Priority: `MVP` · Key deps: `Item and Recipe Database`, `Player Controller`

## Overview

Hệ thống biến mỗi pha hạ gục zombie và mỗi góc phòng khám phá thành phần thưởng thực tế. Loot trong game không rơi vô tội vạ mà được kiểm soát theo tỉ lệ điều tiết động (Dynamic Pacing): nếu người chơi sắp cạn đạn hoặc sắp chết, tỉ lệ rơi đạn và bông băng sẽ tăng nhẹ để cứu vãn thế trận, giữ vững tinh thần "Tension Without Helplessness".

## Detailed Design

### Core Rules

- **Phân loại nguồn nhặt (Pickup Sources):**
  - *World Placements:* Đồ cố định trên bàn, kệ tủ, góc phòng (luôn xuất hiện theo thiết kế level).
  - *Enemy Drops:* Đồ rơi ra từ zombie sau khi chết (theo bảng xác suất Drop Table).
  - *Containers:* Hòm cứu trợ, tủ khóa cần chìa hoặc tương tác giữ nút để mở.
- **Tương tác nhặt đồ (Pickup Mechanic):**
  - Đạn và Nguyên liệu: Tự động hút nhẹ về phía người chơi khi đứng trong bán kính 1.2m và tự động nhặt nếu còn chỗ trống (Auto-pickup thuận tiện).
  - Vũ khí mới, Linh kiện nâng cấp và Chìa khóa: Bắt buộc bấm phím Tương tác `[E]` / `[X]` để xác nhận nhặt (tránh nhầm lẫn).
- **Phản hồi hình ảnh & âm thanh:**
  - Vật phẩm trên sàn có sprite pixel sắc nét, viền sáng lấp lánh (sparkle indicator) để phân biệt rõ với nền gạch tối.
  - Màu sắc ánh sáng theo phân loại: Xanh lam (Đạn), Xanh lá (Hồi máu), Vàng cam (Linh kiện vũ khí/Phế liệu), Tím (Chìa khóa).

### Drop Table Tiers (MVP)

- **Zombie Chậm (Shambler):** 25% rơi `ammo.handgun` (5-8 viên), 30% rơi `mat.scrap_metal` (1-2 cái), 5% rơi `mat.herb`.
- **Zombie Nhanh (Runner):** 35% rơi `ammo.smg` (10-15 viên), 20% rơi `mat.gunpowder` (1 cái).
- **Zombie Chống Chịu (Tank):** 100% rơi đồ: 1x `ammo.shotgun` (4 viên), 2x `mat.scrap_metal`, 15% cơ hội rơi `part.barrel_heavy`.

## Edge Cases

- **Túi đầy khi chạm đồ tự nhặt:** Đồ vật nảy nhẹ ra và giữ nguyên trên sàn, hiện icon "Inventory Full" trên đầu người chơi.
- **Rơi đồ ngoài mép tường/vực thẳm:** Hệ thống clamp vị trí rơi của vật phẩm vào NavMesh/vùng đi lại hợp lệ gần nhất.

## Acceptance Criteria

1. Tiêu diệt kẻ địch kích hoạt kiểm tra Drop Table và sinh prefab loot hợp lệ.
2. Auto-pickup hoạt động mượt mà cho đạn và phế liệu trong tầm hút.
3. Nhặt vật phẩm phát âm thanh tương ứng và cộng đúng số lượng vào Inventory.
