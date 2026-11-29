# Health, Damage, and Death

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: Tension Without Helplessness; First-Game Scope Discipline

## Summary

Hệ thống Health, Damage, and Death thiết lập toàn bộ quy tắc về lượng máu, giải quyết sát thương, hồi phục, cơ chế bất tử tạm thời (i-frames) và trạng thái tử vong cho tất cả các thực thể trong game (Người chơi, Zombie, Boss, Lính chính phủ).

> **Quick reference** — Layer: `Foundation` · Priority: `MVP` · Key deps: `None`

## Overview

Hệ thống Health, Damage, and Death là trọng tài phân xử duy nhất cho sự sống và cái chết trong game. Dù sát thương đến từ súng bắn, đòn cào của zombie, bẫy môi trường hay đòn quét của boss khổng lồ, mọi tác động làm thay đổi máu đều phải đi qua hệ thống này để đảm bảo tính nhất quán, công bằng và ngăn chặn lỗi sát thương kép (duplicate hits).

## Player Fantasy

Người chơi cảm nhận rõ giá trị của từng giọt máu và từng khung hình bất tử khi né tránh. Mỗi lần né chuẩn (dodge roll) đem lại sự an toàn trong gang tấc; mỗi bình máu nhặt được là cơ hội lật ngược tình thế; và cái chết của kẻ địch luôn dứt khoát, thỏa mãn mà không bị khựng đơ hay bất tử vô lý.

## Detailed Design

### Core Rules

- **Độc lập và thẩm quyền duy nhất:** `HealthService` là nơi duy nhất sở hữu và biến đổi chỉ số HP của các thực thể. Các hệ thống khác (`CombatService`, `EnemyAI`, `Hazard`) chỉ được gửi yêu cầu (`DamageRequest`, `HealRequest`).
- **Phòng chống sát thương trùng lặp (Duplicate Hit Protection):** Mỗi đòn đánh mang một định danh duy nhất `HitId`. Một thực thể không bao giờ nhận hai lần sát thương từ cùng một `HitId`.
- **Khung bất tử (Immunity / I-Frames):**
  - Kích hoạt khi người chơi thực hiện Dodge Roll hoặc trong nhịp hồi phục sau khi vừa dính đòn (Hurt Recovery).
  - Trong thời gian bất tử, mọi `DamageRequest` bị từ chối với lý do `DamageRejectionReason.Immune`.
- **Giới hạn máu và Cái chết dứt khoát:**
  - HP luôn bị kẹp trong khoảng `[0, MaxHealth]`.
  - Khi HP chạm 0, thực thể chuyển sang trạng thái `HealthState.Dead` vĩnh viễn (cho phiên hiện tại).
  - Mọi yêu cầu sát thương hoặc hồi máu tiếp theo lên thực thể đã chết đều bị từ chối (`DamageRejectionReason.Dead`).
  - Sự kiện `EntityDied` chỉ phát ra chính xác 1 lần cho một thực thể khi tử vong.
- **Hồi máu có kiểm soát:**
  - `HealRequest` tăng HP tối đa đến `MaxHealth`.
  - Không thể hồi sinh thực thể đã chết qua `HealRequest`.

### States and Transitions

```text
Alive
  -> Immune (via Dodge or Hurt Recovery)
  -> Alive (Immunity expires)
  -> Dead (CurrentHealth reaches 0)

Dead
  -> (Terminal state in active combat session)
```

### Interactions with Other Systems

- **Combat and Shooting:** Gửi `DamageRequest` kèm thông tin `HitId`, `Source`, `Target`, `Amount`, `StaggerAmount`, `Cause`.
- **Player Controller:** Gọi `TryBeginImmunity` khi kích hoạt kỹ năng Né (Dodge) hoặc khi chuyển vào trạng thái `Hurt`.
- **Enemy AI & Boss:** Lắng nghe `EntityDied` để dừng hành vi AI và phát sinh rơi đồ (Loot Drop).
- **Presentation (HUD & Feedback):** Lắng nghe `DamageApplied` để hiện số dame, nháy đỏ (hit flash), rung camera, và cập nhật thanh máu UI.

## Formulas

```text
// Tính lượng máu giảm thực tế
AmountApplied = Min(Request.Amount, Target.CurrentHealth)

// Cập nhật máu mới
RemainingHealth = Target.CurrentHealth - AmountApplied

// Tính lượng hồi máu thực tế
HealApplied = Min(Request.Amount, Target.MaxHealth - Target.CurrentHealth)
```

## Edge Cases

- **Hai viên đạn trúng cùng frame:** Mỗi viên mang `HitId` riêng biệt, được xếp hàng xử lý tuần tự; viên sau chỉ trừ phần máu còn lại, viên nào hạ gục mục tiêu sẽ phát `EntityDied`.
- **Đạn xuyên qua người nhiều lần trong 1 frame:** Do cùng `HitId`, hệ thống chỉ tính sát thương lần đầu, các lần quét collider sau bị từ chối (`DuplicateHit`).
- **Né đúng frame trúng đòn:** Nếu lệnh né đã kích hoạt i-frame trước khi hit resolver gửi `DamageRequest`, sát thương bị chặn hoàn toàn.

## Dependencies

- **Platform/Engine:** C# Domain Model thuần túy, phụ thuộc `IHealthClock` để lấy thời gian độc lập với `UnityEngine.Time`.

## Tuning Knobs

- `PlayerBaseHealth`: 100 HP.
- `PlayerDodgeImmunityDuration`: 0.35s.
- `PlayerHurtRecoveryImmunity`: 0.5s.
- `ZombieSlowHealth`: 30 HP.
- `ZombieFastHealth`: 20 HP.
- `ZombieTankHealth`: 80 HP.
- `MaxRememberedHitsPerEntity`: 256 hits.

## Acceptance Criteria

1. Khi nhận sát thương hợp lệ, HP giảm chính xác và phát sự kiện `DamageAppliedEvent`.
2. Khi HP chạm 0, trạng thái chuyển thành `Dead` và sự kiện `EntityDiedEvent` chỉ phát đúng 1 lần.
3. Cùng một `HitId` đánh vào cùng một thực thể lần 2 sẽ bị từ chối với lý do `DuplicateHit`.
4. Khi đang trong thời gian Immunity, mọi sát thương đều bị chặn không trừ máu.
5. Hồi máu không vượt quá `MaxHealth` và không có tác dụng lên thực thể đã chết.
