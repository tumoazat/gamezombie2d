# Combat and Shooting

> **Status**: Designed
> **Author**: User + Codex
> **Last Updated**: 2026-08-16
> **Implements Pillar**: Gun Building Is The Fun; Tension Without Helplessness

## Overview

Combat and Shooting là hệ thống trung tâm tạo ra cảm giác phấn khích khi người chơi tự tay tiêu diệt zombie, kiểm soát đạn và biến một khẩu súng yếu thành vũ khí mạnh qua nâng cấp. Hệ thống phải giữ sự căng thẳng của Resident Evil ở đầu màn, sau đó tăng dần đến cảm giác bùng nổ khi người chơi làm chủ chiến trường, nhưng không biến việc bắn thành thao tác tự động.

## Player Fantasy

Người chơi cảm thấy từng phát bắn là do chính mình quyết định: tự ngắm, tự chọn mục tiêu, tự kiểm soát khoảng cách và tự chịu trách nhiệm khi hết đạn. Một khẩu súng ban đầu còn yếu và thiếu ổn định, nhưng qua việc nhặt vật liệu, craft và nâng cấp, nó dần trở thành vũ khí đặc trưng của nhân vật. Khoảnh khắc phấn khích nhất là khi người chơi dùng đúng loại đạn, đúng khoảng cách và đúng nâng cấp để phá tan một đợt zombie hoặc làm lộ điểm yếu của boss.

Trải nghiệm gồm ba giai đoạn:

- Đầu màn: đạn khan hiếm, phải chọn mục tiêu.
- Giữa màn: thử nghiệm vũ khí, nâng cấp và tạo chuỗi tiêu diệt.
- Cuối màn: sức mạnh bùng nổ, đối đầu swarm, boss và lính chính phủ.

## Detailed Design

### Core Rules

- Người chơi ngắm thủ công theo hướng chuột, cần analog hoặc touch.
- Không tự động khóa mục tiêu; aim assist nhẹ chỉ hỗ trợ khi dùng analog hoặc touch.
- Có thể vừa di chuyển vừa ngắm và bắn.
- Chỉ bắn khi vũ khí đã sẵn sàng, còn đạn và không bị khóa bởi trạng thái `Reloading`, `Hurt` hoặc `Dead`.
- Mỗi vũ khí có nhịp bắn, độ giật, tầm hiệu quả, độ chính xác và kiểu đạn riêng.
- Sát thương được tính theo vùng trúng: thân, đầu và điểm yếu đặc biệt.
- Headshot gây sát thương cao hơn nhưng không phải kẻ địch nào cũng chết ngay.
- Một số đòn đánh có thể gây stagger hoặc đẩy lùi, nhưng boss có kháng stagger riêng.
- Đạn có thể là projectile hoặc hitscan tùy loại vũ khí.
- Né có thể hủy chuỗi bắn hiện tại để ưu tiên sống sót.
- Nạp đạn là hành động có rủi ro; người chơi phải chọn thời điểm nạp giữa các đợt zombie.
- Nâng cấp súng tăng sức mạnh và mở phong cách chơi mới, nhưng không được xóa hoàn toàn áp lực đạn, vị trí hoặc khoảng cách.
- Tiêu diệt nhanh nhiều zombie có thể tạo chuỗi tiêu diệt để tăng cảm giác bùng nổ, nhưng không thay thế kỹ năng ngắm và né.

### Weapon Categories

- **Pistol:** vũ khí khởi đầu, đạn dễ kiếm, chính xác, sát thương thấp nhưng đáng tin cậy.
- **Shotgun:** tầm gần, sát thương diện rộng, đẩy lùi zombie; phù hợp thoát khỏi bị bao vây.
- **SMG:** tốc độ bắn cao, tạo chuỗi tiêu diệt nhanh nhưng giật mạnh và tốn đạn.
- **Rifle:** tầm xa, sát thương cao, chính xác; phù hợp bắn điểm yếu và lính chính phủ.
- **Heavy Weapon đặc biệt:** rocket launcher hoặc grenade launcher, chỉ xuất hiện giới hạn ở cuối màn hoặc boss để tạo cảm giác quyền năng.

Mỗi nhóm có hướng nâng cấp riêng:

- Pistol: chính xác và critical.
- Shotgun: số pellet, độ rộng và stagger.
- SMG: tốc độ bắn và ổn định.
- Rifle: sát thương điểm yếu và xuyên mục tiêu.
- Heavy Weapon: diện rộng và sát thương boss.

Giới hạn MVP: tối đa **4 vũ khí chính và 1 vũ khí đặc biệt**, tránh biến hệ thống craft và cân bằng thành quá lớn.

