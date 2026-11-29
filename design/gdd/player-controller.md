# Player Controller

> **Status**: Designed
> **Author**: User + Codex
> **Last Updated**: 2026-08-15
> **Implements Pillar**: Tension Without Helplessness; Compact Exploration, Meaningful Rewards

## Overview

Player Controller định nghĩa cách nhân vật cố định di chuyển, ngắm bắn, né tránh, chọn mục tiêu và tương tác trong bản đồ top-down. Hệ thống tạo ra tiến trình từ điều khiển vi mô ở đầu màn, nơi từng bước di chuyển và viên đạn đều quan trọng, đến điểm bùng phát giữa màn và cảm giác quyền năng ở cuối màn. Khi số lượng zombie tăng cao, điều khiển vẫn phải rõ ràng, phản hồi nhanh và giúp người chơi cảm thấy đang làm chủ hỗn loạn thay vì bị hệ thống điều khiển cản trở.

## Player Fantasy

Người chơi vào vai một nhân vật sống sót giữa thành phố nhiễm zombie, nơi mỗi viên đạn, bước né và quyết định nâng cấp đều có giá trị. Cảm giác chính là tự tay điều khiển nhân vật vượt qua nguy hiểm, biến một khẩu súng yếu thành công cụ tiêu diệt đáng sợ, rồi từng bước chuyển từ người bị săn thành người làm chủ chiến trường. Khi đám zombie tăng mạnh, người chơi vẫn phải cảm thấy chính kỹ năng và lựa chọn của mình tạo ra khoảnh khắc bùng nổ, không phải một hệ thống tự động thay thế họ.

Trải nghiệm được chia thành ba cung cảm xúc:

- Đầu màn: căng thẳng và tính toán.
- Giữa màn: thích nghi, nhặt đồ và nâng cấp.
- Cuối màn: quyền năng, quét đám đông và đối đầu boss.

## Detailed Design

### Core Rules

- Nhân vật di chuyển tự do theo hướng nhập liệu, không bị khóa vào lưới.
- Tốc độ di chuyển cơ bản ổn định, đủ để né zombie thường nhưng không vượt qua được mọi loại kẻ địch.
- Ngắm bắn độc lập với hướng di chuyển, cho phép vừa chạy vừa bắn.
- Chuột hoặc cần phải dùng được để định hướng ngắm; gamepad giữ độ chính xác tương đương bằng cần phải.
- Né tránh tạo khoảng an toàn ngắn, có thời gian hồi và không thể lạm dụng liên tục.
- Tương tác với cửa, vật phẩm, bàn craft và điểm thoát dùng một nút chung.
- Khi bị bao vây, ưu tiên phản hồi điều khiển và khả năng thoát thân; va chạm nhỏ không được làm nhân vật bị kẹt vô thời hạn.
- Nhân vật không tự động nhặt mọi vật phẩm quan trọng. Người chơi chủ động chọn nhặt đạn, vật liệu, thuốc hoặc vũ khí.
- Khi sức mạnh tăng cao, tốc độ xử lý vẫn giữ cảm giác trực tiếp: nâng cấp giúp tiêu diệt nhiều zombie hơn, không biến nhân vật thành hệ thống tự chơi.

### States and Transitions

```text
Exploring
  -> Aiming
  -> Interacting
  -> Hurt
  -> Dead

Aiming
  -> Exploring
  -> Shooting
  -> Dodging
  -> Hurt

Shooting
  -> Aiming
  -> Reloading
  -> Dodging
  -> Hurt

Dodging
  -> Exploring
  -> Aiming
  -> Hurt

Hurt
  -> Exploring nếu còn sống
  -> Dead nếu HP <= 0

Interacting
  -> Exploring khi hoàn tất
  -> Hurt nếu bị tấn công
  -> Stage Complete khi kích hoạt điểm thoát

Dead
  -> Restart hoặc Load Checkpoint
```

Quy tắc chính:

- `Aiming` không khóa chuyển động.
- `Shooting` bị giới hạn bởi đạn, nhịp bắn và trạng thái nạp đạn.
- `Dodging` có thời gian bất tử rất ngắn nhưng không thể hủy tùy ý.
- `Hurt` gây phản hồi ngắn, nhưng không làm mất quyền điều khiển quá lâu.
- `Interacting` chỉ khóa hành động liên quan, không tạo đoạn chờ dài.
- `Dead` dừng toàn bộ AI chiến đấu và chuyển sang màn hình thất bại.

