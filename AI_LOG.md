# Nhật ký sử dụng AI

| Việc | Công cụ | AI làm gì | Bạn phải sửa gì |
| :--- | :--- | :--- | :--- |
| Logic game (`PuzzleState`) | Antigravity | Sinh code kiểm tra 4 hướng mũi tên | Đổi sang luật hàng dọc chạy thẳng xuống đúng bản gốc; tách pure C# dùng chung cho Solver |
| Bộ kiểm tra màn (`LevelSolver`) | Antigravity | Viết thuật toán BFS tìm đường thắng | BFS nổ >120.000 states từ Màn 3; đổi sang Guided DFS giảm còn 6–39 states, thêm check trùng ô/ID |
| Đọc JSON trên WebGL | Antigravity | Đề xuất đọc `StreamingAssets` bằng `File` | WebGL không đọc `File` đồng bộ được; chuyển sang `Resources.LoadAll<TextAsset>("Levels")` |
| Input trên Unity 6 | Antigravity | Dùng `Input.GetMouseButtonDown(0)` | Project bật New Input System nên lỗi; thêm nhánh `Pointer.current` và `InputSystemUIInputModule` |
| Model xe 3D (`car01.fbx`) | Antigravity | Scale theo `bounds` sau khi xoay, nhuộm cả mesh | Xe ngang bị giãn lệch trục và lốp bị tô màu; đổi sang uniform scale trước khi xoay, tách màu qua `car01_white.png` |
| Crash Màn 3 khi tap nhanh | Antigravity | Xóa xe trong khay theo index `matchStart` cũ | Tap nhanh làm `_trayCars` vượt 7 ô gây `ArgumentOutOfRangeException`; clamp slot và xóa theo màu xe đã hạ cánh |
| Kẹt bộ 3 khi xe tới lệch thứ tự | Antigravity | Chỉ kiểm tra match-3 trên callback của xe thứ 3 (`didMatch`) | Bấm nhanh khiến xe 3 tới khay trước xe 1–2 làm bộ 3 không xóa; đổi sang `TryClearArrivedTrios()` quét lại mỗi khi có xe hạ cánh |
| Đường chạy xe vào khay | Antigravity | Cho xe bay vòng cung từ bãi vào khay | Bay vòng cung hay đâm/đè lên xe khác trong khay; đổi sang chạy bám mặt đường 3 chặng (`roadCenterZ`), bo cua `Slerp`, nhún nhẹ và thêm khói pô |
| Prop 3D bãi xe | Forma MCP | Sinh `traffic_cone.obj` và `wheel_stop.obj` | Chỉnh hướng Y-up, scale khớp `CellSize`, dựng thêm mặt đường nhựa, vỉa hè 3 mặt và vạch thoát |
| Shader hồng trên WebGL | Antigravity | Dùng `CreatePrimitive` tạo mặt sân & khay | WebGL URP bị strip shader mặc định khiến sân màu hồng; lấy shader URP từ `traffic_cone` gán cho toàn bộ `CreateBox` |
| Căn nút UI khi thua | Antigravity | Ẩn nút `Next` nhưng giữ nguyên vị trí `Replay` | Nút `Replay` bị lệch trái khi thua (`TRAY FULL!`); tự động căn giữa `x = 0` khi ẩn `Next` |
| Thiết kế 5 màn JSON | Antigravity | Gợi ý cấu hình 5 màn tăng dần độ khó | Bỏ xe dài `1x2` theo feedback thực tế, chạy `dotnet` kiểm tra không trùng ô và 5/5 màn giải được |
