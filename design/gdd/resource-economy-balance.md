# Resource Economy and Balance

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: Tension Without Helplessness; First-Game Scope Discipline

## Summary

Resource Economy and Balance xác lập biểu đồ cân bằng độ khan hiếm tài nguyên, chi phí nâng cấp súng, tỉ lệ tiêu thụ đạn dược và hồi phục qua 3 màn chơi nhằm duy trì nhịp độ sinh tồn căng thẳng nhưng công bằng.

> **Quick reference** — Layer: `Core` · Priority: `MVP` · Key deps: `Item and Recipe Database`, `Loot and Pickup Flow`

## Overview

Trọng tâm của game là sự thỏa mãn khi nâng cấp súng. Nếu tài nguyên quá dư dả, người chơi không thấy giá trị của việc tiết kiệm; nếu quá thiếu thốn, người chơi rơi vào cảm giác bất lực. Hệ thống kinh tế phân bổ tài nguyên theo hình sin: thiếu thốn ở đầu màn, tích lũy ở giữa màn và bùng nổ hỏa lực ở cuối màn.

## Detailed Design

### Phân bổ tài nguyên theo 3 Stage

1. **Stage 1 (Outbreak Zone):**
   - Đạn súng lục dồi dào (~80-120 viên tích lũy).
   - Phế liệu đủ để người chơi thực hiện 1-2 lần nâng cấp súng đầu tiên (Pistol Tier 2, Shotgun mở khóa).
   - Máu: 2-3 bình nhỏ.
2. **Stage 2 (Escalation Zone):**
   - Đạn Pistol giảm hiệu quả do zombie đông; cung cấp đạn Shotgun và SMG.
   - Phế liệu và linh kiện rải rác ở các phòng ngách có khóa để khuyến khích khám phá.
   - Áp lực sinh tồn tăng cao: zombie gây nhiều sát thương hơn, buộc người chơi tính toán từng phát bắn.
3. **Stage 3 (Final Escape & Giant Boss):**
   - Cung cấp đạn Rifle và đạn Heavy trước cửa vào phòng Boss.
   - Thưởng lượng lớn phế liệu cuối cùng để tối đa hóa cấp độ vũ khí (Tier 3 / Master upgrade).

### Công thức chi phí nâng cấp súng (Upgrade Cost Curve)

- **Tier 1 -> Tier 2:** 10x `mat.scrap_metal` + 1x Linh kiện cơ bản (`part.*`).
- **Tier 2 -> Tier 3:** 25x `mat.scrap_metal` + 2x `mat.gunpowder` + 1x Linh kiện cao cấp.

## Acceptance Criteria

1. Người chơi chơi chuẩn xác không bao giờ bị soft-lock vì hết sạch đạn ở cả 3 stage.
2. Số lượng tài nguyên thu thập đủ cho người chơi max-upgrade ít nhất 1 khẩu súng chính và nâng cấp vừa phải khẩu thứ hai khi tới Boss cuối.
