# Car Match – Traffic Puzzle (Builder Take-Home)

Prototype dựng lại cơ chế cốt lõi của **Car Match – Traffic Puzzle** (Grand Games) bằng **Unity 6 (6000.6.8f1)** với 5 màn chơi tăng dần độ khó, dữ liệu tách khỏi code bằng JSON, và công cụ tự kiểm tra màn chơi (**Level Solver**) trong Unity Editor.

---

## Trả lời 4 câu hỏi

### 1. Bạn chọn game nào, và vì sao?
Mình chọn **Car Match – Traffic Puzzle** vì game kết hợp rất gọn hai vòng lặp gây nghiện: **Traffic Escape** (quan sát hướng mũi tên và thứ tự giải phóng xe bị chắn) + **Match-3 Reserve Tray** (áp lực quản lý khay 7 ô). Cơ chế này đủ rõ ràng để dựng chuẩn xác và mượt trong 72 giờ, đồng thời dễ thiết kế độ khó tăng dần theo từng lớp (chắn hướng → áp lực khay → vật cản & xe ẩn màu).

### 2. Bạn làm được gì, chưa làm được gì?
- **Đã làm được:**
  - Core gameplay đúng luật: chạm xe thoát theo hướng mũi tên, rung lắc + âm thanh báo khi bị chắn, xe chạy mượt vào khay 7 ô (tự gom nhóm theo màu), tự động match-3 khi đủ 3 xe cùng màu, kiểm tra Thắng / Thua (đầy khay hoặc deadlock), nút Replay và chuyển màn 1–5.
  - Dữ liệu màn tách hoàn toàn khỏi code bằng JSON (`Assets/Resources/Levels/level_01.json` → `level_05.json`). Thêm màn thứ 6 chỉ cần thêm file `level_06.json`, không cần sửa code.
  - **Điểm cộng:** Công cụ **Level Validator** (`Tools -> Car Match -> Level Validator`) dùng Guided DFS + memoization để tự động kiểm tra tính hợp lệ (bội số 3 theo màu, không trùng/lệch ô) và xác nhận màn chơi có giải được hay không kèm chuỗi bước giải.
  - Âm thanh procedural (`ProceduralAudio.cs`) hoạt động trên mọi nền tảng kể cả WebGL mà không phụ thuộc asset ngoài.
- **Chưa làm được:**
  - Đồ họa còn dùng khối hình học đơn giản (placeholder 3D cubes + hướng mũi tên) thay vì model xe chi tiết và particle VFX.
  - Chưa có các booster phụ như *Undo*, *Shuffle*, *Magnet* hay cơ chế nâng cao như *Tunnel* / *Elevator*.
  - Chưa xuất bản build WebGL lên itch.io/GitHub Pages tự động từ CLI (cần mở Unity Editor để bấm Build & Run WebGL).

### 3. Màn 5 khó hơn màn 1 ở chỗ nào? Bạn tăng độ khó bằng cách nào?
Mỗi màn chỉ thêm **đúng 1 yếu tố mới** để người chơi tự học:
- **Màn 1 (*First Match* – 4×4, 6 xe, 2 màu):** Dạy luật cơ bản: chạm xe → vào khay → ghép 3.
- **Màn 2 (*Clear the Way* – 5×5, 9 xe, 3 màu):** Thêm xe dài `1x2` và các xe chắn hướng nhau — phải giải phóng xe ngoài trước.
- **Màn 3 (*Tray Pressure* – 5×5, 15 xe, 5 màu):** Nhiều xe rút được ngay nhưng khay chỉ có 7 ô — rút bừa nhiều màu sẽ kẹt khay và thua.
- **Màn 4 (*Walls & Mystery* – 6×6, 18 xe, 6 màu):** Thêm **tường chắn (`wall`)** và **xe ẩn màu (`isMystery`)** chỉ lộ màu khi đường thoát hết bị chắn.
- **Màn 5 (*Grand Jam* – 6×6, 24 xe, 6 màu):** Tổng hợp xe `1x2` chắn chéo nhiều lớp, tường chia làn, 4 xe ẩn màu và nhiều màu mồi khiến người chơi phải tính trước 3–4 bước để không chạm ngưỡng 7 ô.

### 4. Nếu có thêm 1 tuần, bạn làm gì trước tiên?
1. **Model & Game Feel:** Thay khối hộp bằng low-poly car + hiệu ứng particle khi nổ match-3, vệt bánh xe và camera shake nhẹ.
2. **Booster & Undo:** Thêm nút *Undo* (rút xe gần nhất từ khay trả lại bàn) và *Magnet* (hút đủ bộ 3).
3. **Level Editor trực quan:** Cho phép click trực tiếp trên lưới trong Unity Editor để đặt xe/tường, tự động chạy Solver realtime khi thiết kế màn mới.

---

## Cách chạy & Thêm màn chơi mới

- **Chơi trong Unity:** Mở project bằng Unity `6000.6.8f1`, mở bất kỳ scene nào (ví dụ `Assets/Scenes/SampleScene.unity`) và nhấn **Play** (`GameController` tự khởi tạo toàn bộ bàn chơi và UI).
- **Kiểm tra toàn bộ màn (Level Solver):** Trên thanh menu Unity chọn `Tools -> Car Match -> Level Validator`.
- **Thêm màn thứ 6 (không sửa code):** Tạo file `Assets/Resources/Levels/level_06.json` theo đúng cấu trúc `level_05.json`, game sẽ tự nạp thêm nút màn `6` trên thanh chọn màn.
- **Tài nguyên sử dụng:**
  - Model xe 3D dùng chung duy nhất 1 file `Low_Poly_Vehicles_car01.fbx` (39 KB) từ gói miễn phí **3D Low Poly Car Game Asset Pack** của *Devil's Work.shop* (Ajay Karat — https://devilsworkshop.itch.io/3d-low-poly-car-game-asset-pack-vehicles-free, kèm `Assets/Resources/Models/License.txt`).
  - Bàn cờ, khay chờ, UI và âm thanh (`ProceduralAudio.cs`) tự dựng bằng Unity Primitives & procedural audio.

Xem nhật ký sử dụng AI tại [AI_LOG.md](AI_LOG.md).
