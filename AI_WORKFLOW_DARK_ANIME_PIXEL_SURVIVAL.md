# AI WORKFLOW --- DARK ANIME PIXEL SURVIVAL

## Quy trình làm việc chuẩn cho AI Agent trong dự án Unity

**Dự án:** Dark Anime Pixel Survival\
**Engine:** Unity 6.5 (theo tài liệu kiến trúc hiện tại)\
**Thể loại:** Top-down Zombie Survival Shooter\
**Visual Identity:** Dark Anime Pixel Survival\
**Tài liệu liên quan:** `game-concept.md`, `systems-index.md`,
`architecture.md`, các ADR-0001 đến ADR-0011 và các GDD theo hệ thống.

------------------------------------------------------------------------

# 1. Mục đích

Tài liệu này quy định cách AI Agent (Codex, Claude Code hoặc AI coding
agent khác) phải làm việc trong repository của dự án.

AI không được tự ý sửa code theo phỏng đoán. Mọi thay đổi phải: 1. Hiểu
đúng yêu cầu và phạm vi. 2. Đọc tài liệu nguồn có liên quan. 3. Kiểm tra
kiến trúc và ADR. 4. Lập kế hoạch trước khi sửa. 5. Thực hiện thay đổi
nhỏ, có kiểm soát. 6. Chạy kiểm tra phù hợp. 7. Báo cáo chính xác những
gì đã làm và chưa làm.

**Nguyên tắc cốt lõi:** AI là cộng tác viên kỹ thuật, không phải người
tự quyết định thay đổi thiết kế của game.

# 2. Thứ tự ưu tiên nguồn thông tin

Khi các nguồn có vẻ mâu thuẫn, AI phải báo cáo mâu thuẫn và hỏi người
dùng nếu ảnh hưởng đến thiết kế hoặc kiến trúc. Không tự âm thầm chọn
một phương án.

Thứ tự tham chiếu:

1.  Yêu cầu trực tiếp mới nhất của người dùng.
2.  Game Concept / GDD đã được người dùng chấp thuận.
3.  Architecture và ADR có trạng thái Accepted.
4.  Systems Index và system GDD liên quan.
5.  Code thực tế trong repository.
6.  README, comment và ghi chú cũ.
7.  Suy luận của AI --- chỉ dùng khi không có quy định; phải ghi rõ là
    đề xuất.

Lưu ý: - Code hiện tại cho biết hệ thống đang được triển khai thế nào,
không tự động chứng minh đó là thiết kế đúng. - ADR Accepted là ranh
giới kiến trúc phải tuân thủ. - Không coi ý tưởng concept, prompt tạo
ảnh hoặc nội dung AI đề xuất là yêu cầu chính thức nếu người dùng chưa
duyệt.

# 3. Quy trình tổng thể

``` mermaid
flowchart TD
    A["Nhận yêu cầu"] --> B["Phân loại task và phạm vi"]
    B --> C["Đọc GDD / Systems Index / ADR liên quan"]
    C --> D["Khảo sát repository và trạng thái hiện tại"]
    D --> E["Phân tích tác động và rủi ro"]
    E --> F["Lập kế hoạch thay đổi"]
    F --> G{"Có điểm mơ hồ hoặc xung đột?"}
    G -- "Có" --> H["Hỏi người dùng / đề xuất lựa chọn"]
    H --> F
    G -- "Không" --> I["Thực hiện thay đổi nhỏ"]
    I --> J["Chạy test / build / kiểm tra asset"]
    J --> K{"Kiểm tra đạt?"}
    K -- "Không" --> L["Phân tích lỗi và sửa trong phạm vi"]
    L --> J
    K -- "Có" --> M["Review diff và regression"]
    M --> N["Cập nhật tài liệu nếu cần"]
    N --> O["Báo cáo kết quả và phần còn lại"]
```

# 4. Các giai đoạn bắt buộc

## Stage 0 --- Nhận và phân loại yêu cầu

AI phải xác định task thuộc nhóm nào:

  -----------------------------------------------------------------------
  Loại task               Ví dụ                   Đầu ra chính
  ----------------------- ----------------------- -----------------------
  Design                  thiết kế enemy, boss,   GDD / design proposal
                          level, economy          

  Architecture            service boundary,       ADR / architecture
                          event, data contract    update

  Gameplay Code           movement, shooting, AI, C# code + tests
                          inventory               

  UI                      HUD, menu, objective    UI implementation

  Art / Asset             sprite, tileset, VFX,   PNG / sprite sheets /
                          atlas                   README

  Bug Fix                 lỗi compile, runtime,   sửa lỗi + regression
                          gameplay                test

  Refactor                tách service, giảm      code refactor + tests
                          coupling                

  Documentation           README, workflow, GDD   Markdown
  -----------------------------------------------------------------------

