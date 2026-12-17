# Car Match – Traffic Puzzle (Builder Take-Home)

Prototype dựng lại cơ chế cốt lõi của **Car Match – Traffic Puzzle** (Grand Games) bằng **Unity 6 (6000.6.8f1)** với 5 màn chơi tăng dần độ khó, dữ liệu tách khỏi code bằng JSON, và công cụ tự kiểm tra màn chơi (**Level Solver**) trong Unity Editor.

---

## Trả lời 4 câu hỏi

### 1. Bạn chọn game nào, và vì sao?
Mình chọn **Car Match – Traffic Puzzle** vì game kết hợp rất gọn hai vòng lặp gây nghiện: **Traffic Escape** (quan sát hàng xe đang đỗ, giải phóng xe đầu hàng để mở khóa xe phía sau) + **Match-3 Reserve Tray** (áp lực quản lý khay 7 ô). Cơ chế này đủ rõ ràng để dựng chuẩn xác và mượt trong 72 giờ, đồng thời dễ thiết kế độ khó tăng dần theo từng lớp (mở khóa cột → áp lực khay → xe ẩn màu `?`).

### 2. Bạn làm được gì, chưa làm được gì?
- **Đã làm được:**
  - Core gameplay đúng luật: toàn bộ xe xếp theo hàng dọc quay đầu xuống khay; chỉ xe ở **đầu hàng** mới được phép chạy thẳng xuống để vào khay 7 ô; khi xe trước rời đi, xe phía sau tự động mở khóa; khay tự gom nhóm theo màu và ghép bộ 3; có rung lắc + âm thanh báo khi bấm xe bị khóa, kiểm tra Thắng / Thua, nút Replay và chuyển màn 1–5.
  - Dữ liệu màn tách hoàn toàn khỏi code bằng JSON (`Assets/Resources/Levels/level_01.json` → `level_05.json`). Thêm màn thứ 6 chỉ cần thêm file `level_06.json`, không cần sửa code.
  - **Điểm cộng:** Công cụ **Level Validator** (`Tools -> Car Match -> Level Validator`) dùng Guided DFS + memoization để tự động kiểm tra tính hợp lệ (bội số 3 theo màu, không trùng/lệch ô) và xác nhận màn chơi có giải được hay không kèm chuỗi bước giải.
  - Đồ họa 3D nhẹ: dùng chung 1 model xe low-poly (`Low_Poly_Vehicles_car01.fbx`, tách màu thân xe & giữ nguyên kính/lốp qua `car01_white.png`), bãi đỗ xe mặt nhựa có vạch kẻ làn, vỉa hè bê tông 3 mặt, đường thoát nét đứt, prop 3D tạo bằng Forma (`traffic_cone.obj`, `wheel_stop.obj`), xe lái bám mặt đường 3 chặng kèm khói pô (`SmokePuff`), hiệu ứng gộp 3 xe + hạt nổ (`SparkParticle`) và âm thanh procedural (`ProceduralAudio.cs`).
- **Chưa làm được:**
  - Chưa có các booster phụ như *Undo*, *Shuffle*, *Magnet* hay cơ chế nâng cao như *Tunnel* / *Elevator*.
  - Chưa xuất bản link chơi WebGL lên itch.io/GitHub Pages tự động từ CLI (cần bấm Build WebGL trong Unity Editor).

### 3. Màn 5 khó hơn màn 1 ở chỗ nào? Bạn tăng độ khó bằng cách nào?
Mỗi màn chỉ thêm **đúng 1 yếu tố mới** để người chơi tự học:
- **Màn 1 (*First Match* – 4×3, 6 xe, 2 màu):** Dạy luật cơ bản: chạm xe đầu hàng → chạy thẳng xuống khay → ghép 3.
- **Màn 2 (*Unlock the Lane* – 4×4, 9 xe, 3 màu):** Xếp nhiều xe trong cùng cột — phải giải phóng xe đầu hàng để mở khóa xe phía sau.
- **Màn 3 (*Tray Pressure* – 5×4, 15 xe, 5 màu):** Nhiều cột có thể rút ngay nhưng khay chỉ có 7 ô — rút bừa nhiều màu sẽ kẹt khay và thua.
- **Màn 4 (*Mystery Cars* – 5×5, 18 xe, 6 màu):** Thêm **xe ẩn màu (`?`)** nằm sau xe đầu hàng, chỉ lộ màu thật khi xe phía trước rời đi.
- **Màn 5 (*Grand Jam* – 6×5, 24 xe, 6 màu):** Tổng hợp hàng đợi sâu 4 xe/cột, 6 xe ẩn màu (`?`) và nhiều màu mồi khiến người chơi phải tính trước 3–4 bước để không chạm ngưỡng 7 ô.

### 4. Nếu có thêm 1 tuần, bạn làm gì trước tiên?
1. **Đồ họa, Skin xe & UI hoàn chỉnh:** Mở khóa thêm nhiều skin/mẫu xe (`car02`, `car03`, `pickup`, `bus`...), nâng cấp vật liệu/ánh sáng 3D, icon UI sắc nét và hiệu ứng chuyển cảnh mượt mà.
2. **Tăng cảm giác & Hiệu ứng chơi (Game Feel):** Tinh chỉnh easing chuyển động xe, thêm vệt bánh xe, rung nhẹ camera khi chạm xe bị khóa và hiệu ứng nổ match-3 bắt mắt hơn.
3. **Màn hình chờ, Màn hình chọn Level & Tách Scene:** Bổ sung Splash/Title Screen, Level Select Map (lưu tiến độ qua màn) và tách các Scene rõ ràng (`MenuScene`, `GameplayScene`).
4. **Mở rộng nhiều Level & Booster:** Thiết kế thêm nhiều màn chơi hơn (20+ màn với *Tunnel* / *Breakable Crate*), thêm *Undo* / *Magnet* và công cụ đặt xe trực tiếp trên lưới có Solver chạy realtime.

---

## Cách chạy & Thêm màn chơi mới

- **Chơi trong Unity:** Mở project bằng Unity `6000.6.8f1`, mở bất kỳ scene nào (ví dụ `Assets/Scenes/SampleScene.unity`) và nhấn **Play** (`GameController` tự khởi tạo toàn bộ bàn chơi và UI).
- **Kiểm tra toàn bộ màn (Level Solver):** Trên thanh menu Unity chọn `Tools -> Car Match -> Level Validator`.
- **Thêm màn thứ 6 (không sửa code):** Tạo file `Assets/Resources/Levels/level_06.json` theo đúng cấu trúc `level_05.json`, game sẽ tự nạp thêm nút màn `6` trên thanh chọn màn.
- **Tài nguyên sử dụng:**
  - Model xe 3D dùng chung duy nhất 1 file `Low_Poly_Vehicles_car01.fbx` (39 KB) + texture `car01_white.png` (chỉnh vùng sơn đỏ thành trắng để nhuộm màu động) từ gói miễn phí **3D Low Poly Car Game Asset Pack** của *Devil's Work.shop* (Ajay Karat — https://devilsworkshop.itch.io/3d-low-poly-car-game-asset-pack-vehicles-free, kèm `Assets/Resources/Models/License.txt`).
  - Prop 3D bãi đỗ xe (`traffic_cone.obj`, `wheel_stop.obj`) tạo bằng **Forma**; mặt đường, UI và âm thanh (`ProceduralAudio.cs`) tự dựng bằng Unity Primitives & procedural audio.

Xem nhật ký sử dụng AI tại [AI_LOG.md](AI_LOG.md).
