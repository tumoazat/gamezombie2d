# Government Cleanup Force

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: Tension Without Helplessness; First-Game Scope Discipline

## Summary

Government Cleanup Force giới thiệu kẻ thù dạng con người (Lính đặc nhiệm dọn dẹp hiện trường) xuất hiện ở cuối Stage 2 và Stage 3 với vũ khí tầm xa, áo giáp và chiến thuật bắn ghìm.

> **Quick reference** — Layer: `Feature` · Priority: `MVP` · Key deps: `Combat and Shooting`, `Health, Damage, and Death`

## Overview

Lấy cảm hứng từ The Last of Us, mối nguy hiểm trong game không chỉ có xác sống vô tri mà còn là lực lượng quân đội được cử đến để tiêu hủy mọi nhân chứng sống. Sự xuất hiện của lính chính phủ làm thay đổi nhịp độ từ việc "thả diều zombie cào cận chiến" sang "tìm chỗ nấp né đạn súng trường".

## Detailed Design

### Kẻ thù: Lính Đặc Nhiệm Dọn Dẹp (Hazmat Cleaner)

- **Máu:** 60 HP + Áo giáp chống đạn (giảm 25% sát thương từ đạn súng lục).
- **Vũ khí:** Súng trường tự động (bắn từng loạt 3 viên).
- **Hành vi chiến đấu:**
  - Giữ khoảng cách tầm trung (~5-7m), không bao giờ lao vào cào cấu như zombie.
  - Sử dụng tia laser ngắm màu đỏ rọi vào người chơi trong 0.8 giây trước khi bóp cò để người chơi kịp né hoặc tìm vật cản che chắn.
  - Khi bị áp sát tầm gần bằng Shotgun, lính sẽ bị stagger mạnh và lùi lại.
- **Rơi đồ khi chết (Loot):** Rơi đạn súng trường cao cấp (`ammo.rifle`) và các linh kiện vũ khí quân dụng.

## Acceptance Criteria

1. Tia laser ngắm đỏ xuất hiện cảnh báo rõ ràng trước mỗi loạt bắn của lính.
2. Lính biết giữ khoảng cách và không di chuyển chồng lấn vào đám zombie.
3. Tiêu diệt lính cung cấp nguồn đạn súng trường quan trọng trước khi vào gặp Boss.
