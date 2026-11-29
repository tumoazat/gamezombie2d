# Audio and Music Direction

> **Status**: Designed
> **Author**: User + Antigravity
> **Last Updated**: 2026-11-27
> **Last Verified**: 2026-11-27
> **Implements Pillar**: Tension Without Helplessness

## Summary

Audio and Music Direction thiết lập thiết kế âm thanh (SFX) cho vũ khí, zombie, môi trường kinh dị và các bản nhạc nền (BGM) biến chuyển theo cường độ nguy hiểm.

> **Quick reference** — Layer: `Presentation` · Priority: `Vertical Slice` · Key deps: `Combat and Shooting`, `Enemy AI: Zombies`

## Overview

Âm thanh là 50% trải nghiệm của thể loại kinh dị sinh tồn. Tiếng bước chân lê lết của zombie từ trong bóng tối, tiếng vỏ đạn rớt leng keng, và tiếng gầm rú rợn người của quái vật tạo nên bầu không khí nghẹt thở.

## Detailed Design

### Bảng phân loại âm thanh (Audio Cue Spec)

1. **Vũ khí & Chiến đấu:**
   - Mỗi khẩu súng có 3 lớp âm thanh: Tiếng nổ đanh gọn ở đầu nòng (Punch), tiếng cơ khí trượt khóa nòng (Mechanical click) và tiếng vang môi trường phòng kín (Reverb).
   - Âm thanh nạp đạn (Reload SFX) rõ ràng từng động tác: mở băng, rút băng cũ, đút băng mới, kéo quy lát.
2. **Zombie & Quái vật:**
   - Tiếng rên rỉ (Groan) ngẫu nhiên để người chơi phán đoán vị trí kẻ địch ngoài màn hình.
   - Tiếng gầm thét tấn công (Attack scream) đóng vai trò tín hiệu cảnh báo (Audio Telegraph) trước khi zombie ra đòn 0.5s.
3. **Âm nhạc theo lớp tương tác (Adaptive Music):**
   - *Khám phá (Ambient Layer):* Giai điệu piano rời rạc, tiếng gió rít, tiếng giọt nước nhỏ tạo cảm giác cô độc rợn ngợp.
   - *Chiến đấu (Combat Layer):* Nhịp trống bass dồn dập hòa cùng synthesizer u tối khi bị zombie phát hiện.
   - *Phòng an toàn (Safe Room Theme):* Bản nhạc êm dịu, ấm áp mang lại sự thư giãn tuyệt đối cho người chơi sau những giây phút sinh tử.

## Acceptance Criteria

1. Mọi tiếng súng đều có độ trễ âm thanh dưới 30ms so với khung hình nổ súng.
2. Âm thanh zombie hỗ trợ hiệu ứng âm thanh vòm 2D (Stereo Panning) theo vị trí tương quan với người chơi.
3. Chuyển đổi mượt mà giữa nhạc khám phá và nhạc chiến đấu.
