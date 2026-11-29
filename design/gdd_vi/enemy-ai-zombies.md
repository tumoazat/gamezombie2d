# Enemy AI: Zombies

> **Status**: In Design
> **Author**: User + Codex
> **Last Updated**: 2026-08-16
> **Implements Pillar**: Tension Without Helplessness; First-Game Scope Discipline

## Overview

Enemy AI: Zombies điều khiển cách zombie phát hiện, truy đuổi, giữ khoảng cách, bao vây, tấn công và phản ứng khi bị bắn trong không gian top-down. Hệ thống tồn tại để tạo áp lực đông dần nhưng vẫn công bằng: hành vi và đòn đánh phải dễ đọc, người chơi luôn có cơ hội thoát bằng di chuyển hoặc né, trong khi số lượng zombie đủ lớn để tạo cảm giác chuyển từ sinh tồn căng thẳng sang quét đám đông. MVP chỉ dùng ba loại zombie đơn giản và ưu tiên hiệu năng 60 FPS; lựa chọn kỹ thuật navigation sẽ được quyết định trong một ADR riêng trước khi triển khai.

## Player Fantasy

Người chơi phải cảm thấy bị áp đảo nhưng không bất lực. Zombie tạo thành một đám đông nguy hiểm có thể đọc được: zombie chậm thu hẹp không gian, zombie nhanh ép phản ứng tức thời, còn zombie chống chịu buộc người chơi đổi vị trí hoặc ưu tiên mục tiêu. Khoảnh khắc cốt lõi là khi vòng vây sắp khép lại, người chơi bắn stagger một zombie để mở đường rồi né thoát bằng kỹ năng. Qua nâng cấp súng và hiểu hành vi kẻ địch, cảm giác dần chuyển từ con mồi dè sẻn từng viên đạn thành thợ săn có thể phá đội hình zombie và làm chủ hỗn loạn.

## Detailed Design

### Core Rules

Enemy AI: Zombies dùng chung một bộ luật hành vi cho toàn bộ zombie thường; từng loại zombie khác nhau bằng dữ liệu tốc độ, máu, khả năng stagger, cách tiếp cận và thời gian hồi sau đòn. MVP chỉ có ba vai trò: zombie chậm, zombie nhanh và zombie chống chịu.

- Zombie phát hiện người chơi qua khoảng cách, tầm nhìn, hoặc khi nhận sát thương. MVP không có stealth hay thính giác phức tạp.
- Sau khi phát hiện, zombie luôn đi qua nhịp `Alert` ngắn trước khi truy đuổi để người chơi đọc được mối nguy.
- Hành vi bao vây dùng các pressure sector quanh người chơi; quyền tấn công dùng attack token riêng.
- Khởi điểm chỉ tối đa 2 zombie được ở trạng thái `Telegraph` hoặc `Attack` cùng lúc, và tối đa 1 zombie nhanh được giữ attack token.
- Hệ thống luôn cố giữ một cung thoát động khoảng 60-90 độ quanh người chơi. Khi người chơi bị ép sát tường hoặc góc hẹp, AI phải giảm áp lực để tránh khóa cứng.
- Mỗi đòn đánh tuân theo chuỗi `Telegraph -> Active -> Recovery`, chỉ gây sát thương một lần và bị hạn chế đổi hướng sau khi đã commit.
- Zombie ngoài camera không được bắt đầu tấn công. Zombie mới xuất hiện hoặc vừa vào vùng combat phải được nhìn thấy ít nhất 0.75 giây trước khi có quyền đánh.
- Zombie không có attack token chỉ được tiếp cận, đổi góc, giữ hàng sau hoặc tạo áp lực nền; chúng không được tạo "bức tường sống" chặn kín người chơi.
- Zombie-zombie dùng tách mềm để giảm chồng hình. Collision giữa zombie không được truyền lực đẩy sang người chơi. Xác zombie sau khi chết phải bỏ collision chặn đường.
- `Death` có ưu tiên cao nhất. `Stagger` ngắt `Chase`, `Approach` và `Telegraph`; cách xử lý đòn đã vào pha `Active` sẽ được khóa trong Health/Damage GDD.
- AI không bí mật tăng tốc chỉ để bắt kịp người chơi. Độ khó tăng bằng mật độ, đội hình, nhịp tấn công và phối hợp vai trò.
- Zombie xa camera giảm tần suất ra quyết định; zombie quá xa chuyển sang ngủ. Giới hạn active zombie là tuning knob và phải được xác nhận bằng profiler.

