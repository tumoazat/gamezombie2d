# Pixel Art Asset Pipeline

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: First-Game Scope Discipline

## Summary

Pixel Art Asset Pipeline thiết lập toàn bộ quy chuẩn kỹ thuật xuất nhập tài nguyên đồ họa 2D (Sprite, Animation, Tileset, Palette) vào Unity để bảo đảm tính đồng nhất và trực quan cao nhất.

> **Quick reference** — Layer: `Foundation` · Priority: `MVP` · Key deps: `None`

## Overview

Hệ thống đảm bảo mọi hình ảnh nhân vật, quái vật, vũ khí và màn chơi khi hiển thị trên màn hình đều đạt chuẩn "Dark Anime Pixel Survival": đường nét rõ ràng, bóng đổ u tối nhưng tương phản nổi bật.

## Detailed Design

### Quy chuẩn Texture Import trong Unity

- **Texture Type:** `Sprite (2D and UI)`.
- **Sprite Mode:** `Single` cho ảnh lẻ hoặc `Multiple` cho Spritesheet hoạt họa.
- **Pixels Per Unit (PPU):** **16** (1 unit thế giới trong Unity tương đương 16 pixel).
- **Filter Mode:** Bắt buộc chọn `Point (no filter)` (tuyệt đối không dùng Bilinear để giữ độ sắc nét viền pixel).
- **Compression:** Chọn `None` (hoặc định dạng RGBA 32 bit không nén làm mờ hình).
- **Generate Physics Shape:** Tùy chỉnh Collider va chạm ôm sát chân nhân vật để tránh va quẹt tường vô lý.

### Bảng màu & Tương phản (Color Palette Hierarchy)

1. **Môi trường (Background):** Tông màu trầm lạnh (Xám đậm, xanh đen, nâu rỉ sét).
2. **Kẻ địch (Zombies):** Tông màu xám tím, xanh tái, vệt máu đỏ bầm.
3. **Nhân vật chính & Điểm nhấn:** Tóc sáng màu, áo khoác có dải phản quang vàng/trắng.
4. **Đạn dược & Điểm yếu Boss:** Màu cam sáng rực và xanh neon phát quang (HDR Emission).

## Acceptance Criteria

1. 100% asset sprite import vào dự án tuân thủ cấu hình PPU = 16 và Point Filter.
2. Nhân vật chính và đòn tấn công luôn tách bạch rõ ràng khỏi nền cảnh màn chơi.
