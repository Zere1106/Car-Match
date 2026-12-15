# Nhật ký sử dụng AI

| Việc | Công cụ | AI làm gì | Bạn phải sửa gì |
| :--- | :--- | :--- | :--- |
| Khung logic Core (`PuzzleState`) | Antigravity (Gemini) | Viết hàm kiểm tra đường thoát theo hướng, khay 7 ô gom màu và kiểm tra deadlock | Tách phần logic khỏi `MonoBehaviour` thành pure C# để dùng chung cho cả runtime và Editor Solver |
| Thuật toán kiểm tra màn (`LevelSolver`) | Antigravity (Gemini) | Viết bộ giải BFS ban đầu để tìm đường thắng | BFS bị bùng nổ trạng thái (>120.000 states) từ màn 3 (15 xe); phải đổi sang Guided DFS ưu tiên màu đang có trong khay, giảm xuống còn 6–25 states |
| Nạp dữ liệu JSON trên WebGL | Antigravity (Gemini) | Đề xuất đọc `StreamingAssets` bằng `System.IO.File` | `File.ReadAllText` không chạy đồng bộ trên WebGL; chuyển sang `Resources.LoadAll<TextAsset>("Levels")` để chạy ổn định mọi nền tảng |
| Xử lý Input trên Unity 6 | Antigravity (Gemini) | Dùng `Input.GetMouseButtonDown(0)` cho raycast | Project cài sẵn `com.unity.inputsystem`, dễ lỗi khi tắt Legacy Input; bổ sung nhánh `#if ENABLE_INPUT_SYSTEM` dùng `Pointer.current` và `InputSystemUIInputModule` |
| Animation khay & Match-3 | Antigravity (Gemini) | Gọi xóa 3 xe trong khay ngay khi vừa chạm | Nếu người chơi tap liên tiếp nhiều xe khi xe trước đang bay, dễ lệch index; thêm `_inFlightCount` và xử lý pop-destroy sau khi xe đáp vào khay |
| Thiết kế & kiểm chứng 5 màn JSON | Antigravity (Gemini) | Sinh cấu trúc JSON cho 5 màn tăng độ khó | Chạy `dotnet` console harness kiểm tra trùng tọa độ, bội số 3 theo màu và xác nhận 5/5 màn đều giải được |
