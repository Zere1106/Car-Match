# Nhật ký sử dụng AI

| Việc | Công cụ | AI làm gì | Bạn phải sửa gì |
| :--- | :--- | :--- | :--- |
| Khung logic Core (`PuzzleState`) | Antigravity (Gemini) | Viết hàm kiểm tra đường thoát, khay 7 ô gom màu và kiểm tra deadlock | Tách khỏi `MonoBehaviour` thành pure C# để dùng chung cho runtime & Editor Solver; bỏ cơ chế mũi tên 4 hướng, chuyển sang luật hàng dọc chạy thẳng xuống đúng với gameplay thực tế |
| Thuật toán kiểm tra màn (`LevelSolver`) | Antigravity (Gemini) | Viết bộ giải BFS ban đầu để tìm đường thắng | BFS bị bùng nổ trạng thái (>120.000 states) từ màn 3 (15 xe); đổi sang Guided DFS ưu tiên màu đang có trong khay, giảm xuống còn 6–39 states |
| Nạp dữ liệu JSON trên WebGL | Antigravity (Gemini) | Đề xuất đọc `StreamingAssets` bằng `System.IO.File` | `File.ReadAllText` không chạy đồng bộ trên WebGL; chuyển sang `Resources.LoadAll<TextAsset>("Levels")` để chạy ổn định mọi nền tảng |
| Xử lý Input trên Unity 6 | Antigravity (Gemini) | Dùng `Input.GetMouseButtonDown(0)` cho raycast | Project cài sẵn `com.unity.inputsystem`; bổ sung nhánh `#if ENABLE_INPUT_SYSTEM` dùng `Pointer.current` và `InputSystemUIInputModule` |
| Chuẩn hóa model xe 3D (`car01.fbx`) | Antigravity (Gemini) | Scale theo `Renderer.bounds` sau khi xoay `VisualPivot` và nhuộm màu toàn bộ mesh | Đo `Bounds` sau khi xoay làm xe quay ngang bị giãn dài/dẹt lệch trục; sửa lại đo trước khi xoay + dùng uniform scale, và tạo `car01_white.png` tách riêng thân xe với bánh xe |
| Lỗi `ArgumentOutOfRangeException` ở Màn 3 | Antigravity (Gemini) | Xóa 3 xe trong khay theo `matchStart` khi animation hoàn tất | Khi tap nhanh liên tiếp lúc xe trước đang bay, `_trayCars.Count` tạm vượt 7 ô gây crash ở `slotIdx`; clamp chỉ số khay và xóa theo `matchedColor` của các xe đã hạ cánh |
| Prop 3D bãi đỗ xe (`Forma`) | Forma MCP | Sinh `traffic_cone.obj` và `wheel_stop.obj` watertight | Tự kiểm tra hướng Y-up, kích thước khớp `CellSize` và bố trí lại sân nhựa đường + vỉa hè 3 mặt + vạch đường thoát |
| Thiết kế & kiểm chứng 5 màn JSON | Antigravity (Gemini) | Sinh cấu trúc JSON cho 5 màn tăng độ khó | Chạy `dotnet` console harness kiểm tra trùng tọa độ, bội số 3 theo màu, bỏ xe dài `1x2` và xác nhận 5/5 màn giải được |
