# Thư mục minh chứng ảnh màn hình (`screenshots`)

Sinh viên tự chạy các lệnh trong `README.md` trên máy cá nhân và lưu ảnh chụp màn hình vào thư mục này trước khi nộp bài:

1. `01-calc-server-running.png`: Terminal chạy `CalcGrpcService` tại `http://localhost:5200` (kèm log `[Server] da gui dong ...` và thông báo cancel khi hết deadline).
2. `02-calc-client-results.png`: Terminal chạy `CalcGrpcClient` hiển thị 4 phép tính (`Add`, `Subtract`, `Multiply`, `Divide`), trường hợp chia cho 0 (`InvalidArgument`), `DeadlineExceeded`, `Cancelled` và Server Streaming bảng cửu chương 7.
3. `03-edusubmit-3-terminals.png`: 3 cửa sổ chạy `Grading.GrpcService` (`:5101`), `Submission.GrpcApi` (`:5000`), và kết quả gửi request `POST /api/submissions` (qua `requests.http` hoặc PowerShell).
4. `04-edusubmit-grpc-client-bt1.png`: Terminal chạy `Submission.GrpcClient` hiển thị số đo JSON/Protobuf (`134 B` vs `79 B`) và kết quả **BT1 `GetSubmissionHistory`** (`SV001`, `SV002`, `SV999`, `student_id` rỗng).
5. `05-edusubmit-503-stopped.png`: Kết quả `503 Service Unavailable` khi tắt `Grading.GrpcService` và gửi lại Ca 6 trong `requests.http`.
