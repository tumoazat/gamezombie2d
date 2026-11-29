# Save and Checkpoint

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: First-Game Scope Discipline; Tension Without Helplessness

## Summary

Save and Checkpoint định nghĩa cấu trúc lưu dữ liệu (Save Data Schema), cơ chế lưu tự động tại các điểm kiểm tra an toàn (Safe Room Checkpoints) và khôi phục màn chơi sau khi tử vong.

> **Quick reference** — Layer: `Polish / Foundation` · Priority: `Vertical Slice` · Key deps: `Inventory and Equipment`, `Gun Upgrade System`, `Stage Progression and Objectives`

## Overview

Hệ thống lưu game không lưu toàn bộ trạng thái của từng object trong Unity Scene (dễ gây lỗi phình to dữ liệu), mà chỉ lưu trữ các bản ghi dữ liệu thuần (Plain Serializable State) dựa trên các Stable IDs (Màn chơi hiện tại, các cánh cửa đã mở, danh mục vật phẩm trong túi, cấp độ súng).

## Detailed Design

### Cấu trúc Save Schema (JSON Serializable)

```json
{
  "schemaVersion": 1,
  "stageId": "stage_01_outbreak",
  "checkpointId": "cp_saferoom_01",
  "playerHealth": 100,
  "equippedWeaponId": "weapon.pistol",
  "weaponTiers": {
    "weapon.pistol": 2,
    "weapon.shotgun": 1
  },
  "inventory": [
    { "itemId": "ammo.handgun", "amount": 45 },
    { "itemId": "medkit.small", "amount": 2 },
    { "itemId": "mat.scrap_metal", "amount": 14 }
  ],
  "unlockedDoors": ["door_nurse_office", "door_east_wing_shortcut"]
}
```

### Quy tắc kích hoạt Checkpoint

- Checkpoint được kích hoạt khi người chơi bước chân vào Phòng An Toàn (Safe Room) hoặc ngay sau khi hoàn thành một mục tiêu lớn của màn chơi.
- Khi người chơi chết, menu Game Over cho phép nạp lại checkpoint gần nhất với đầy đủ máu và lượng đạn/đồ vật tại thời điểm checkpoint đó được ghi nhận.

## Acceptance Criteria

1. File save được mã hóa hoặc lưu dưới dạng JSON có kiểm tra `schemaVersion`.
2. Khôi phục checkpoint phục hồi chính xác trạng thái túi đồ và cấp độ súng.
3. Không xảy ra lỗi crash khi file save bị thiếu các trường tùy chọn.
