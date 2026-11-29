# Level Interaction and Locked Routes

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: Compact Exploration, Meaningful Rewards

## Summary

Level Interaction and Locked Routes xác định các yếu tố tương tác trong môi trường màn chơi: cửa khóa chìa, cửa sập an ninh, công tắc điện, hàng rào laser và các tuyến đường thưởng cho người chơi ưa thích khám phá.

> **Quick reference** — Layer: `Feature` · Priority: `MVP` · Key deps: `Player Controller`, `Inventory and Equipment`

## Overview

Bản đồ trong game áp dụng phong cách thiết kế bản đồ vòng tròn lồng nhau (Looping Shortcut / Resident Evil style). Người chơi mở ra các cánh cửa một chiều để quay lại phòng an toàn hoặc bàn cơ khí nhanh hơn mà không cần đi vòng qua đám zombie.

## Detailed Design

### Các đối tượng tương tác chính

1. **Cửa khóa chìa / Thẻ từ (Keycard Doors):**
   - Đèn LED màu đỏ: Bị khóa. Tương tác hiện thông báo: "Cần [Tên chìa khóa] để mở".
   - Khi có chìa trong túi đồ, tương tác sẽ tiêu hao chìa (hoặc giữ chìa tùy loại cửa) và đèn chuyển xanh lá, cửa trượt mở vĩnh viễn.
2. **Cửa chốt một chiều (One-Way Barricaded Doors):**
   - Chỉ có thể mở từ phía bên kia bằng cách gạt thanh chốt.
   - Khi đã mở, tạo thành lối đi tắt (shortcut) an toàn giữa các khu vực.
3. **Cần gạt công tắc điện (Power Switch):**
   - Kích hoạt nguồn điện cho máy móc, đèn chiếu sáng khu vực hoặc mở cổng tự động.
4. **Vật cản có thể phá hủy (Destructible Barrels / Crates):**
   - Thùng gỗ có thể bắn hoặc cào vỡ để nhặt đồ bên trong.
   - Thùng xăng đỏ: Bắn nổ gây 80 sát thương diện rộng lên toàn bộ zombie trong bán kính 3m (Công cụ sinh tồn đắc lực).

## Acceptance Criteria

1. Cửa khóa từ chối mở và hiển thị tên chìa khóa cần thiết khi người chơi chưa sở hữu.
2. Cửa một chiều không thể bị tương tác từ phía đối diện.
3. Lối đi tắt sau khi mở lưu lại trạng thái đã mở trong suốt phiên chơi của màn đó.