### Damage and Hit Resolution

- Mỗi phát bắn xác định mục tiêu đầu tiên trúng trên đường đạn hoặc vùng va chạm.
- Sát thương cơ bản lấy từ dữ liệu vũ khí, sau đó áp dụng hệ số vùng trúng và kháng của mục tiêu.
- Vùng thân dùng hệ số `1.0`.
- Vùng đầu dùng hệ số `1.5`, có thể tăng bằng nâng cấp critical.
- Điểm yếu đặc biệt của boss dùng hệ số riêng, được hiển thị rõ bằng hiệu ứng hit và màu sát thương.
- Zombie thường có thể bị stagger khi nhận đủ sát thương trong một khoảng thời gian ngắn.
- Zombie đặc biệt và lính chính phủ có ngưỡng stagger cao hơn hoặc miễn stagger với một số đòn.
- Boss không bị khóa cứng bởi stagger; chỉ có thể bị gián đoạn ở các phase được thiết kế.
- Đạn shotgun có thể trúng nhiều mục tiêu và nhiều pellet, nhưng tổng sát thương phải bị giới hạn theo khoảng cách.
- Đạn xuyên chỉ áp dụng cho Rifle hoặc nâng cấp đặc biệt, với sát thương giảm sau mỗi mục tiêu.
- Sát thương không được xuyên tường nếu vũ khí không có thuộc tính xuyên vật cản.
- Không có friendly fire trong MVP.
- Mỗi lần trúng đòn phải phát ra phản hồi đủ rõ: hit flash, âm thanh, số sát thương tùy chọn và phản ứng animation.

### Ammunition and Reloading

- Mỗi vũ khí sử dụng một loại đạn riêng: handgun, shotgun shell, SMG round, rifle round và heavy ammo.
- Đạn được chia thành `MagazineAmmo` và `ReserveAmmo`.
- Người chơi phải chủ động nạp đạn; không tự động nạp khi băng đạn cạn.
- Pistol, SMG và Rifle nạp theo cả băng.
- Shotgun nạp từng viên để tạo quyết định: tiếp tục nạp hay bắn ngay viên đang có.
- Có thể né để hủy nạp đạn; số đạn đã nạp vẫn được giữ lại.
- Không thể bắn trong lúc nạp đạn.
- Đạn nhặt được có highlight theo màu loại đạn và chỉ hiện biểu tượng khi ở trong vùng tương tác.
- Đạn thường xuất hiện theo từng đợt nhỏ; không cho phép tích trữ vô hạn dễ dàng.
- Craft đạn chỉ thực hiện tại bàn craft hoặc safe room, với vật liệu giới hạn.
- Heavy ammo rất hiếm và ưu tiên dành cho boss hoặc đợt zombie lớn.
- Khi hết cả đạn trong băng và kho dự trữ, vũ khí chuyển sang trạng thái `Empty` và UI cảnh báo rõ.
- Nạp đạn có âm thanh, animation và thời gian đủ dài để tạo rủi ro nhưng không gây khó chịu.

### Interactions with Other Systems

- **Player Controller:** cung cấp hướng ngắm, lệnh bắn, nạp đạn, đổi vũ khí và trạng thái né.
- **Weapon Data:** cung cấp chỉ số vũ khí, loại đạn, fire mode, sát thương, độ giật và nâng cấp.
- **Health/Damage:** nhận kết quả trúng đòn, áp dụng sát thương, stagger, critical và điểm yếu.
- **Zombie AI:** cung cấp mục tiêu, trạng thái bị stagger, phản ứng khi trúng đạn và điều kiện chết.
- **Loot & Pickup:** tạo đạn, vật liệu, vũ khí và vật phẩm hồi phục theo tiến trình màn.
- **Inventory:** lưu vũ khí, magazine ammo, reserve ammo và heavy ammo.
- **Crafting:** cho phép chế tạo đạn hoặc nâng cấp tại bàn craft và safe room.
- **Gun Upgrade:** thay đổi chỉ số mà không sửa trực tiếp logic bắn.
- **Boss Encounter:** cung cấp phase, điểm yếu, kháng stagger và phần thưởng đặc biệt.
- **Government Cleanup Force:** dùng quy tắc sát thương chung nhưng có giáp, vũ khí và chiến thuật riêng.
- **Stage Flow:** điều chỉnh mật độ zombie, nguồn đạn, vũ khí mở khóa và các đợt chiến đấu.
- **UI/HUD:** hiển thị crosshair, đạn, nạp đạn, loại vũ khí, hit marker, critical và cảnh báo hết đạn.
- **VFX/Audio:** phản hồi muzzle flash, impact, hit-stop, tiếng súng, nạp đạn và tiêu diệt.
- **Save/Checkpoint:** lưu vũ khí đang dùng, kho đạn và nâng cấp theo quy tắc checkpoint.

