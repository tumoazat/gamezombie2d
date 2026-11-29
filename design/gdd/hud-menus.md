# HUD and Menus

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: First-Game Scope Discipline; Tension Without Helplessness

## Summary

HUD and Menus định nghĩa giao diện người dùng thời gian thực trong khi chiến đấu (HUD) và các màn hình trình đơn phụ trợ (Túi đồ, Bàn nâng cấp, Tạm dừng, Game Over và Hoàn thành màn chơi).

> **Quick reference** — Layer: `Presentation` · Priority: `MVP` · Key deps: `Health, Damage, and Death`, `Inventory and Equipment`

## Overview

Giao diện theo đuổi phong cách tối giản, sắc nét (Pixel Crisp UI), không che khuất tầm nhìn chiến trường của người chơi. Hỗ trợ điều hướng hoàn chỉnh bằng cả Chuột/Bàn phím lẫn Cần điều khiển Gamepad.

## Detailed Design

### Các thành phần chính trên HUD (Heads-Up Display)

1. **Góc trên bên trái — Trạng thái nhân vật:**
   - Thanh máu (Health Bar) chia vạch rõ ràng, máu đỏ tươi; khi tụt máu có vạch vàng mờ trôi chậm (Ghost bar).
   - Biểu tượng trạng thái thể lực né tránh (Dodge Cooldown icon).
2. **Góc dưới bên phải — Vũ khí & Đạn dược:**
   - Icon khẩu súng đang cầm kèm số sao/cấp độ (Tier 1, 2, 3).
   - Số đạn trong băng / Số đạn dự trữ (ví dụ: `16 / 84`).
   - Thanh tiến trình nạp đạn (Reload progress arc) hiện quanh hồng tâm khi đang nạp.
3. **Góc trên bên phải — Mục tiêu nhiệm vụ:**
   - Dòng chữ vắn tắt nhiệm vụ hiện tại (ví dụ: *"Tìm thẻ từ mở cổng Y tế"* hoặc *"Tiêu diệt Bio-Titan"*).
4. **Giao diện Menu phụ (In-game Overlays):**
   - **Túi đồ (Inventory Grid):** Lưới 12 ô hiển thị đồ vật, số lượng, tooltip thông tin chi tiết và nút Chế tạo nhanh.
   - **Bàn thợ (Workbench UI):** Hiển thị các nhánh nâng cấp súng và nút xác nhận.
   - **Game Over Screen:** Màn hình đen u tối, hiển thị số zombie đã tiêu diệt và 2 tùy chọn: *"Tải lại Checkpoint gần nhất"* hoặc *"Về Menu chính"*.

## Acceptance Criteria

1. HUD hiển thị chính xác lượng máu và đạn theo thời gian thực từ Domain Services.
2. Menu túi đồ và nâng cấp hỗ trợ chuyển tab và chọn ô mượt mà bằng D-Pad Gamepad.
3. Mở menu tạm dừng (Pause) dừng hoàn toàn vòng lặp gameplay.
