# Inventory and Equipment

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: Gun Building Is The Fun; First-Game Scope Discipline

## Summary

Inventory and Equipment quản lý sức chứa túi đồ, vũ khí đang trang bị, đạn dược dự trữ, nguyên liệu phế liệu và đảm bảo tính toàn vẹn dữ liệu cho mọi thao tác thêm/bớt/tiêu hao.

> **Quick reference** — Layer: `Core` · Priority: `MVP` · Key deps: `Item and Recipe Database`

## Overview

Lấy cảm hứng từ sự cô đọng của game kinh dị sinh tồn Resident Evil, túi đồ trong game có giới hạn để người chơi phải cân nhắc giữa việc mang nhiều đạn để chiến đấu hay chừa chỗ chứa linh kiện và phế liệu nhằm nâng cấp súng.

## Detailed Design

### Core Rules

- **Giới hạn ô chứa (Slot-based Capacity):**
  - Người chơi khởi đầu với **12 ô chứa** (Slots) trong túi hành trang.
  - Mỗi loại vật phẩm chiếm 1 ô (vật phẩm cùng loại tự động gom stack tối đa theo MaxStack).
- **Trang bị vũ khí (Weapon Slots):**
  - Người chơi có **2 khe trang bị súng nhanh** (Quick-swap slots) + 1 khe vũ khí đặc biệt (Heavy Weapon).
  - Đổi súng bằng phím số `1`, `2`, `3` hoặc lăn chuột / D-Pad trên gamepad.
- **Giao dịch nguyên tử (Atomic Inventory Operations):**
  - Mọi thao tác tiêu hao (ví dụ: trừ đạn khi nạp đạn, trừ nguyên liệu khi craft) là nguyên tử: nếu không đủ toàn bộ số lượng yêu cầu, thao tác sẽ thất bại hoàn toàn (`TryConsume` trả về `false`) mà không trừ dở dang.
- **Tách biệt Đạn trong băng và Đạn dự trữ:**
  - `CombatService` quản lý số đạn nạp sẵn trong băng (`MagazineAmmo`).
  - `InventoryService` quản lý số đạn nằm trong túi đồ (`ReserveAmmo`).

### States and Events

- Sự kiện `InventoryChangedEvent`: Phát ra mỗi khi thêm, bớt hoặc di chuyển vị trí đồ để HUD UI tự động cập nhật.
- Sự kiện `ActiveWeaponChangedEvent`: Phát ra khi người chơi chuyển đổi khẩu súng cầm trên tay.

## Edge Cases

- **Nhặt vật phẩm vượt quá Max Stack:** Số lượng thừa tự động tách sang một ô trống mới nếu còn chỗ; nếu hết ô trống, phần dư rơi lại xuống sàn.
- **Nạp đạn khi đạn dự trữ ít hơn băng:** Nạp toàn bộ số đạn dự trữ còn lại vào băng, túi đồ trừ về 0 viên.

## Acceptance Criteria

1. Không thể thêm vật phẩm khi toàn bộ 12 ô đã đầy.
2. Thao tác trừ tài nguyên không bao giờ gây ra số âm hoặc mất mát tài nguyên sai lệch.
3. Chuyển đổi vũ khí cập nhật chính xác vũ khí hiển thị trên tay nhân vật.