### Interactions with Other Systems

- **Combat & Damage:** Player Controller cung cấp vị trí, hướng ngắm, trạng thái bắn, né và nhận sát thương.
- **Zombie AI:** Zombie dùng vị trí nhân vật để truy đuổi, bao vây và kích hoạt đòn tấn công.
- **Weapon System:** Controller gửi lệnh ngắm, bắn, nạp đạn và đổi vũ khí.
- **Loot & Inventory:** Controller kiểm tra khoảng cách, nhận lệnh nhặt và mở kho đồ.
- **Crafting:** Chỉ cho phép craft tại bàn hoặc điểm an toàn; nhân vật không thể craft khi đang bị khóa bởi trạng thái `Hurt`, `Dodging` hoặc `Dead`.
- **Upgrade System:** Nâng cấp có thể thay đổi tốc độ, thời gian hồi né, độ chính xác và khả năng mang đạn.
- **Stage Flow:** Controller kích hoạt cửa, điểm thoát, checkpoint và điều kiện hoàn thành màn.
- **UI/HUD:** Cập nhật HP, stamina hoặc thời gian hồi né, đạn, vũ khí hiện tại, vật phẩm tương tác và cảnh báo nguy hiểm.
- **Audio & VFX:** Phát phản hồi cho bước chân, bắn, trúng đạn, bị thương, né thành công và nhặt vật phẩm.

Nguyên tắc phụ thuộc: Player Controller không tự quyết định sát thương, loot hay phần thưởng; nó chỉ phát hành hành động và nhận kết quả từ các hệ thống chuyên trách.

## Formulas

```text
MoveVelocity = Normalize(InputVector) x MoveSpeed x MoveSpeedMultiplier

DodgeVelocity = DodgeDirection x DodgeSpeed

DodgeDistance = DodgeSpeed x DodgeDuration

DodgeCooldown = Max(MinDodgeCooldown,
                     BaseDodgeCooldown - UpgradeReduction)

CanInteract =
    Distance(Player, Target) <= InteractionRange
    AND Target.IsAvailable
    AND PlayerState == Exploring
```

Giá trị MVP ban đầu:

- `MoveSpeed = 4.5 units/second`
- `MoveSpeedMultiplier = 1.0`
- `DodgeSpeed = 9.0 units/second`
- `DodgeDuration = 0.18 seconds`
- `BaseDodgeCooldown = 1.2 seconds`
- `MinDodgeCooldown = 0.7 seconds`
- `InteractionRange = 1.5 units`
- `HurtRecovery = 0.35 seconds`

Các công thức phải được giữ trong một lớp cấu hình để có thể cân bằng theo từng màn, vũ khí và nâng cấp mà không sửa logic điều khiển.

## Edge Cases

- Nếu nhân vật bị kẹt giữa địa hình hoặc zombie, hệ thống cho phép đẩy nhẹ ra khỏi vật cản gần nhất.
- Nếu hướng né không có input, nhân vật né theo hướng đang di chuyển; nếu đứng yên, né theo hướng ngắm.
- Nếu bị trúng đòn trong lúc né, sát thương bị vô hiệu trong khung bất tử ngắn.
- Nếu hết đạn khi đang bắn, chuyển sang `Reloading` và không tự động đổi vũ khí.
- Nếu đổi vũ khí trong lúc né hoặc bị thương, lệnh được đưa vào hàng đợi và thực hiện sau khi trạng thái kết thúc.
- Nếu tương tác bị gián đoạn bởi zombie hoặc sát thương, tiến trình tương tác bị hủy và không tiêu hao vật phẩm.
- Nếu mất thiết bị input, nhân vật dừng di chuyển và giữ trạng thái an toàn hiện tại.
- Nếu có nhiều vật phẩm trong vùng tương tác, ưu tiên vật phẩm gần nhất và hiển thị lựa chọn rõ ràng.
- Nếu nhân vật chết cùng lúc với việc hoàn thành mục tiêu, trạng thái `Dead` được ưu tiên, màn chơi không tính là hoàn thành.
- Không cho phép né, nhặt đồ, craft hoặc mở cửa sau khi trạng thái `Dead` đã bắt đầu.

## Dependencies

