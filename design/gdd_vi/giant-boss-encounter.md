# Giant Boss Encounter

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: Gun Building Is The Fun; Tension Without Helplessness

## Summary

Giant Boss Encounter thiết kế trận chiến đỉnh cao ở Stage 3 đối đầu với "Bio-Titan" — một sinh vật zombie đột biến khổng lồ với các cơ chế tấn công quét sàn, ném đất đá và để lộ điểm yếu phát sáng.

> **Quick reference** — Layer: `Feature` · Priority: `MVP` · Key deps: `Combat and Shooting`, `Health, Damage, and Death`, `Combat Feedback and Readability`

## Overview

Trận đấu Boss là bài kiểm tra cuối cùng cho kỹ năng di chuyển, né tránh và sức mạnh từ những khẩu súng mà người chơi đã dày công nâng cấp suốt màn 1 và màn 2.

## Detailed Design

### Chỉ số & Điểm yếu của Boss

- **Tên:** The Bio-Titan (Thể đột biến cấp 4).
- **Máu tối đa:** 1200 HP.
- **Điểm yếu đặc biệt (Weakpoint):** Các khối u đột biến phát sáng màu cam trên vai và sau lưng.
  - Bắn vào thân thường: Giảm 50% sát thương (giáp cứng).
  - Bắn trúng điểm yếu phát sáng: Gây x2.5 sát thương và tích lũy điểm stagger.

### 2 Giai đoạn chiến đấu (Combat Phases)

#### Phase 1: 100% -> 50% HP
- **Đòn đập tay chấn động (Ground Slam):** Boss giơ cao tay trong 1.2 giây (vùng cảnh báo hình tròn màu đỏ hiện trên sàn), đập mạnh gây 40 sát thương và sóng xung kích đẩy lùi. Người chơi né thoát bằng Dodge Roll.
- **Quét ngang sàn đấu (Arm Sweep):** Boss quét tay từ trái sang phải theo hình nón 120 độ. Yêu cầu lùi xa hoặc né xuyên qua cánh tay đúng khung hình i-frame.
- **Triệu hồi Zombie con:** Boss gầm rú gọi 2-3 zombie chạy nhanh để gây áp lực quấy rối.

#### Phase 2: Dưới 50% HP (Enraged / Điên cuồng)
- Toàn bộ cơ thể Boss phát sáng đỏ, tốc độ vung đòn tăng 25%.
- **Ném mảnh vỡ bê tông (Debris Throw):** Boss bốc tảng đá ném về phía người chơi; tảng đá vỡ ra thành 3 mảnh nhỏ bay theo hình quạt.
- Khi người chơi phá hủy hoàn toàn khối u trên vai, Boss sẽ bị quỵ ngã (Downed state) trong 4 giây, để lộ toàn bộ điểm yếu sau gáy cho người chơi dồn hỏa lực súng trường / súng shotgun càn quét.

## Acceptance Criteria

1. Mọi đòn đánh của Boss đều có vệt cảnh báo (Telegraph) rõ ràng trên mặt sàn trước khi kích hoạt sát thương.
2. Sát thương vào điểm yếu hiển thị hiệu ứng nổ tia lửa vàng cam và trừ máu gấp 2.5 lần.
3. Khi HP về 0, kích hoạt chuỗi diễn hoạt gục ngã và mở đường thoát hiểm cuối cùng.