Ba vai trò MVP:

- Zombie chậm: áp lực nền, máu thấp đến trung bình, dễ stagger, chủ yếu tiếp cận trực diện để thu hẹp không gian.
- Zombie nhanh: máu thấp, tốc độ cao, ưu tiên đánh lệch góc, dùng lunge có khóa hướng và recovery dài khi hụt.
- Zombie chống chịu: tốc độ thấp, nhiều máu, kháng stagger nhưng không miễn stagger, dùng đòn nặng có telegraph dài.

### States and Transitions

Zombie dùng hai lớp trạng thái: simulation state để quản lý hiệu năng, và behavior state để quản lý hành vi chiến đấu.

Simulation states:

- `Full`: Zombie gần camera/người chơi, cập nhật di chuyển và quyết định đầy đủ.
- `Throttled`: Zombie còn liên quan nhưng xa combat, giảm tần suất quyết định.
- `Sleeping`: Zombie quá xa hoặc chưa cần mô phỏng, không pathfind/attack.
- `Dead`: Zombie đã chết, bỏ collision chặn đường và chờ despawn/loot.

Behavior states:

- `Idle`: Đứng chờ hoặc tuần tra ngắn trong khu vực spawn.
- `Alert`: Đã phát hiện người chơi, có nhịp báo hiệu ngắn trước khi truy đuổi.
- `Chase`: Di chuyển về phía người chơi hoặc vị trí cuối đã biết.
- `Approach`: Vào khoảng cách áp lực nhưng chưa được quyền đánh.
- `Pressure/Reposition`: Giữ hoặc đổi pressure sector để bao vây mà không khóa kín đường thoát.
- `Telegraph`: Có attack token, chuẩn bị đòn đánh bằng animation/âm thanh rõ ràng.
- `Active`: Đòn đánh đang có hit window, chỉ gây sát thương một lần.
- `Recovery`: Kết thúc đòn, tạm không được xin attack token mới.
- `Stagger`: Bị ngắt nhịp do sát thương hoặc hiệu ứng vũ khí.
- `Death`: Chết, dừng hành vi, bỏ threat và xử lý rơi loot nếu có.

Transitions chính:

- `Idle -> Alert`: Khi người chơi vào vùng phát hiện, line-of-sight hợp lệ, hoặc zombie nhận sát thương.
- `Alert -> Chase`: Khi hết thời gian alert.
- `Chase -> Approach`: Khi zombie đủ gần để tham gia vòng áp lực.
- `Approach -> Pressure/Reposition`: Khi sector hiện tại không phù hợp, bị đông zombie, hoặc cần giữ lối thoát cho người chơi.
- `Pressure/Reposition -> Telegraph`: Khi có attack token, người chơi trong tầm, zombie đang trong camera, và đã visible ít nhất 0.75 giây.
- `Telegraph -> Active`: Khi hết thời gian báo đòn và mục tiêu vẫn hợp lệ.
- `Active -> Recovery`: Khi hit window kết thúc, dù đánh trúng hay hụt.
- `Recovery -> Chase` hoặc `Recovery -> Reposition`: Khi hết recovery.
- `Any non-Death state -> Stagger`: Khi nhận đủ stagger từ Combat/Damage.
- `Stagger -> Chase` hoặc `Stagger -> Reposition`: Khi hết stagger.
- `Any state -> Death`: Khi HP về 0.

### Interactions with Other Systems

Enemy AI: Zombies cần kết nối rõ với các hệ thống lõi để combat không bị đoán mò khi triển khai.