- **Unity Input System:** keyboard/mouse, gamepad và mở rộng touch sau này.
- **Character Motor:** xử lý di chuyển, va chạm, đẩy khỏi vật cản và vận tốc.
- **Combat System:** nhận lệnh ngắm, bắn, nạp đạn, đổi vũ khí và nhận sát thương.
- **Weapon Data:** dữ liệu vũ khí, tốc độ bắn, băng đạn, thời gian nạp và độ giật.
- **Health System:** HP, trạng thái bị thương, bất tử ngắn và chết.
- **Dodge Module:** hướng né, khoảng cách, cooldown và khung bất tử.
- **Interaction System:** cửa, vật phẩm, bàn craft, checkpoint và điểm thoát.
- **Inventory System:** đạn, thuốc, vật liệu, vũ khí và vật phẩm nhiệm vụ.
- **Upgrade System:** các hệ số tăng tốc độ, né, chính xác và khả năng mang đạn.
- **Camera System:** camera top-down, giới hạn vùng chơi và theo dõi nhân vật.
- **UI/HUD:** HP, đạn, vũ khí, cooldown né, vật phẩm tương tác và cảnh báo.
- **Animation/VFX/Audio:** phản hồi cho di chuyển, bắn, trúng đòn, né và chết.
- **Save/Checkpoint:** lưu trạng thái cần thiết khi người chơi chết hoặc chuyển màn.

Player Controller chỉ điều phối input và trạng thái nhân vật; các module chuyên trách giữ dữ liệu và luật gameplay riêng.

## Tuning Knobs

- `MoveSpeed`: tốc độ di chuyển cơ bản.
- `Acceleration` và `Deceleration`: độ nhanh khi bắt đầu và dừng chạy.
- `AimSensitivity`: độ nhạy khi ngắm bằng chuột hoặc gamepad.
- `AimAssistStrength`: mức hỗ trợ ngắm tùy nền tảng.
- `DodgeSpeed`: tốc độ lao khi né.
- `DodgeDuration`: thời lượng né.
- `DodgeCooldown`: thời gian hồi né.
- `DodgeInvulnerability`: thời gian bất tử khi né.
- `HurtRecovery`: thời gian hồi quyền điều khiển sau khi trúng đòn.
- `InteractionRange`: khoảng cách tương tác.
- `InteractionDuration`: thời gian mở cửa, nhặt đồ hoặc sử dụng vật thể.
- `InputBufferWindow`: thời gian giữ lại lệnh nhập khi đang trong animation.
- `ControllerDeadzone`: vùng chết của cần analog.
- `CameraFollowSpeed`: độ trễ camera theo nhân vật.
- `ScreenShakeAmount`: mức rung màn hình khi bắn, trúng đòn hoặc boss tấn công.

Các thông số được chia thành ba nhóm:

- **Feel:** tốc độ, gia tốc, độ nhạy và camera.
- **Survival:** né, bất tử, hồi phục và va chạm.
- **Readability:** tương tác, input buffer, aim assist và rung màn hình.

## Visual/Audio Requirements

- Nhân vật luôn nổi bật hơn nền bằng viền sáng nhẹ hoặc tương phản màu rõ.
- Animation di chuyển phải đọc được ở kích thước pixel nhỏ, đặc biệt là hướng mặt và hướng súng.
- Animation né có smear/afterimage ngắn để người chơi nhận biết khoảng bất tử.
- Khi bắn, nòng súng có muzzle flash nhỏ, tia đạn rõ và hiệu ứng giật súng vừa phải.
- Khi trúng đòn, nhân vật chớp đỏ ngắn, có hit-stop rất nhẹ và không che mất vị trí.
- Khi HP thấp, thêm viền màn hình hoặc vignette đỏ tăng dần, không dùng hiệu ứng gây khó nhìn.
- Vật phẩm có viền sáng hoặc halo pixel nhẹ để nổi bật trên nền.
- Khi nhân vật tiến vào `InteractionRange`, highlight tăng độ sáng và hiện biểu tượng nhặt.
- Màu highlight phân loại: xanh lá cho hồi máu, vàng cho đạn, xanh dương cho vật liệu, cam cho vũ khí, đỏ cho vật phẩm nguy hiểm.
- Highlight không xuyên tường và không bật quá xa để tránh làm bản đồ rối.
- Vật phẩm nhiệm vụ và vật phẩm hiếm có hiệu ứng nhấp nháy riêng.
- Boss và đòn đánh nguy hiểm dùng telegraph màu đỏ/cam, đủ thời gian để người chơi né.
- Âm thanh bước chân thay đổi theo nền: đường phố, bệnh viện, phòng kín và khu quân sự.
- Súng có âm thanh riêng theo loại, kèm tiếng nạp đạn, hết đạn và đổi vũ khí.
- Né thành công có âm thanh ngắn khác với né hụt.
- Trúng đòn, HP thấp, nhặt vật phẩm và hoàn thành tương tác phải có phản hồi âm thanh rõ.
- Âm thanh cảnh báo boss và đợt zombie lớn phải nổi bật hơn âm thanh môi trường.

