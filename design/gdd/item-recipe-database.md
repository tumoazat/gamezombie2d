# Item and Recipe Database

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: Gun Building Is The Fun; First-Game Scope Discipline

## Summary

Item and Recipe Database định nghĩa danh mục dữ liệu tĩnh cho toàn bộ vật phẩm, tài nguyên phế liệu, linh kiện vũ khí, loại đạn, dược phẩm và công thức chế tạo cho bản MVP.

> **Quick reference** — Layer: `Foundation` · Priority: `MVP` · Key deps: `None`

## Overview

Hệ thống cung cấp cơ chế định danh ổn định (Stable String IDs) cho mọi vật phẩm trong game. Dữ liệu được thiết kế bất biến (Immutable Data Definitions) dưới dạng ScriptableObject trong Unity, tách biệt hoàn toàn giữa cấu hình thiết kế (Design Config) và trạng thái động trong túi đồ người chơi (Runtime Inventory State).

## Detailed Design

### Core Rules

- **Định danh duy nhất (Stable ID):** Mọi vật phẩm, vũ khí, linh kiện đều có một mã chuỗi duy nhất bất biến (ví dụ: `ammo.handgun`, `part.barrel_extended`, `mat.scrap_metal`).
- **Phân loại vật phẩm (Item Categories):**
  - `Ammo`: Các loại đạn cho vũ khí (`Handgun`, `Shotgun`, `SMG`, `Rifle`, `Heavy`).
  - `Consumable`: Vật phẩm tiêu hao tức thì như Băng gạc nhỏ (`medkit.small`), Hộp cứu thương (`medkit.large`), Thuốc tăng lực adrenaline.
  - `Material`: Phế liệu chế tạo (`mat.scrap_metal`, `mat.gunpowder`, `mat.herb`).
  - `WeaponPart`: Linh kiện súng dùng để nâng cấp (`part.grip_tactical`, `part.heavy_spring`, `part.extended_mag`).
  - `KeyItem`: Chìa khóa, thẻ từ mở cửa qua màn (`key.outbreak_gate`, `key.lab_access`).
- **Quy tắc xếp chồng (Stack Rules):**
  - Đạn và Nguyên liệu có thể xếp chồng lên nhau (Max stack: 99 hoặc 120 tùy loại).
  - Linh kiện nâng cấp và Chìa khóa không xếp chồng (Stack size: 1).
- **Quy tắc công thức (Recipes):**
  - Mỗi công thức yêu cầu nguyên liệu đầu vào xác định và trả về sản phẩm đầu ra.
  - Chế tạo cơ bản (Basic Crafting) có thể thực hiện mọi nơi trong túi đồ.
  - Nâng cấp súng (Gun Upgrading) bắt buộc phải thực hiện tại Bàn cơ khí (Workbench).

### MVP Item Catalog

| Item ID | Category | Max Stack | Mô tả |
|---|---|---|---|
| `ammo.handgun` | Ammo | 120 | Đạn súng lục tiêu chuẩn |
| `ammo.shotgun` | Ammo | 40 | Đạn ghém shotgun |
| `ammo.smg` | Ammo | 150 | Đạn súng tiểu liên |
| `ammo.rifle` | Ammo | 60 | Đạn súng trường chiến đấu |
| `medkit.small` | Consumable | 5 | Hồi 35 HP |
| `medkit.large` | Consumable | 2 | Hồi 80 HP |
| `mat.scrap_metal` | Material | 99 | Kim loại phế liệu nhặt từ phòng ốc |
| `mat.gunpowder` | Material | 99 | Thuốc súng nhặt được để ép đạn |
| `part.barrel_heavy` | WeaponPart | 1 | Nòng tăng sát thương và tầm bắn |
| `part.extended_mag`| WeaponPart | 1 | Băng đạn mở rộng dung lượng |
| `key.zone_escape` | KeyItem | 1 | Thẻ từ mở cửa thoát hiểm khu vực |

### MVP Recipe Catalog

| Recipe ID | Inputs | Output | Station |
|---|---|---|---|
| `craft.handgun_ammo` | 2x `mat.scrap_metal`, 1x `mat.gunpowder` | 15x `ammo.handgun` | Field (Túi đồ) |
| `craft.shotgun_ammo` | 3x `mat.scrap_metal`, 2x `mat.gunpowder` | 6x `ammo.shotgun` | Field (Túi đồ) |
| `craft.medkit_small` | 3x `mat.scrap_metal`, 1x `mat.herb` | 1x `medkit.small` | Field (Túi đồ) |
| `upgrade.pistol_tier1`| 1x Pistol, 10x `mat.scrap_metal`, 1x `part.barrel_heavy` | Pistol Mk.II | Workbench |

## Edge Cases

- **ID không tồn tại:** Khi hệ thống nạp dữ liệu gặp Item ID không xác định, lập tức từ chối và cảnh báo lỗi, không cho phép sinh vật phẩm rỗng làm lỗi save game.
- **Túi đồ đầy khi nhận đồ craft:** Kiểm tra đủ chỗ trống trước khi trừ nguyên liệu; nếu không đủ chỗ, hủy thao tác giao dịch (Atomic transaction).

## Acceptance Criteria

1. Mọi vật phẩm và công thức đều có Stable ID hợp lệ.
2. Tra cứu thuộc tính vật phẩm từ Database đạt độ phức tạp O(1).
3. Đảm bảo dữ liệu ScriptableObject chỉ đọc (Read-Only) trong thời gian runtime.