- Player Controller: AI đọc vị trí, hướng nhìn, trạng thái dodge, vùng camera và trạng thái bị kẹt góc của người chơi. AI không điều khiển player, chỉ điều chỉnh áp lực để không khóa cứng đường thoát.
- Combat and Shooting: Zombie nhận sát thương, stagger, knockback nhẹ, head/body/weakpoint hit và thông tin vũ khí gây hit. Combat quyết định damage; AI chỉ phản ứng bằng state transition.
- Health/Damage: HP, death, damage immunity frame nếu có, và quy tắc đòn `Active` đã commit sẽ được khóa ở GDD Health/Damage. Tạm thời AI giả định `Death` luôn thắng mọi state khác.
- Spawning/Waves: Hệ thống spawn cung cấp loại zombie, vị trí spawn, thời điểm kích hoạt và giới hạn số lượng. AI yêu cầu spawn không đặt zombie đánh ngay trong camera mà chưa có thời gian đọc.
- Level/Collision: AI cần dữ liệu tường, cửa, vật cản, corridor hẹp và safe room. Các khu vực hẹp phải cho phép giảm pressure hoặc giới hạn attack token.
- Camera: AI dùng camera bounds để cấm zombie ngoài màn hình bắt đầu attack, đồng thời giảm simulation cho zombie xa camera.
- Animation/VFX/Audio: `Alert`, `Telegraph`, `Active`, `Stagger`, `Death` cần animation hoặc hiệu ứng đọc được. Zombie nhanh và zombie chống chịu phải có silhouette/âm thanh riêng để người chơi nhận biết vai trò.
- Loot/Items: Khi zombie chết, AI phát tín hiệu death/drop candidate cho Loot system. AI không tự quyết định bảng rơi đồ.
- Difficulty/Progression: Độ khó điều chỉnh mật độ, tỉ lệ loại zombie, giới hạn attack token, tốc độ, HP và stagger resistance qua tuning data. AI không tự tăng chỉ số ngoài dữ liệu được cấp.
- Performance/Quality Settings: AI nhận giới hạn active zombie, tick rate và simulation tier theo cấu hình hiệu năng để giữ mục tiêu 60 FPS.

## Formulas

### Attack Token Limit

`maxAttackTokens = baseTokens + encounterBonus`

| Variable | Symbol | Type | Range | Description |
|----------|--------|------|-------|-------------|
| Base token count | `baseTokens` | int | 1-2 | Số zombie thường được phép chuẩn bị/đánh cùng lúc |
| Encounter bonus | `encounterBonus` | int | 0-1 | Bonus cho arena lớn hoặc màn late-game |

Output Range: 1-3 attack tokens. MVP mặc định là 2; không vượt 3 nếu chưa playtest.

### Escape Arc Pressure

`escapeArcDegrees = baseEscapeArc - pressurePenalty + wallSafetyBonus`

| Variable | Symbol | Type | Range | Description |
|----------|--------|------|-------|-------------|
| Base escape arc | `baseEscapeArc` | float | 60-90 | Góc thoát tối thiểu quanh người chơi |
| Pressure penalty | `pressurePenalty` | float | 0-20 | Giảm nhẹ khi encounter muốn căng hơn |
| Wall safety bonus | `wallSafetyBonus` | float | 0-30 | Tăng góc thoát khi player sát tường/góc hẹp |

Output Range: 60-100 degrees. Không được thấp hơn 60 trong MVP.

### Simulation Tick Rate

`tickRate = tierTickRate * qualityMultiplier`

| Variable | Symbol | Type | Range | Description |
|----------|--------|------|-------|-------------|
| Tier tick rate | `tierTickRate` | float | 1-15 Hz | `Full` 10-15Hz, `Throttled` 3-5Hz, `Sleeping` 0-1Hz |
| Quality multiplier | `qualityMultiplier` | float | 0.5-1.0 | Giảm trên máy yếu/mobile |

Output Range: 0-15Hz. Movement có thể vẫn cập nhật mượt hơn decision tick nếu cần.

### Stagger Trigger

`staggerScore += weaponStagger * hitZoneMultiplier`

| Variable | Symbol | Type | Range | Description |
|----------|--------|------|-------|-------------|
| Weapon stagger | `weaponStagger` | float | 0-100 | Stagger do vũ khí cung cấp |
| Hit zone multiplier | `hitZoneMultiplier` | float | 0.5-1.5 | Body thấp hơn, head/weakpoint cao hơn |
| Stagger threshold | `staggerThreshold` | float | 50-200 | Ngưỡng theo loại zombie |

Output Range: 0-150 mỗi hit. Khi `staggerScore >= staggerThreshold`, zombie vào `Stagger` rồi reset/giảm score theo Health/Damage GDD.

## Edge Cases