Nguyên tắc: hiệu ứng phải tăng khả năng đọc trận đấu, không làm rối màn hình khi có hàng trăm zombie.

## UI Requirements

- Góc trên trái: chân dung nhân vật, HP hiện tại/tối đa và trạng thái bị thương.
- Góc dưới phải: vũ khí đang dùng, số đạn trong băng, đạn dự trữ và nút nạp.
- Góc dưới trái: joystick ảo cho touch; không hiển thị khi dùng keyboard hoặc gamepad.
- Nút hành động bên phải: bắn, né, tương tác và đổi vũ khí.
- Cooldown né hiển thị bằng vòng tròn, chuyển từ đỏ sang xanh khi sẵn sàng.
- Vật phẩm trong tầm tương tác hiện biểu tượng nhặt và tên ngắn.
- Khi có nhiều vật phẩm, hiển thị danh sách ưu tiên theo khoảng cách.
- Cảnh báo boss dùng thanh cảnh báo lớn, màu cam/đỏ và rung nhẹ khi xuất hiện.
- Telegraph đòn boss hiển thị trên mặt đất hoặc vùng ảnh hưởng, không chỉ dựa vào âm thanh.
- Khi zombie quá đông, UI ưu tiên HP, đạn, hướng nguy hiểm và vật phẩm nhiệm vụ.
- Không dùng hover làm điều kiện duy nhất cho thao tác quan trọng.
- UI phải hỗ trợ tỷ lệ màn hình ngang trên PC, console và mobile.

Nguyên tắc: HUD luôn cho người chơi biết ba điều quan trọng nhất: còn sống bao lâu, còn bắn được bao nhiêu và nguy hiểm đến từ đâu.

## Acceptance Criteria

- Nhân vật di chuyển chính xác bằng keyboard/mouse và gamepad.
- Có thể vừa di chuyển vừa ngắm và bắn theo hướng độc lập.
- Nút né hoạt động đúng hướng, có cooldown và khung bất tử ngắn.
- Nhân vật không bị kẹt vĩnh viễn giữa địa hình hoặc zombie.
- Có thể đổi vũ khí, nạp đạn và xử lý đúng trạng thái hết đạn.
- Nhận sát thương, chuyển sang `Hurt` và chết đúng khi HP về 0.
- Khi chết, nhân vật không thể tiếp tục bắn, né, nhặt đồ hoặc tương tác.
- Có thể nhặt vật phẩm trong vùng tương tác; vật phẩm có highlight và biểu tượng rõ ràng.
- Có thể tương tác với cửa, bàn craft, checkpoint và điểm thoát.
- UI hiển thị đúng HP, đạn, vũ khí, cooldown né và cảnh báo nguy hiểm.
- Input bị mất hoặc ngắt kết nối không tạo chuyển động ngoài ý muốn.
- Các thông số tốc độ, né, cooldown và tương tác có thể chỉnh trong cấu hình.
- Đạt mục tiêu 60 FPS trong cảnh prototype với số lượng zombie MVP.
- Có NUnit test cho công thức di chuyển, cooldown né, vùng tương tác và chuyển trạng thái chết.

## Open Questions

- **Ngắm bắn:** ngắm thủ công là mặc định. Aim assist nhẹ chỉ bật khi dùng cần analog hoặc touch, không áp dụng cho chuột.
- **Né:** tiêu hao stamina thay vì chỉ dùng cooldown. Chi phí, tốc độ hồi và giới hạn stamina cần được cân bằng trong Combat prototype.
- **Camera:** camera cố định top-down, chỉ theo dõi nhân vật và không cho phép xoay trong MVP.
- **Nhặt vật phẩm:** nhặt thủ công bằng nút tương tác; highlight và biểu tượng nhặt giúp vật phẩm dễ nhận biết.
- **Checkpoint:** đặt ở đầu màn và thêm một safe room giữa các màn dài.
- **Nền tảng ưu tiên:** hoàn thiện keyboard/mouse và gamepad trước; touch chỉ dùng layout cơ bản sau khi core combat ổn định.
