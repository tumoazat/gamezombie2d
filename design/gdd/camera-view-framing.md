# Camera and View Framing

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: Compact Exploration, Meaningful Rewards; Tension Without Helplessness

## Summary

Camera and View Framing quy định cách camera theo dõi nhân vật (Cinemachine / Pixel Perfect Camera), độ phóng đại (Zoom), vùng bao quát phòng và hiệu ứng dịch chuyển khung nhìn theo hướng ngắm bắn (Aim Lookahead).

> **Quick reference** — Layer: `Foundation` · Priority: `MVP` · Key deps: `None`

## Overview

Với phong cách đồ họa Pixel Art và góc nhìn Top-Down tương tự Guardian Tales, camera phải luôn giữ vững độ sắc nét từng điểm ảnh (Pixel Perfect), không méo hình khi di chuyển và cung cấp tầm nhìn đủ rộng để người chơi thấy được các mối đe dọa đang tiếp cận.

## Detailed Design

### Thông số kỹ thuật Camera

- **Thành phần:** Sử dụng Unity Universal Render Pipeline (URP) với component `Pixel Perfect Camera`.
- **Target Resolution:** Độ phân giải cơ sở 480x270 hoặc 640x360 (tỷ lệ 16:9).
- **Pixel per Unit (PPU):** Cố định ở mức **16 PPU** cho toàn bộ asset đồ họa và camera.
- **Tùy chỉnh bao quát:**
  - *Deadzone:* Hình chữ nhật nhỏ ở tâm (0.5 x 0.5 unit), nhân vật nhích nhẹ trong vùng này camera không cần di chuyển để tránh rung giật hình ảnh.
  - *Damping (Độ mượt trôi theo):* X: 0.1s, Y: 0.1s.
- **Aim Lookahead (Mở rộng tầm nhìn theo hướng ngắm):**
  - Khi người chơi giữ nút ngắm hoặc lia chuột ra xa, camera trôi nhẹ tối đa 2.5 unit về phía hướng ngắm để hỗ trợ bắn tỉa zombie từ xa.

## Acceptance Criteria

1. Toàn bộ chuyển động của camera khớp với lưới tọa độ pixel, không gây hiện tượng răng cưa biến dạng (Pixel Bleed/Subpixel jitter).
2. Khi đổi hướng ngắm đột ngột, camera chuyển hướng êm ái không gây chóng mặt.