Nguyên tắc phụ thuộc: Combat and Shooting xử lý hành vi bắn và tính kết quả hit; không tự sở hữu logic inventory, health, loot hoặc phần thưởng.

## Formulas

```text
FinalDamage =
    BaseDamage
    x HitZoneMultiplier
    x CriticalMultiplier
    x UpgradeMultiplier
    x (1 - TargetResistance)

DistanceFalloff =
    Clamp01((Distance - OptimalRange) / (MaxRange - OptimalRange))

DamageAfterFalloff =
    FinalDamage x (1 - DistanceFalloff x FalloffStrength)

FireInterval = 60 / RateOfFireRPM

StaggerPoints =
    DamageAfterFalloff x StaggerCoefficient

CanStagger =
    StaggerPoints >= Target.StaggerThreshold
```

Hệ số MVP ban đầu:

- Thân: `HitZoneMultiplier = 1.0`
- Đầu: `HitZoneMultiplier = 1.5`
- Điểm yếu boss: `HitZoneMultiplier = 2.0`
- Critical cơ bản: `CriticalMultiplier = 1.5`
- Kháng mục tiêu: `0.0` đến `0.75`
- Sát thương xuyên mục tiêu: giảm `35%` sau mỗi mục tiêu
- Shotgun: mỗi pellet tính hit riêng, nhưng tổng sát thương bị giới hạn theo khoảng cách
- Không cho phép sát thương âm; kết quả cuối luôn tối thiểu là `0`

Các công thức phải đọc từ `WeaponData`, `EnemyData` và `UpgradeData`, không hard-code trong controller hoặc prefab.

## Edge Cases

- Nếu tâm ngắm nằm ngoài bản đồ hoặc không có mục tiêu, phát đạn vẫn đi theo hướng ngắm hợp lệ gần nhất.
- Nếu nhiều mục tiêu nằm trên cùng đường đạn, chỉ mục tiêu đầu tiên nhận sát thương trừ khi vũ khí có thuộc tính xuyên.
- Đạn không xuyên tường hoặc vật cản nếu không có nâng cấp xuyên đặc biệt.
- Nếu shotgun bắn ở khoảng cách quá gần, sát thương vẫn bị giới hạn để tránh hạ boss ngoài dự kiến.
- Nếu nạp đạn bị ngắt bởi né, sát thương hoặc đổi trạng thái, số đạn đã nạp vẫn được giữ.
- Nếu đổi vũ khí khi đang nạp đạn, vũ khí mới chỉ được kích hoạt sau khi animation bị hủy an toàn.
- Nếu bắn đúng thời điểm boss đổi phase, hit được xử lý theo phase tại thời điểm va chạm.
- Nếu boss bị đánh trúng điểm yếu khi đang miễn sát thương, phát bắn tạo phản hồi `Blocked` nhưng không gây damage.
- Nếu một phát bắn giết nhiều zombie, mỗi mục tiêu chỉ phát sinh một lần phần thưởng và một lần tính chuỗi tiêu diệt.
- Nếu mục tiêu chết cùng lúc nhận stagger, trạng thái chết được ưu tiên.
- Nếu nhân vật chết trong lúc bắn, projectile đã rời nòng vẫn được xử lý; không tạo phát bắn mới sau trạng thái `Dead`.
- Nếu hết đạn khi nhấn bắn, phát âm thanh hết đạn và không kích hoạt cooldown bắn.
- Nếu mất input hoặc gamepad ngắt kết nối, không tự động bóp cò hoặc đổi vũ khí.
- Không cho phép phát sinh damage vô hạn do một projectile chạm cùng collider nhiều lần.

## Dependencies

