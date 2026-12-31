# Bài 8 – Vận hành hệ thống phân tán (Docker Compose, quan sát và xử lý lỗi)

- **Họ và tên:** Vũ Ngọc Anh Thuyên
- **Lớp:** CNTT K23C
- **MSSV:** `dtc245200428` (`IdBase = 42800`, mã đầu tiên `42801`)
- **Môn học:** Phát triển ứng dụng phân tán

---

## Phần 4 – Phá thử PT1–PT4 (Dự đoán trước khi chạy)

### PT1 – OpsDemo: Backend làm xong nhưng “mất phản hồi”

| Mục | Nội dung |
| :--- | :--- |
| **PT1a (Ca 12 → 13 → 16, không có `Idempotency-Key`) — Dự đoán & lý do** | Khi bật `lose-reply` 1 lần rồi gửi `POST /api/jobs` **không có** `Idempotency-Key`, ở lần gọi đầu tiên `BackendWorker` vẫn tạo task mới trong `TaskStore` rồi mới trả HTTP `500` giả lập mất phản hồi. Do `WebApi` dùng `AddStandardResilienceHandler` (mặc định retry cả `POST` khi gặp HTTP `500`), `WebApi` sẽ tự động thử lại lần thứ 2; lúc này `fault` đã hết lượt nên `BackendWorker` nhận yêu cầu thứ 2 và tạo thêm một task nữa (vì không có `Idempotency-Key` để nhận diện trùng). Kết quả dự đoán: người dùng nhận HTTP `201 Created`, nhưng trong `GET /api/tasks` sẽ xuất hiện **2 task** cho cùng 1 `jobId` (trùng lặp dữ liệu). |
| **PT1a — Kết quả thật & giải thích** | **Kết quả thật:** `POST /api/jobs` (ca 13, không khóa) gán `jobId = 42802`. Lần gọi đầu gặp lỗi giả lập `lose-reply` (HTTP `500`), log `webapi` ghi `[dtc245200428] Thu lai lan 1 sau 1111 ms. Ly do: HTTP 500`, sau đó retry thành công trả `201 Created` sau `1142 ms` (`taskNo = 2`, `replay = false`). Gọi `GET /api/tasks` (ca 16) thấy `count = 2` với **2 task** cùng `jobId = 42802` (`taskNo = 1` và `taskNo = 2`, tiêu đề `"Nop bai khong co khoa"`).<br>**Đối chiếu dự đoán & giải thích:** Đúng hoàn toàn với dự đoán. `lose-reply` là **lỗi bỏ sót khi gửi (send-omission)**: `BackendWorker` đã xử lý xong và lưu `taskNo = 1` nhưng cố tình trả `500` như thể phản hồi bị mất trên đường về. `WebApi` dùng `AddStandardResilienceHandler` nên mặc định retry cả `POST` khi nhận `500`; vì không có `Idempotency-Key`, `BackendWorker` không nhận ra yêu cầu gửi lại nên tạo thêm `taskNo = 2` trùng lặp. ![PT1a](anh/PT1a.png) |
| **PT1b (Ca 14 → 15 → 16, có `Idempotency-Key: dtc245200428-bai-01`) — Dự đoán & lý do** | Khi bật lại `lose-reply` 1 lần rồi gửi `POST /api/jobs` **có** `Idempotency-Key: dtc245200428-bai-01`, lần gọi đầu `BackendWorker` tạo task mới, lưu ánh xạ khóa vào `_byKey`, rồi trả HTTP `500`. `WebApi` retry lần 2 và chuyển tiếp nguyên header `Idempotency-Key`. `BackendWorker` tìm thấy khóa trong `_byKey` nên không tạo task mới mà trả lại kết quả cũ kèm `replay: true` và HTTP `200 OK`. Kết quả dự đoán: trong `GET /api/tasks` chỉ có **1 task** mới cho `jobId` của ca 15. |
| **PT1b — Kết quả thật & giải thích** | **Kết quả thật:** `POST /api/jobs` (ca 15, có `Idempotency-Key: dtc245200428-bai-01`) gán `jobId = 42803`. Lần gọi đầu gặp `lose-reply` (HTTP `500`), log `webapi` ghi `[dtc245200428] Thu lai lan 1 sau 1362 ms. Ly do: HTTP 500`, sau đó retry thành công trả `200 OK` sau `1370 ms` (`taskNo = 3`, `replay = true`). Gọi `GET /api/tasks` (ca 16) thấy `count = 3` (tăng thêm đúng **1 task** `taskNo = 3`, `jobId = 42803`, `"Nop bai co khoa"`).<br>**Đối chiếu dự đoán & giải thích:** Đúng hoàn toàn với dự đoán. Nhờ `WebApi` chuyển tiếp header `Idempotency-Key` qua các lần retry và `BackendWorker` kiểm tra `_byKey` trong `TaskStore.Add`, lần thử lại nhận ra khóa trùng và trả lại kết quả đã lưu (`replay: true`, HTTP `200`) thay vì tạo task thứ 4. Đây chính là **tính lũy đẳng (idempotency)**: gửi lại cùng một thao tác nhiều lần vẫn chỉ tạo ra hiệu ứng như một lần duy nhất. ![PT1b](anh/PT1b.png) |