- **If the player is against a wall or corner and fewer than 60 degrees of escape arc remain**: reduce active pressure by denying new attack tokens from the blocked side and force at least one nearby zombie into `Reposition`.
- **If more zombies request attack tokens than allowed**: grant tokens by priority score; all rejected zombies stay in `Pressure/Reposition` and must wait for the next request window.
- **If a zombie is outside camera bounds**: it may chase or reposition, but cannot enter `Telegraph` or `Active`.
- **If a newly spawned zombie becomes visible**: it must wait at least 0.75 seconds before requesting an attack token.
- **If `Stagger` triggers during `Telegraph`**: cancel the attack, release the token, and enter `Stagger`.
- **If `Stagger` triggers during `Active`**: keep the current hit result deterministic; the exact interrupt rule is provisional until Health/Damage GDD decides whether active attacks can be cancelled.
- **If HP reaches 0 in any state**: immediately enter `Death`, release all tokens/sectors, disable blocking collision, and stop further damage attempts.
- **If two zombies overlap heavily**: use soft separation between zombies only; do not push the player as a side effect.
- **If a path to the player is temporarily blocked**: zombie switches to `Reposition` or waits; it does not teleport in view.
- **If the active zombie cap is reached**: new or distant zombies enter `Throttled` or `Sleeping` until budget is available.
- **If quality settings reduce AI tick rate**: attack telegraph and active hit timing must remain readable and deterministic; only decision frequency is reduced.
- **If the player enters a safe room**: regular zombies stop receiving new attack tokens and either leash, idle outside, or despawn according to Level/Encounter rules.

## Dependencies

Hard dependencies:

- Player Controller: cung cấp vị trí player, trạng thái dodge, hướng aim/di chuyển, và tín hiệu player đang bị ép sát tường/góc.
- Combat and Shooting: cung cấp hit events, damage payload, stagger payload, hit zone và loại vũ khí gây hit.
- Health/Damage: sở hữu HP, death resolution, damage immunity nếu có, và quy tắc interrupt khi zombie đang ở `Active`.
- Level/Collision: cung cấp dữ liệu vật cản, tường, cửa, safe room, vùng hẹp và điểm có thể đứng/reposition.
- Camera: cung cấp camera bounds để AI biết zombie có được phép bắt đầu attack hay không.
- Spawning/Waves: tạo zombie, cấu hình loại zombie, thời điểm kích hoạt, giới hạn số lượng và leash/despawn rules.

Soft dependencies:

- Animation/VFX/Audio: làm rõ `Alert`, `Telegraph`, `Active`, `Stagger`, `Death`; hệ thống vẫn test được bằng debug visuals nếu art chưa có.
- Pixel Art Asset Pipeline: cung cấp sprite scale, silhouette, animation frame và quy tắc import; AI vẫn chạy được với placeholder/debug visuals trước khi asset hoàn chỉnh.
- Loot/Items: nhận death/drop signal từ zombie; AI không cần loot để hoạt động.
- Difficulty/Progression: cung cấp tuning theo màn chơi hoặc độ khó; MVP có thể dùng preset tĩnh.
- Performance/Quality Settings: cung cấp active cap, tick-rate multiplier và simulation tier budget.

Owned interfaces:

- AI owns: behavior state, simulation tier, attack token request/release, pressure sector intent, and zombie role behavior.
- AI consumes: player transform/state, collision queries, camera visibility, combat hit events, spawn configuration, tuning data.
- AI emits: state change events, attack telegraph/active windows, death notification, drop candidate notification, debug pressure/token data.

## Tuning Knobs

### Encounter pressure

- `maxAttackTokens`: 1-3. Giá trị thấp giữ nhịp né và phản công rõ; giá trị cao dễ tạo sát thương chồng không thể đọc.
- `maxFastZombieTokens`: 0-1. MVP giữ tối đa một fast zombie được phép xin lượt tấn công cùng lúc.
- `escapeArcDegrees`: 60-90. Không giảm dưới 60 trước khi có kiểm thử đường thoát tự động.
- `pressureSectorCount`: 6-12. Quá thấp tạo hướng tấn công dễ đoán; quá cao khiến zombie đổi vị trí liên tục.

### Zombie role data

- `slowMoveSpeed`: tốc độ nền thấp, dùng để tạo áp lực ổn định và dễ đọc.
- `fastMoveSpeed`: cao hơn slow zombie nhưng vẫn phải nằm trong khoảng phản ứng của người chơi.
- `tankMoveSpeed`: thấp nhất trong ba vai trò; tank tạo áp lực không gian thay vì trở thành kẻ đuổi bắt nhanh.
- `staggerThreshold`: ngưỡng stagger theo từng vai trò. Quá cao khiến tank giống như miễn nhiễm; quá thấp cho phép chain-stagger mọi loại zombie.
- `telegraphDuration`: thời lượng báo trước theo vai trò; đòn nhanh ngắn hơn, đòn nặng dài hơn.
- `recoveryDuration`: thời gian hồi sau đòn lao hoặc đòn nặng đánh hụt, tạo cơ hội phản công.