- **Unity Input System:** nhận hướng ngắm, bắn, nạp đạn, đổi vũ khí và aim assist theo thiết bị.
- **Player Controller:** cung cấp vị trí, hướng ngắm, trạng thái né, `Hurt` và `Dead`.
- **Weapon Data:** dữ liệu ScriptableObject cho sát thương, RPM, magazine, tầm bắn, độ giật và loại đạn.
- **Projectile/Hitscan Module:** xử lý đường đạn, va chạm, xuyên mục tiêu và falloff.
- **Health/Damage System:** áp dụng damage, critical, stagger, kháng và điểm yếu.
- **Enemy AI:** cung cấp collider vùng thân/đầu/điểm yếu và phản ứng khi trúng đạn.
- **Inventory:** lưu vũ khí, đạn trong băng, đạn dự trữ và heavy ammo.
- **Loot/Pickup:** sinh và trao đạn, vũ khí, vật liệu hoặc phần thưởng.
- **Crafting:** chế tạo đạn và nâng cấp tại bàn craft hoặc safe room.
- **Gun Upgrade:** áp dụng modifier cho sát thương, RPM, độ chính xác, magazine và xuyên.
- **Boss Encounter:** phase, weakpoint, kháng stagger, miễn sát thương và điều kiện phá phase.
- **Stage Flow:** điều chỉnh nguồn đạn, đợt zombie, vũ khí mở khóa và encounter.
- **UI/HUD:** crosshair, ammo counter, reload, hit marker, critical, weakpoint và empty warning.
- **VFX/Audio:** muzzle flash, tracer, impact, recoil, hit-stop, reload và kill feedback.
- **Save/Checkpoint:** lưu vũ khí, đạn, nâng cấp và trạng thái tiến trình theo checkpoint.

Combat and Shooting chỉ sở hữu logic bắn và hit resolution; dữ liệu và phần thưởng vẫn thuộc module chuyên trách.

## Tuning Knobs

- `BaseDamage`: sát thương cơ bản của vũ khí.
- `RateOfFireRPM`: tốc độ bắn.
- `MagazineSize`: số đạn trong băng.
- `ReserveAmmoCapacity`: lượng đạn dự trữ tối đa.
- `ReloadDuration`: thời gian nạp đạn.
- `ProjectileSpeed`: tốc độ projectile.
- `MaxRange` và `OptimalRange`: tầm hiệu quả và tầm tối đa.
- `FalloffStrength`: mức giảm sát thương theo khoảng cách.
- `SpreadAngle`: độ tản đạn.
- `RecoilAmount`: độ giật mỗi phát.
- `RecoilRecovery`: tốc độ hồi tâm ngắm.
- `CriticalChance`: tỷ lệ critical.
- `CriticalMultiplier`: hệ số critical.
- `StaggerCoefficient`: lượng stagger tạo ra.
- `PenetrationCount`: số mục tiêu có thể xuyên.
- `PenetrationDamageLoss`: sát thương mất sau mỗi mục tiêu.
- `AimAssistStrength`: mức hỗ trợ aim cho analog/touch.
- `HitStopDuration`: thời gian dừng hình khi hit mạnh.
- `AmmoDropRate`: tỷ lệ rơi đạn.
- `HeavyAmmoLimit`: giới hạn heavy ammo trong một màn.
- `KillChainWindow`: thời gian duy trì chuỗi tiêu diệt.
- `KillChainRewardMultiplier`: hệ số phần thưởng chuỗi tiêu diệt.

Chia nhóm cân bằng:

- **Feel:** recoil, spread, projectile speed, hit-stop.
- **Power:** damage, RPM, critical, penetration.
- **Pressure:** magazine, reload, reserve ammo, drop rate.
- **Accessibility:** aim assist và tín hiệu hit.

## Visual/Audio Requirements

- Mỗi loại súng có silhouette, màu muzzle flash và hiệu ứng bắn riêng.
- Pistol dùng flash nhỏ, recoil nhẹ và âm thanh sắc gọn.
- Shotgun dùng flash lớn, nhiều pellet tracer và hit effect mạnh.
- SMG có flash liên tục, vỏ đạn rơi nhanh và recoil tăng dần khi giữ cò.
- Rifle có flash ngắn, tracer rõ và hit-stop mạnh khi bắn trúng headshot hoặc điểm yếu.
- Heavy Weapon có hiệu ứng nổ lớn nhưng vẫn giữ vùng sát thương dễ đọc.
- Đạn projectile phải có tracer hoặc glow pixel ngắn để người chơi biết hướng bắn.
- Đạn hitscan dùng muzzle flash, impact effect và hit marker để xác nhận trúng mục tiêu.
- Hit marker khác màu cho thân, headshot, critical, weakpoint và blocked.
- Kẻ địch bị trúng đạn có flash ngắn, animation phản ứng và decal/particle vừa đủ.
- Recoil thể hiện qua giật súng, lệch crosshair nhẹ và rung màn hình có giới hạn.
- Hit-stop chỉ dùng rất ngắn cho headshot, critical, weakpoint hoặc kill mạnh.
- Âm thanh súng phải khác biệt rõ giữa pistol, shotgun, SMG, rifle và heavy weapon.
- Có âm thanh riêng cho bắn, hết đạn, nạp đạn, đổi vũ khí, hit, critical, kill và stagger.
- Boss weakpoint và phase break có hiệu ứng âm thanh/hình ảnh nổi bật hơn hit thường.
- Không dùng flash, shake hoặc particle quá lớn làm che zombie và vùng nguy hiểm.

