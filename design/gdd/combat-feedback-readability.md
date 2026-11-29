# Combat Feedback and Readability

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: Tension Without Helplessness; Compact Exploration, Meaningful Rewards

## Summary

Combat Feedback and Readability quy định toàn bộ hiệu ứng hình ảnh (VFX), độ rung camera (Screen Shake), nháy sáng khi trúng đòn (Hit Flash) và hiển thị sát thương nhằm đem lại độ trực quan cao nhất theo phong cách Guardian Tales.

> **Quick reference** — Layer: `Presentation` · Priority: `MVP` · Key deps: `Combat and Shooting`, `Health, Damage, and Death`

## Overview

Game combat hay phụ thuộc phần lớn vào Game Feel. Phát bắn phải có tia lửa đầu nòng sắc nét, viên đạn găm vào zombie phải có độ giật nhẹ (Hitstop 2 khung hình), zombie bị trúng đạn phải nháy sáng trắng (Sprite Flash), và khi kẻ địch chết phải có hiệu ứng tan vỡ dứt khoát.

## Detailed Design

### Bộ quy chuẩn hiệu ứng chiến đấu (Combat VFX / Feel Matrix)

1. **Hit Flash:**
   - Khi bất kỳ thực thể nào nhận sát thương, shader của sprite sẽ chuyển thành màu trắng tinh trong `0.06 giây` rồi mờ dần về bình thường.
2. **Hit Stop (Độ khựng va chạm):**
   - Đòn shotgun bắn trúng ở cự ly gần tạo khựng `0.04 giây` cho cả người bắn và mục tiêu để tạo cảm giác lực nặng.
3. **Muzzle Flash & Shell Ejection:**
   - Mỗi phát súng phát ra quầng sáng pixel nhỏ ở đầu nòng và văng vỏ đạn rỗng rơi leng keng xuống nền đất.
4. **Camera Shake:**
   - Bắn súng lục: Không rung camera hoặc rung siêu nhẹ.
   - Bắn Shotgun / Rifle: Rung nhẹ theo hướng ngược vector bắn (0.15s, cường độ 0.15).
   - Boss đập sàn / Nổ thùng xăng: Rung mạnh toàn màn hình (0.35s, cường độ 0.5).
5. **Hiển thị số sát thương (Floating Damage Numbers):**
   - Sát thương thân: Số màu trắng nhỏ nảy lên.
   - Sát thương Headshot / Điểm yếu: Số màu vàng to kèm icon sao nổ.

## Acceptance Criteria

1. Mọi phát bắn trúng đích đều kích hoạt Hit Flash trên sprite mục tiêu.
2. Rung camera có thể bật/tắt hoặc điều chỉnh cường độ trong cài đặt để chống chóng mặt.
3. Không gây suy giảm FPS (giữ vững 60 FPS) khi có hàng chục hiệu ứng nổ cùng lúc.