### Perception and simulation

- `alertDuration`: khoảng dừng ngắn sau khi phát hiện để người chơi đọc được chuyển trạng thái.
- `detectionRange`: giới hạn theo ý đồ encounter, không tăng âm thầm trên toàn game.
- `visibleSpawnDelay`: thời gian tối thiểu zombie phải hiện diện trước khi được xin lượt tấn công; mặc định không dưới 0.75 giây.
- `fullTickRate`: 10-15 Hz cho zombie đang giao chiến.
- `throttledTickRate`: 3-5 Hz cho zombie ở xa hoặc ngoài vùng ưu tiên.
- `sleepDistance`: khoảng cách dùng để chuyển zombie sang `Sleeping`.
- `activeZombieCap`: giới hạn zombie mô phỏng đầy đủ, phải được xác nhận bằng profiler trên từng nền tảng mục tiêu.

### Fairness and anti-stuck

- `wallSafetyBonus`: cộng thêm 0-30 độ vào vùng thoát khi người chơi bị ép sát tường hoặc góc.
- `repositionTimeout`: thời gian tối đa trước khi zombie chọn lại pressure sector.
- `attackRequestCooldown`: ngăn một zombie spam yêu cầu attack token.
- `softSeparationStrength`: đủ để tránh chồng hình, không được đẩy người chơi hoặc phá vị trí chiến thuật.
- `despawn/leashDistance`: khoảng cách rời encounter hoặc safe room trước khi áp dụng leash, ngủ hoặc despawn.

### Interaction rules

- Tăng `maxAttackTokens` phải được kiểm thử cùng `escapeArcDegrees`; không tăng cả hai hướng gây áp lực trong một lần tuning.
- Tăng `staggerThreshold` phải được bù bằng telegraph và recovery dễ đọc, không bù bằng tốc độ ẩn.
- Tăng `activeZombieCap` chỉ được chấp nhận sau khi đạt cả mục tiêu profiler và khả năng đọc hình ảnh trên màn hình.

## Visual/Audio Requirements

- Zombie có silhouette và màu nhận diện rõ theo vai trò: slow, fast, tank.
- Trạng thái `Alert` dùng hiệu ứng ngắn trên đầu hoặc quanh thân, không che khuất hướng di chuyển.
- Trạng thái `Telegraph` phải thể hiện rõ vùng nguy hiểm và hướng đòn đánh bằng màu tương phản.
- Đòn đánh `Active` dùng flash hoặc smear frame ngắn để người chơi nhận biết thời điểm né.
- `Stagger` có hit-stop rất ngắn, flash sprite và âm thanh va chạm khác với damage thường.
- `Death` cần hiệu ứng biến mất rõ ràng để người chơi biết attack token đã được giải phóng.
- Âm thanh cảnh báo chỉ phát khi zombie thực sự chuyển sang `Alert` hoặc `Telegraph`, tránh spam khi nhiều zombie ở gần.
- Zombie ngoài vùng ưu tiên giảm hoặc tắt VFX/audio không quan trọng để bảo vệ hiệu năng.
- Tất cả hiệu ứng phải giữ phong cách pixel dark-anime, tương phản tốt trên nền tối và không làm rối hướng aim.

## UI Requirements

- Prototype có debug overlay bật/tắt được, hiển thị state hiện tại của zombie: `Alert`, `Chase`, `Telegraph`, `Active`, `Recovery`, `Stagger`, `Sleeping`.
- Hiển thị attack token đang dùng và zombie nào đang giữ token.
- Hiển thị pressure sector, simulation tier và khoảng cách tới player khi debug mode bật.
- Không hiển thị các thông tin kỹ thuật này trong UI gameplay cuối.
- UI gameplay chỉ cần tín hiệu trực quan từ telegraph; không thêm thanh máu cho mọi zombie thường trong MVP.
- Boss và zombie đặc biệt có thể có thanh máu riêng ở giai đoạn boss/UI sau.
- Debug overlay phải hoạt động trên keyboard/mouse và gamepad; touch chưa cần ưu tiên.

