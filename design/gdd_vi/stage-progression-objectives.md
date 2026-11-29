# Stage Progression and Objectives

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: Compact Exploration, Meaningful Rewards; First-Game Scope Discipline

## Summary

Hệ thống điều phối cấu trúc 3 màn chơi (3-Stage Structure), quản lý các mục tiêu nhiệm vụ (Quest Objectives), chuyển giao giữa các khu vực và điều kiện chiến thắng/kết thúc trò chơi.

> **Quick reference** — Layer: `Feature` · Priority: `MVP` · Key deps: `Stage Progression and Objectives`

## Overview

Game được cấu trúc thành một chuỗi 3 màn chơi tuyến tính, súc tích với nhịp độ tăng dần từ học cách sinh tồn đến cao trào đối đầu thảm họa diệt chủng:

```text
[Stage 1: Outbreak Zone] -> [Stage 2: Escalation Zone] -> [Stage 3: Giant Boss & Final Escape] -> [Game Victory]
```

## Detailed Design

### Tiến trình chi tiết qua từng Stage

#### Stage 1: Khu Vực Bùng Phát (Initial Outbreak Zone)
- **Mục tiêu chính:** Tìm Thẻ từ bảo an (`key.outbreak_gate`) tại phòng trực y tế để mở cửa thoát hiểm dẫn sang khu công nghiệp.
- **Mục tiêu phụ (Khuyến khích khám phá):** Mở cửa nhà kho lấy khẩu Shotgun đầu tiên và 10x phế liệu kim loại.
- **Điều kiện hoàn thành:** Dùng thẻ từ mở cổng lớn và tiêu diệt nhóm zombie phục kích tại lối ra.

#### Stage 2: Khu Vực Leo Thang (Escalation Zone)
- **Mục tiêu chính:** Khôi phục nguồn điện cho cổng xe lửa ngầm bằng cách kích hoạt 2 trạm biến áp ở hai góc nhà xưởng.
- **Thử thách:** Khi kích hoạt mỗi trạm, còi báo động vang lên kéo theo một đợt zombie runner và tank tràn vào.
- **Điều kiện hoàn thành:** Leo lên toa tàu xe lửa để di chuyển vào trung tâm nghiên cứu ngầm.

#### Stage 3: Trốn Thoát & Đại Chiến Boss (Final Escape & Giant Boss)
- **Mục tiêu 1:** Vượt qua phòng thí nghiệm bị lực lượng dọn dẹp chính phủ (Government Cleanup Force) bắn phá phong tỏa.
- **Mục tiêu 2 (Climax):** Tiêu diệt Quái vật biến dị khổng lồ (Giant Bio-Horror Boss).
- **Mục tiêu 3:** Chạy đến trực thăng sơ tán trong vòng 60 giây trước khi khu căn cứ bị đánh bom hủy diệt.

## Acceptance Criteria

1. Hoàn thành toàn bộ mục tiêu của màn chơi mới mở khóa cổng chuyển tiếp sang màn tiếp theo.
2. Trạng thái túi đồ, súng và nâng cấp của người chơi được bảo lưu nguyên vẹn khi chuyển màn.
3. Tiêu diệt Boss và lên trực thăng kích hoạt màn hình Game Clear / Victory.