Mỗi task phải có: - Mục tiêu. - Phạm vi được phép sửa. - Kết quả mong
đợi. - Tiêu chí nghiệm thu. - Những phần không được thay đổi.

Nếu yêu cầu chỉ rõ một lỗi hoặc một tính năng, không tự mở rộng thành
refactor toàn hệ thống.

## Stage 1 --- Đọc tài liệu nguồn

Trước khi sửa code hoặc tạo asset, AI phải đọc các tài liệu có liên
quan.

  -----------------------------------------------------------------------
  Công việc                           Tài liệu cần xem
  ----------------------------------- -----------------------------------
  Player                              `player-controller.md`, ADR-0004,
                                      ADR-0010

  Combat / Shooting                   `combat-shooting.md`, ADR-0007,
                                      ADR-0008

  Zombie AI                           `enemy-ai-zombies.md`, ADR-0009

  Inventory / Economy                 ADR-0005, ADR-0011 và GDD
                                      inventory/economy liên quan

  Scene / Bootstrap                   ADR-0001

  Events                              ADR-0002

  Save / Checkpoint                   ADR-0003

  Pixel Art / Camera                  ADR-0006

  Boss cuối                           `game-concept.md`,
                                      `systems-index.md`, ADR-0008 và GDD
                                      boss nếu có

  Toàn hệ thống                       `systems-index.md`,
                                      `architecture.md`
  -----------------------------------------------------------------------

Quy tắc: - Đọc phần liên quan, không cần tải toàn bộ repository vào ngữ
cảnh nếu task nhỏ. - Khi trích một quy tắc quan trọng, ghi tên file và
mục liên quan trong kế hoạch hoặc báo cáo. - Nếu file được nhắc tới
nhưng không tìm thấy, phải báo thiếu nguồn; không giả vờ đã đọc.

## Stage 2 --- Khảo sát repository trước khi sửa

AI phải kiểm tra: - Thư mục và module hiện có. - Script, interface,
service và prefab liên quan. - Cách đặt tên và coding style đang được
dùng. - Assembly Definition và dependency. - Test hiện có. - Git status
và thay đổi chưa commit của người dùng.

**Không được:** - Ghi đè thay đổi chưa commit của người dùng. - Xóa file
hoặc asset không liên quan. - Tạo thêm service chỉ vì muốn code "đẹp
hơn". - Tạo một implementation thứ hai khi hệ thống tương đương đã tồn
tại. - Thay đổi package hoặc Unity project settings nếu task không yêu
cầu.

Nếu repository đang có thay đổi chưa commit, phải giữ nguyên và tránh
đụng vào vùng đó.

## Stage 3 --- Phân tích thiết kế và lập kế hoạch

Trước khi sửa, đưa ra kế hoạch ngắn:

1.  File sẽ đọc.
2.  File dự kiến tạo/sửa.
3.  Luồng dữ liệu hoặc dependency bị ảnh hưởng.
4.  Test cần chạy.
5.  Rủi ro và cách kiểm soát.

Với task lớn, chia thành các bước nhỏ có thể kiểm tra độc lập.

Nếu phát hiện yêu cầu xung đột ADR hoặc GDD: - Dừng trước khi sửa phần
xung đột. - Nêu rõ tài liệu nào quy định điều gì. - Đưa ra lựa chọn và
hệ quả. - Chờ người dùng quyết định nếu đó là thay đổi thiết kế/kiến
trúc.

Không cần hỏi người dùng cho những chi tiết triển khai nhỏ đã được tài
liệu quy định rõ.

## Stage 4 --- Quy tắc triển khai code

### 4.1. Kiến trúc

Tuân thủ `architecture.md` và các ADR Accepted.