## Acceptance Criteria

### Core behavior

- **GIVEN** một zombie ở ngoài vùng phát hiện, **WHEN** player đi vào `detectionRange`, **THEN** zombie chuyển sang `Alert` rồi `Chase` theo đúng thứ tự, không tấn công ngay trong cùng frame phát hiện.
- **GIVEN** zombie đang ở `Chase`, **WHEN** zombie có đường tiếp cận hợp lệ và được cấp attack token, **THEN** zombie hiển thị `Telegraph` trước khi vào `Active`.
- **GIVEN** zombie đang `Telegraph`, **WHEN** player dodge hoặc di chuyển ra khỏi vùng đánh, **THEN** đòn đánh có thể đánh hụt và zombie chuyển sang `Recovery` thay vì tự động trúng mục tiêu.
- **GIVEN** zombie không có attack token, **WHEN** zombie đến gần player, **THEN** zombie giữ áp lực vị trí hoặc reposition nhưng không bắt đầu `Active`.
- **GIVEN** zombie bị hit đủ điều kiện stagger, **WHEN** combat system phát `stagger payload`, **THEN** zombie hủy hoặc ngắt đòn đang chuẩn bị theo rule của vai trò và chuyển sang `Stagger`.
- **GIVEN** zombie nhận damage chí mạng hoặc death event, **WHEN** health system xác nhận tử vong, **THEN** zombie phát death notification đúng một lần và không thể tiếp tục gây damage.

### Fairness and escape

- **GIVEN** player đang ở giữa encounter, **WHEN** các zombie phân chia pressure sector, **THEN** luôn tồn tại ít nhất một hướng thoát không bị khóa bởi attack token đang hoạt động.
- **GIVEN** player bị ép sát tường hoặc góc, **WHEN** AI tính vùng tấn công, **THEN** `wallSafetyBonus` được áp dụng để giữ một khoảng né hợp lệ hoặc giảm số lượt tấn công chồng.
- **GIVEN** một fast zombie đang giữ token, **WHEN** fast zombie khác xin token, **THEN** yêu cầu thứ hai bị từ chối hoặc trì hoãn cho đến khi token được release.

### Simulation and performance

- **GIVEN** zombie nằm ngoài vùng ưu tiên, **WHEN** zombie vượt `sleepDistance`, **THEN** zombie dùng `throttledTickRate` hoặc trạng thái `Sleeping` và không được tự ý tấn công.
- **GIVEN** zombie đang ở vùng ưu tiên, **WHEN** zombie nằm dưới `activeZombieCap`, **THEN** zombie được cập nhật ở `fullTickRate` và phản hồi hit, stagger, death bình thường.
- **GIVEN** encounter đạt `activeZombieCap`, **WHEN** spawn system yêu cầu thêm zombie, **THEN** zombie mới bị trì hoãn, throttled hoặc đưa vào hàng chờ theo rule spawn; không phá giới hạn active.
- **GIVEN** zombie bị kẹt trong collision hoặc không tìm được vị trí, **WHEN** `repositionTimeout` hết hạn, **THEN** zombie chọn lại sector hoặc fallback point và không đứng bất động vô hạn.

### Verification notes

- Các tiêu chí phải được kiểm tra bằng debug overlay cho state, attack token, pressure sector và simulation tier trước khi thay bằng art cuối.
- Acceptance test phải chạy trên keyboard/mouse và gamepad; touch chỉ cần kiểm tra sau khi core combat ổn định.

## Open Questions

- `attack token` sẽ dùng chung cho toàn màn hay reset theo từng encounter?
- Zombie có được phép phá cửa hoặc vật cản nhẹ không, hay chỉ reposition quanh chúng?
- Leash/despawn có áp dụng trong safe room, hay safe room khóa hoàn toàn AI?
- Boss khổng lồ dùng chung state machine với zombie thường hay có hệ thống phase riêng?
- Mức `activeZombieCap` chính xác sẽ được chốt sau khi có prototype và profiler trên PC/gamepad.
- Aim assist nhẹ có ảnh hưởng đến việc zombie chọn hướng áp lực hoặc né đạn không?
- Các giá trị `telegraphDuration`, `recoveryDuration` và `escapeArcDegrees` cần playtest để chốt theo từng màn.
