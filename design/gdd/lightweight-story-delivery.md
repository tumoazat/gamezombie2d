# Lightweight Story Delivery

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: First-Game Scope Discipline; Tension Without Helplessness

## Summary

Lightweight Story Delivery xác định phương thức truyền tải cốt truyện thông qua các mẩu nhật ký bỏ lại, tin nhắn radio và lời tự thoại ngắn của nhân vật chính mà không làm gián đoạn nhịp chơi hành động.

> **Quick reference** — Layer: `Polish` · Priority: `Vertical Slice` · Key deps: `Stage Progression and Objectives`

## Overview

Tuân thủ Anti-Pillar: "Không làm cutscene điện ảnh dài dòng làm gián đoạn gameplay". Cốt truyện được kể theo phương thức Environmental Storytelling (Kể chuyện qua môi trường) của Resident Evil: những vệt máu trên tường, xác lính ngổn ngang và các trang nhật ký bí ẩn giải thích nguồn gốc đại dịch.

## Detailed Design

### Cốt truyện vắn tắt

- **Bối cảnh:** Một vụ rò rỉ vũ khí sinh học bí mật diễn ra tại viện nghiên cứu ngầm, biến toàn bộ nhân viên và cư dân xung quanh thành quái vật nhiễm độc.
- **Nhân vật chính:** Ren (Một học viên bảo an sống sót sau ca trực thảm họa).
- **Xung đột:** Ren vừa phải chiến đấu mở đường thoát thân khỏi zombie, vừa phát hiện ra lực lượng chính phủ không đến để giải cứu mà đang bắn hạ mọi nhân chứng và triển khai chất nổ san phẳng toàn bộ khu vực.

### Phương thức phân phối nội dung

- **Nhật ký rơi vãi (Scattered Notes):** 6 mẩu ghi chú rải rác qua 3 stage (mỗi mẩu chỉ dài 2-3 câu ngắn gọn).
- **Bộ đàm radio (Radio Chatter):** Nghe lén tần số vô tuyến của lực lượng dọn dẹp để biết thời gian đếm ngược bị đánh bom.
- **Lời tự thoại (Barks):** Dòng chữ nhỏ hiện trên đầu nhân vật khi nhìn thấy cảnh tượng kinh hoàng (ví dụ: *"Cổng chính bị sập rồi... mình phải tìm đường vòng qua khu y tế"*).

## Acceptance Criteria

1. Người chơi có thể bấm nút bỏ qua (Skip) ngay lập tức mọi đoạn đọc tài liệu nhật ký.
2. Không có bất kỳ đoạn cutscene nào khóa cứng quyền điều khiển của người chơi quá 3 giây.