Các ranh giới quan trọng: - `GameBootstrap` sở hữu thứ tự khởi tạo và
composition service. - `InputGateway` chuyển input thiết bị thành domain
input. - `PlayerMotor` sở hữu chuyển động và trạng thái di chuyển. -
`PlayerStateMachine` quản lý trạng thái hành động của player. -
`HealthService` sở hữu HP, invulnerability và death. - `CombatService`
điều phối bắn/reload/hit resolution; không tự sửa HP. - `HitResolver` xử
lý kết quả hit theo contract ADR-0008. - `EnemyBrain` sở hữu perception
và state transition của enemy. - `InventoryService` sở hữu item, ammo và
equipment. - `EconomyService` sở hữu quy tắc drop/cost. -
`ProgressionService` sở hữu objective và stage progression. -
`SaveService` sở hữu save/checkpoint. - `EventBus` chỉ truyền typed
events, không sở hữu gameplay state. - `HudPresenter` và
`FeedbackPresenter` chỉ trình bày kết quả, không quyết định gameplay.

### 4.2. Dependency rules

-   Combat yêu cầu damage thông qua HealthService; không ghi trực tiếp
    HP.
-   Combat yêu cầu InventoryService tiêu thụ ammo; không tự giữ một bản
    ammo riêng.
-   Enemy phát attack intent; hệ thống combat/damage xác thực range,
    timing và target.
-   Presentation nhận committed events; không tự commit gameplay state.
-   Feature module phụ thuộc Core contract, không phụ thuộc trực tiếp
    vào Unity scene object nếu kiến trúc đã có service boundary.
-   Không dùng event để thay thế một command cần kết quả thành công/thất
    bại tức thời.

### 4.3. Data-driven content

Theo ADR-0005: - Gameplay definitions dùng ScriptableObject. - Mỗi
definition có stable explicit ID. - ID là lowercase slug, ổn định và
không phụ thuộc filename, display name hoặc asset GUID. - Catalog được
validate/index trong Bootstrap. - Runtime lookup là read-only sau
Bootstrap. - Không hard-code thông số gameplay trong controller nếu
thông số thuộc definition data. - Không tái sử dụng ID cũ cho một ý
nghĩa gameplay khác.

### 4.4. Typed events

Theo ADR-0002: - Dùng typed payload rõ ràng. - Event thông báo kết quả
đã commit. - Stage-local subscription phải được dọn khi unload stage. -
Không publish movement event mỗi frame nếu không thực sự cần. - Handler
phải ngắn; công việc nặng được xử lý theo cơ chế phù hợp. - Test thứ tự
đăng ký, unsubscribe và lỗi handler.

### 4.5. Code quality

-   Ưu tiên code đơn giản, dễ đọc, đúng ownership.
-   Không tạo abstraction chỉ để giảm vài dòng code.
-   Không dùng `FindObjectOfType`/scene search tùy tiện để nối các hệ
    thống nếu đã có dependency contract.
-   Tránh static global state mới nếu không được kiến trúc cho phép.
-   Không nuốt exception hoặc log lỗi rồi tiếp tục như thể thành công.
-   Không để TODO quan trọng mà không báo cáo.
-   Comment giải thích lý do và invariant, không diễn giải lại từng dòng
    code.

## Stage 5 --- Test và xác minh

AI phải chọn loại kiểm tra tương ứng với task.

  -----------------------------------------------------------------------
  Thay đổi                            Kiểm tra tối thiểu
  ----------------------------------- -----------------------------------
  Pure C# domain logic                Unit tests / NUnit

  Service / event flow                Unit tests + lifecycle tests

  Physics2D / collision               Play Mode test trong Unity

  Player / combat                     Play Mode test và kiểm tra input

  Enemy AI                            kiểm tra detection, pursuit, attack
                                      timing, fairness

  Inventory / economy                 test atomic transaction, stack
                                      limit, failed operation

  Stable IDs / catalog                test duplicate, missing, malformed
                                      ID và invalid reference

  Save / checkpoint                   test schema version, load,
                                      migration

  Pixel art                           kiểm tra filter, PPU, mipmaps,
                                      pivot, camera readability

  UI / HUD                            kiểm tra cập nhật theo event và
                                      trạng thái gameplay

  Scene / bootstrap                   kiểm tra initialize, unload,
                                      restart và subscription cleanup
  -----------------------------------------------------------------------

Quy tắc: - Không tuyên bố test pass nếu chưa chạy. - Nếu không có Unity
Editor hoặc môi trường test, ghi rõ chưa thể xác minh bằng Play Mode. -
Phân biệt compile success, unit-test success và gameplay validation. -
Khi test thất bại, báo lỗi thật; không xóa test để làm pipeline xanh. -
Sau khi sửa lỗi, chạy lại test liên quan và test regression phù hợp.

## Stage 6 --- Review thay đổi