Nguyên tắc: mỗi phát bắn phải cho người chơi biết đã bắn gì, trúng đâu và tạo ra kết quả gì.

## UI Requirements

- Crosshair hiển thị hướng ngắm, độ tản đạn và trạng thái có thể bắn.
- Crosshair đổi màu khi trỏ vào zombie, điểm yếu, vật cản hoặc mục tiêu ngoài tầm.
- Hit marker riêng cho trúng thân, headshot, critical, weakpoint và blocked.
- Góc dưới phải hiển thị vũ khí đang dùng, đạn trong băng và đạn dự trữ.
- Khi đang nạp, hiển thị vòng tiến trình và tên hành động `Reloading`.
- Khi hết đạn, số đạn chuyển màu đỏ và hiện cảnh báo `Empty`.
- Khi đổi vũ khí, hiển thị tên súng, biểu tượng và loại đạn trong thời gian ngắn.
- Thanh nhỏ hoặc biểu tượng cho biết vũ khí đang có modifier nâng cấp nào.
- Heavy Weapon có thanh đạn riêng và cảnh báo khi gần hết.
- Chuỗi tiêu diệt hiển thị ở vị trí không che crosshair hoặc vùng boss.
- Khi bắn trúng điểm yếu boss, hiển thị tên điểm yếu hoặc phản hồi rõ trong thời gian ngắn.
- Aim assist cho analog/touch thể hiện bằng vòng hỗ trợ nhẹ, không tự khóa mục tiêu.
- Các thông tin combat quan trọng vẫn hiển thị rõ khi có hàng trăm zombie.
- Không dùng màu đỏ duy nhất để truyền đạt thông tin; kết hợp biểu tượng, âm thanh và animation.

Nguyên tắc: người chơi luôn biết mình đang dùng súng gì, còn bao nhiêu đạn, có thể bắn chưa và phát bắn vừa rồi có hiệu quả không.

## Acceptance Criteria

- Người chơi ngắm thủ công bằng chuột và gamepad; aim assist nhẹ hoạt động đúng cho analog/touch.
- Có thể vừa di chuyển vừa ngắm và bắn.
- Pistol, Shotgun, SMG và Rifle có hành vi, âm thanh và cảm giác khác nhau.
- Heavy Weapon hoạt động với lượng đạn giới hạn.
- Bắn đúng mục tiêu, vùng thân, đầu và điểm yếu boss.
- Công thức sát thương áp dụng đúng critical, kháng, falloff và nâng cấp.
- Shotgun xử lý nhiều pellet và không vượt giới hạn sát thương thiết kế.
- Projectile xuyên mục tiêu đúng số lần và giảm sát thương sau mỗi lần xuyên.
- Nạp đạn đúng theo từng loại vũ khí; Shotgun nạp từng viên.
- Né có thể hủy nạp đạn và giữ lại số đạn đã nạp.
- Hết đạn không tạo phát bắn giả hoặc cooldown sai.
- Zombie thường phản ứng stagger; boss xử lý stagger và weakpoint theo phase.
- Mỗi hit tạo phản hồi rõ bằng hit marker, VFX, audio hoặc animation.
- UI hiển thị chính xác vũ khí, magazine ammo, reserve ammo, reload và empty warning.
- Kill chain không tạo phần thưởng hoặc damage trùng lặp.
- Không phát sinh damage vô hạn từ một projectile.
- Combat đạt mục tiêu 60 FPS trong prototype với số lượng zombie MVP.
- Có NUnit test cho damage formula, hit zone, reload, penetration, ammo và fire interval.

## Open Questions

- **Số slot vũ khí:** 2 slot vũ khí chính và 1 slot Heavy Weapon.
- **Kiểu đường đạn:** Pistol, SMG và Rifle dùng hitscan; Shotgun dùng nhiều pellet hitscan; Heavy Weapon dùng projectile.
- **Kill Chain:** chỉ tăng multiplier điểm thưởng và hiệu ứng bùng nổ, không tăng sát thương để tránh snowball quá mạnh.
- **Craft đạn:** MVP chỉ craft handgun ammo và shotgun shell tại safe room; các loại đạn khác chủ yếu nhặt trong màn.
- **Đổi vũ khí:** đổi tức thời khi không bắn hoặc nạp đạn, nhưng có animation ngắn để tạo cảm giác nặng tay.
