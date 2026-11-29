# Input and Platform Adaptation

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: First-Game Scope Discipline

## Summary

Input and Platform Adaptation trừu tượng hóa toàn bộ tín hiệu đầu vào từ phần cứng thông qua Unity New Input System, cung cấp hợp đồng dữ liệu khung hình nhập liệu (`GameplayInputFrame`) độc lập cho gameplay logic.

> **Quick reference** — Layer: `Foundation` · Priority: `MVP` · Key deps: `None`

## Overview

Hỗ trợ ngang bằng cả hai phương thức điều khiển chính: Bàn phím & Chuột (KBM) và Tay cầm (Gamepad). Khi người chơi cắm/rút tay cầm hoặc chạm vào chuột, game tự động chuyển đổi giao diện hiển thị phím bấm tương ứng ngay tức thì.

## Detailed Design

### Sơ đồ nút điều khiển (Default Bindings)

| Hành động | Bàn phím & Chuột (KBM) | Tay cầm (Gamepad - Xbox/PS) |
|---|---|---|
| **Di chuyển (Move)** | W, A, S, D | Cần Analog trái (Left Stick) |
| **Ngắm (Aim)** | Con trỏ chuột (Mouse Cursor) | Cần Analog phải (Right Stick) |
| **Bắn (Fire)** | Chuột trái (Left Mouse Button) | Cò phải (Right Trigger - RT/R2) |
| **Né tránh (Dodge Roll)** | Phím Space (Dấu cách) | Nút A / X (Bottom Face Button) |
| **Nạp đạn (Reload)** | Phím R | Nút X / Vuông (Left Face Button) |
| **Tương tác (Interact)** | Phím E | Nút X / Vuông (khi ở gần vật thể) |
| **Đổi vũ khí (Swap Gun)** | Phím 1, 2 hoặc Lăn chuột | Nút Y / Tam giác hoặc D-Pad |
| **Mở Túi đồ (Inventory)** | Phím Tab / I | Nút Select / Touchpad / View |
| **Tạm dừng (Pause)** | Phím Escape (Esc) | Nút Start / Options / Menu |

### Hợp đồng dữ liệu `GameplayInputFrame`

```csharp
public readonly struct GameplayInputFrame
{
    public Vector2 MoveDirection { get; }
    public Vector2 AimDirection { get; }
    public bool FirePressed { get; }
    public bool FireHeld { get; }
    public bool DodgePressed { get; }
    public bool ReloadPressed { get; }
    public bool InteractPressed { get; }
    public int QuickSlotSelect { get; }
}
```

## Acceptance Criteria

1. Gameplay không đọc trực tiếp `UnityEngine.Input.GetKey` mà luôn thông qua `GameplayInputFrame`.
2. Mất kết nối tay cầm tự động dừng di chuyển và kích hoạt mở menu Pause.
3. Chuyển đổi giữa chuột và gamepad diễn ra mượt mà không bị khựng hình.