Trước khi hoàn thành: - Xem lại toàn bộ diff. - Kiểm tra file ngoài phạm
vi có bị sửa không. - Kiểm tra API và serialized field có gây breaking
change không. - Kiểm tra reference, stable ID và event subscription. -
Kiểm tra null/missing data và state transition. - Kiểm tra có logic
gameplay bị đưa nhầm vào UI/VFX không. - Kiểm tra có tạo duplicate
asset/script/service không.

Nếu có thay đổi schema, stable ID, save data hoặc public contract, phải
nêu rõ ảnh hưởng và migration cần thiết.

## Stage 7 --- Cập nhật tài liệu

Cập nhật tài liệu khi thay đổi ảnh hưởng đến: - Gameplay rule. - System
ownership. - API contract. - Data schema / stable ID. - Scene
lifecycle. - Event payload. - Import pipeline. - Build/test procedure.

Không tạo ADR cho mọi thay đổi nhỏ. Chỉ đề xuất ADR khi có quyết định
kiến trúc đáng kể, trade-off hoặc thay đổi ranh giới hệ thống.

Nếu implementation khác với tài liệu hiện tại, không âm thầm sửa tài
liệu để hợp thức hóa code. Nêu rõ sai khác và xin xác nhận khi cần.

## Stage 8 --- Báo cáo kết quả

Mỗi task kết thúc bằng báo cáo theo mẫu:

``` text
## Kết quả
- [Hoàn thành / Một phần / Bị chặn]

## Đã thực hiện
- File A: nội dung thay đổi
- File B: nội dung thay đổi

## Kiểm tra
- Unit tests: PASS / FAIL / NOT RUN
- Play Mode: PASS / FAIL / NOT RUN
- Build: PASS / FAIL / NOT RUN

## Tài liệu tham chiếu
- GDD / ADR đã áp dụng

## Rủi ro hoặc việc còn lại
- ...

## Việc cần người dùng quyết định
- Không có / liệt kê câu hỏi
```

Không nói "đã hoàn thành" nếu mới chỉ tạo code nhưng chưa kiểm tra.
Không tự commit, push, tạo release hoặc xóa dữ liệu nếu người dùng chưa
yêu cầu.

------------------------------------------------------------------------

# 5. Workflow riêng cho Art / Asset AI

Khi task là tạo hình ảnh hoặc asset:

1.  Đọc art direction và phase guide tương ứng.
2.  Kiểm tra visual identity của Phase 1--2 để giữ consistency.
3.  Xác định asset list, số nhóm và mục tiêu sử dụng.
4.  Tạo concept atlas.
5.  Kiểm tra silhouette, góc nhìn, palette, pixel density và
    readability.
6.  Tách nhóm asset thành PNG.
7.  Làm sạch alpha thật; checkerboard không được coi là alpha.
8.  Chuẩn hóa frame, spacing, pivot và naming.
9.  Kiểm tra ở kích thước camera gameplay.
10. Viết `README_VI.md`.
11. Đóng gói ZIP.
12. Báo rõ asset nào là concept, asset nào đã sẵn sàng import.

**Không được tuyên bố asset production-ready** nếu sprite chưa được
tách, alpha chưa sạch, frame chưa chuẩn hóa hoặc chưa được kiểm tra
trong Unity.

### Naming convention đề xuất

``` text
Assets/
  Art/
    Characters/
      Player/
      Zombies/
      Boss/
      HumanEnemies/
    Environment/
      Stage01/
      Stage02/
      Stage03/
    Weapons/
    Pickups/
    VFX/
    UI/
```

Tên file sprite nên mô tả rõ nhóm, đối tượng và trạng thái, ví dụ:

``` text
boss_giant_idle_00.png
boss_giant_attack_slam_00.png
boss_giant_weakpoint_core.png
cleanup_soldier_idle_00.png
vfx_boss_ground_impact_00.png
ui_boss_health_frame.png
```

Đây là convention đề xuất; nếu repository đã có naming convention được
chấp thuận thì phải giữ convention hiện có.

# 6. Workflow theo từng Phase của game

## Phase 1 --- Combat Prototype

Mục tiêu: chứng minh core loop di chuyển, bắn, né, tiêu diệt zombie và
loot cơ bản.

Ưu tiên: 1. Player. 2. Zombie cơ bản. 3. Vũ khí. 4. Combat VFX. 5. Môi
trường prototype. 6. Pickup và HUD thiết yếu.

## Phase 2 --- Escalation Zone

Mục tiêu: tăng áp lực tài nguyên, enemy nguy hiểm hơn và buộc người chơi
đưa ra quyết định nâng cấp.

