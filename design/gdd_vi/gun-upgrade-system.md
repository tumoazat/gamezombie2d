# Gun Upgrade System

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: Gun Building Is The Fun

## Summary

Hệ thống Gun Upgrade System cho phép người chơi sử dụng phế liệu (`mat.scrap_metal`) và các linh kiện vũ khí (`part.*`) thu thập được để tùy biến nâng cấp các khẩu súng (Pistol, Shotgun, SMG, Rifle) theo các nhánh chiến thuật khác nhau tại Bàn cơ khí (Workbench).

> **Quick reference** — Layer: `Feature` · Priority: `MVP` · Key deps: `Item and Recipe Database`, `Inventory and Equipment`, `Combat and Shooting`

## Overview

Gun Building là trụ cột trải nghiệm cốt lõi (#1 Pillar). Nâng cấp trong game không chỉ đơn thuần là cộng 5% sát thương vô hình, mà thay đổi trực tiếp cảm giác bắn (Game Feel), âm thanh tiếng súng nổ, diện mạo súng và mở ra thuộc tính đặc biệt (như bắn xuyên, tăng pellet đạn shotgun, mở rộng băng đạn).

## Detailed Design

### Cây nâng cấp vũ khí (MVP)

Mỗi khẩu súng hỗ trợ 3 cấp độ (Tier 1 -> Tier 2 -> Tier 3):

1. **Pistol (Vũ khí khởi đầu):**
   - *Tier 1 (Base):* Sát thương 15, Băng đạn 10, Nhịp bắn 2.5 phát/s.
   - *Tier 2 (Extended Mag & Heavy Spring):* Sát thương 20, Băng đạn 16, Độ giật giảm 20%.
   - *Tier 3 (Precision Match):* Sát thương 28, Tỉ lệ chí mạng (Headshot multiplier) tăng từ 1.5x lên 2.2x, phát đạn có ánh sáng xanh laser.
2. **Shotgun (Vũ khí càn quét tầm gần):**
   - *Tier 1 (Base):* 6 pellets, sát thương 10/pellet, băng đạn 4 viên, nạp từng viên.
   - *Tier 2 (Choke & Stock):* 8 pellets, góc tỏa hẹp hơn 30%, lực stagger đẩy lùi zombie tăng gấp đôi.
   - *Tier 3 (Trench Sweeper):* Băng đạn 6 viên, tăng tốc độ nạp đạn 40%, gây sát thương lan diện rộng khi bắn tầm cực gần.
3. **SMG (Vũ khí xả đạn nhanh):**
   - *Tier 1 (Base):* Băng 25 viên, nhịp bắn 10 phát/s, độ giật cao.
   - *Tier 2 (Compensator):* Băng 35 viên, độ giật giảm 35%, tăng độ chụm đạn.
   - *Tier 3 (Overclocked Receiver):* Nhịp bắn 14 phát/s, tích lũy điểm stagger liên tục lên các mục tiêu lớn (Boss / Tank).
4. **Rifle (Súng trường bắn tỉa / xuyên thấu):**
   - *Tier 1 (Base):* Băng 10 viên, sát thương 45, tầm xa.
   - *Tier 2 (Armor Piercing Barrel):* Xuyên qua 1 zombie thường (gây 70% sát thương lên mục tiêu thứ 2).
   - *Tier 3 (High Caliber Rail):* Xuyên qua tối đa 3 zombie, tăng 50% sát thương lên điểm yếu phát sáng của Boss.

### Quy tắc tương tác tại Workbench

- Người chơi tiếp cận Bàn cơ khí và bấm phím Tương tác `[E]`.
- Giao diện Upgrade mở ra hiển thị khẩu súng đang chọn, các chỉ số trước/sau nâng cấp và lượng nguyên liệu cần có.
- Bấm "Upgrade": Nếu đủ nguyên liệu, phát âm thanh cơ khí kim loại thỏa mãn (`SFX_Upgrade_Success`), tiêu hao nguyên liệu trong túi và cập nhật ngay thông số súng.

## Acceptance Criteria

1. Nâng cấp súng áp dụng tức thì vào các thông số trong `CombatService`.
2. Không thể nâng cấp vượt quá cấp tối đa (Tier 3) trong bản MVP.
3. Âm thanh và hiệu ứng đạn thay đổi tương ứng theo từng cấp độ súng.
