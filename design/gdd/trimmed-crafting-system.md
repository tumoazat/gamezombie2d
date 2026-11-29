# Trimmed Crafting System

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: Gun Building Is The Fun; First-Game Scope Discipline

## Summary

Trimmed Crafting System cung cấp cơ chế chế tạo nhanh các vật phẩm sinh tồn cấp thiết (đạn dược, bông băng cứu thương) trực tiếp trong menu ba lô mà không cần bàn thợ, với số lượng công thức được tinh gọn tối đa để giữ nhịp độ hành động.

> **Quick reference** — Layer: `Feature` · Priority: `MVP` · Key deps: `Item and Recipe Database`, `Inventory and Equipment`

## Overview

Tuân thủ nguyên tắc Scope Discipline của MVP, hệ thống chế tạo không đi theo hướng phức tạp kiểu game sinh tồn thuần túy (không có độ bền công cụ, nấu nướng hay hàng chục nguyên liệu). Thay vào đó, nó giải quyết bài toán: "Tôi đang cạn đạn shotgun hay hết máu trong trận đánh, tôi có thể biến phế liệu thành thứ tôi cần ngay bây giờ không?".

## Detailed Design

### Danh sách 4 công thức cốt lõi (Field Crafting)

Người chơi có thể bấm mở menu `Crafting` bất cứ lúc nào khi đang an toàn:

1. **Ép đạn súng lục:** `2x Scrap Metal` + `1x Gunpowder` -> `15x Handgun Ammo`.
2. **Đúc đạn Shotgun:** `3x Scrap Metal` + `2x Gunpowder` -> `6x Shotgun Shells`.
3. **Nạp băng SMG:** `3x Scrap Metal` + `1x Gunpowder` -> `25x SMG Rounds`.
4. **Băng gạc cứu thương:** `2x Scrap Metal` + `1x Herb` -> `1x Small Medkit` (Hồi 35 HP).

### Luật thực thi

- Thao tác chế tạo tốn 0.5 giây (có thanh tiến trình ngắn).
- Nếu người chơi di chuyển hoặc bị dính sát thương trong lúc craft, quá trình sẽ bị hủy bỏ và không mất nguyên liệu.
- Chế tạo xong, sản phẩm được tự động nhét vào túi đồ. Nếu túi đồ đầy không thể chứa sản phẩm đầu ra, nút Craft sẽ bị vô hiệu hóa kèm thông báo "Túi đồ không đủ chỗ".

## Acceptance Criteria

1. Chỉ có đúng 4 công thức sinh tồn cơ bản trong bản MVP.
2. Thao tác chế tạo kiểm tra đủ điều kiện nguyên liệu và khoảng trống túi đồ một cách nguyên tử.
3. Hủy bỏ chế tạo khi di chuyển hoặc nhận sát thương mà không làm mất mát nguyên liệu.