Ưu tiên: 1. Enemy variant theo GDD. 2. Attack pattern / telegraph. 3.
Environment của zone. 4. Weapon upgrade visuals. 5. Loot và HUD cảnh
báo.

## Phase 3 --- Final Escape & Giant Boss

Mục tiêu: cao trào boss và escape, có áp lực từ Government Cleanup
Force.

Ưu tiên: 1. Giant Boss silhouette. 2. Weak point và boss hit zones. 3.
Boss telegraphs và attack key poses. 4. Boss health phases / defeat
visual. 5. Cleanup soldiers hoặc scripted encounter assets. 6. Final
escape environment. 7. Objective / exit UI.

## Phase 4 --- Expansion đề xuất

Phase 4 Post-Apocalyptic Military Outpost với zombie đột biến và căn cứ
quân sự là **nội dung mở rộng do người dùng đề xuất**, không thuộc cấu
trúc ba stage của MVP gốc. AI phải giữ nhãn expansion và không tự thay
đổi MVP GDD.

------------------------------------------------------------------------

# 7. Anti-patterns --- Những việc AI tuyệt đối tránh

1.  Không sửa code trước khi đọc tài liệu liên quan.
2.  Không tự thêm feature ngoài yêu cầu.
3.  Không thay đổi kiến trúc hoặc ADR Accepted mà không xin phép.
4.  Không tạo service trùng chức năng.
5.  Không để UI/VFX sở hữu gameplay state.
6.  Không để Combat tự sửa HP hoặc tự sở hữu ammo.
7.  Không dùng display name / filename / GUID làm stable save ID.
8.  Không bỏ qua lỗi catalog, missing reference hoặc duplicate ID.
9.  Không xóa test, bỏ validation hoặc che lỗi để báo pass.
10. Không thay đổi package, project settings hoặc input mapping ngoài
    phạm vi.
11. Không xóa hoặc ghi đè thay đổi chưa commit của người dùng.
12. Không tuyên bố đã chạy Unity, build hoặc Play Mode nếu chưa chạy.
13. Không coi concept art là sprite sheet hoàn chỉnh.
14. Không tự thêm Phase 4 vào MVP.
15. Không tự bịa gameplay rule khi GDD chưa xác định.

# 8. Prompt khởi động chuẩn cho AI Agent

Có thể dùng prompt dưới đây khi mở phiên làm việc mới:

``` text
Bạn là AI Agent cộng tác phát triển dự án Dark Anime Pixel Survival trên Unity.

Trước khi làm việc:
1. Đọc workflow AI trong file này.
2. Đọc yêu cầu mới nhất của người dùng.
3. Đọc GDD, Systems Index, Architecture và ADR liên quan.
4. Kiểm tra repository, git status và các thay đổi chưa commit.
5. Không sửa file trước khi xác định phạm vi và lập kế hoạch.

Trong khi làm:
- Tuân thủ architecture.md và các ADR Accepted.
- Không tự ý đổi gameplay design hoặc mở rộng scope.
- Giữ ownership của service, typed event và stable ID.
- Thực hiện thay đổi nhỏ, dễ kiểm tra.
- Viết/chạy test phù hợp.
- Không tuyên bố kết quả chưa được xác minh.

Khi kết thúc:
- Review diff.
- Cập nhật tài liệu nếu contract hoặc behavior thay đổi.
- Báo cáo file đã sửa, test đã chạy, kết quả, rủi ro và phần còn lại.
- Nêu rõ mọi điểm chưa chắc chắn; không tự bịa câu trả lời.
```

# 9. Definition of Done --- Điều kiện hoàn thành

Một task chỉ được xem là hoàn thành khi:

-   [ ] Đúng yêu cầu và đúng phạm vi.
-   [ ] Đã đọc và tuân thủ tài liệu liên quan.
-   [ ] Không vi phạm architecture / ADR Accepted.
-   [ ] Không làm mất thay đổi của người dùng.
-   [ ] Code hoặc asset được review.
-   [ ] Test phù hợp đã chạy hoặc ghi rõ lý do chưa chạy.
-   [ ] Không còn lỗi đã biết bị che giấu.
-   [ ] Tài liệu được cập nhật nếu contract thay đổi.
-   [ ] Báo cáo đúng những gì đã làm và chưa làm.

**Nguyên tắc cuối:** Làm đúng và kiểm chứng được quan trọng hơn làm
nhanh hoặc tạo nhiều file. Nếu thiếu thông tin, AI phải hỏi hoặc trình
bày giả định trước khi biến giả định thành code.
