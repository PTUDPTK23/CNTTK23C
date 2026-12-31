# Bài 6: Xử lý bất đồng bộ với hàng đợi (RabbitMQ) và Worker Service

- **Sinh viên**: Nguyễn Thanh Sơn — `dtc245200486`
- **Cấu trúc**:
  - `TaskQueueDemo/`: `Messaging.Contracts`, `MessageSender`, `TaskProcessor`
  - `AsyncQueueSubmissionSystem/`: `EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`, `Notification.Worker`, `requests.http`

---

## 1. Giải thích (3 câu theo yêu cầu)

### Câu 1: Vì sao `POST /api/submissions` trả `202 Accepted` thay vì `200 OK`?
- Trong Bài 5 (gRPC đồng bộ), `Submission.GrpcApi` chờ `Grading.GrpcService` chấm xong mới trả `200 OK`, nên nếu chấm bài mất vài giây đến vài phút thì kết nối HTTP bị giữ lâu, dễ quá tải hoặc lỗi `503` khi dịch vụ chấm tắt.
- Ở Bài 6 (bất đồng bộ với RabbitMQ), `Submission.Api` chỉ cấp `submissionId`, đóng gói `GradingJobMessage` đẩy vào hàng đợi `edusubmit.grading.jobs` (`Persistent = true`), rồi trả ngay **`202 Accepted`** kèm `status: "Processing"` và `statusUrl` sau vài mili giây. Việc chấm bài chuyển sang tiến trình nền `Grading.Worker`.

### Câu 2: Luồng 5 bước xử lý bất đồng bộ & ý nghĩa `Ready` / `Unacked`
```text
[1] Máy khách ──POST /api/submissions──▶ [Submission.Api :5000]
                                                │
[2] Máy khách ◀─202 Accepted + statusUrl────────┤
                                                ▼ [3] BasicPublishAsync (JSON, Persistent=true)
                                       [RabbitMQ :5672]
                                       queue: edusubmit.grading.jobs
                                                │
                                                ▼ [4] deliver (autoAck: false, prefetch: 1)
                                       [Grading.Worker] (chấm 2s)
                                                │
                                                ▼ [5] BasicAckAsync sau khi chấm xong
```
- **`Ready`**: Số thông điệp đang nằm chờ trong hàng đợi, chưa có worker nào nhận.
- **`Unacked`**: Số thông điệp đã được giao cho worker xử lý nhưng worker chưa gửi `BasicAckAsync` (nếu worker tắt giữa chừng, broker tự trả về `Ready` và giao lại cho worker khác).

### Câu 3: Nhiều worker chia việc (BT2) & vì sao `Notification.Worker` không nên nghe chung hàng đợi (BT4)
- **BT2 (3 `Grading.Worker` cùng lúc nhận 10 bài)**: Với `prefetchCount = 1` và `autoAck = false` (mô hình *competing consumers*), mỗi bài chỉ được giao cho đúng **một** worker rảnh tiếp theo:
  - `W1`: 4 bài (`1001`, `1004`, `1007`, `1010`)
  - `W2`: 3 bài (`1002` `priority=3`, `1005`, `1008`)
  - `W3`: 3 bài (`1003`, `1006`, `1009`)
  - Tổng 10 bài không trùng, không sót.
- **BT4 (`Notification.Worker` nghe cùng queue `edusubmit.grading.jobs`)**: Khi chạy chung với `Grading.Worker`, RabbitMQ vẫn chia việc luân phiên giữa hai bên (`Notification.Worker` nhận `1003`, `1004` rồi `ack` xóa mất bài trước khi chấm). **Cách sửa**: dùng mô hình Pub/Sub với **`fanout` exchange** (Bài 7) để mỗi dịch vụ (`Grading`, `Notification`, `Audit`) có một **hàng đợi riêng** nhận bản sao sự kiện độc lập.

---

## 2. Ảnh chạy đúng (`CD1`, `CD2`)
- **CD1 — API (`:5000`), `Grading.Worker` và `TaskQueueDemo` chạy thật** (`202 Accepted`, `priority=3`, `priority=9 -> 400`, `TaskProcessor` ack):
  ![CD1](anh/CD1.png)
- **CD2 — Trang quản trị RabbitMQ `http://localhost:15672` tab Queues (`Ready`, `Unacked`)**:
  ![CD2](anh/CD2.png)

---

## 3. Bảng phá thử (đã chạy thật và đối chiếu ảnh minh chứng)

| Ca | Thao tác | Dự đoán trước khi chạy | Kết quả thật | Giải thích | Ảnh minh chứng |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **PT1** | Gửi `POST /api/submissions` thiếu `answerText` | API vẫn nhận và trả `202`, nhưng worker gặp lỗi khi xử lý chuỗi `null` và không `ack` được | API trả `HTTP/1.1 202 Accepted` (`#1001`); `Grading.Worker` ném `NullReferenceException` (`chua ack -> Unacked!`); hàng đợi giữ `edusubmit.grading.jobs Ready=0, Unacked=1` | Chưa kiểm tra `AnswerText` ở cửa API nên đẩy thông điệp thiếu trường vào queue; lỗi xảy ra trước `BasicAckAsync` làm thông điệp kẹt ở trạng thái `Unacked` | ![PT1](anh/PT1.png) |
| **PT2** | Tắt RabbitMQ (`docker stop edusubmit-rabbitmq`) rồi `POST /api/submissions` | API không kết nối được tới cổng `5672` của broker và báo lỗi `500` | API trả `HTTP/1.1 500 Internal Server Error` với `RabbitMQ.Client.Exceptions.BrokerUnreachableException` (`SocketException (61): Connection refused`) | Khi dùng hàng đợi, sự phụ thuộc thời gian thực chuyển sang message broker nên tắt broker làm API không publish được | ![PT2](anh/PT2.png) |
| **PT3** | Tắt nóng `Grading.Worker` (`W1`, `GRADING_DELAY_SECONDS=12`) giữa lúc đang chấm, rồi bật `W2` | Lúc `W1` đang chấm sẽ thấy `Unacked = 1`; khi `W1` bị tắt, broker trả bài về `Ready = 1` và giao lại cho `W2` | Trước khi tắt `W1`: `edusubmit.grading.jobs Ready=0, Unacked=1`. Sau khi tắt `W1`: `Ready=1, Unacked=0`; bật `W2` nhận `#1001 GIAO LAI`, chấm xong và hàng đợi về `0 0` | Nhờ `autoAck: false`, broker chỉ xóa thông điệp khi nhận `BasicAckAsync`; kết nối TCP đứt trước `ack` sẽ kích hoạt giao lại (*at-least-once*) | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) |
| **PT4** | Tắt toàn bộ worker, nộp 3 bài qua `POST /api/submissions`, sau đó bật lại `Grading.Worker` | Cả 3 bài đều nhận `202 Accepted` và nằm chờ ở `Ready = 3`; bật lại worker sẽ chấm lần lượt về `0` | Khi worker tắt: 3 lần `HTTP/1.1 202 Accepted` (`1001..1003`), queue giữ `Ready=3, Unacked=0`. Sau khi bật `W1`: chấm đủ 3 bài (`tong 1..3`), queue về `Ready=0, Unacked=0` | Hàng đợi bền (`durable: true`) + `Persistent = true` lưu giữ thông điệp khi consumer tạm ngừng (**tách rời thời gian**) | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |
