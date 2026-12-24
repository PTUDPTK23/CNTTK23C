# Bài 6 – RabbitMQ & Worker Service (`AsyncQueueSubmissionSystem`)

- **Sinh viên:** Chu Thị Thảo — **MSSV:** `dtc245200040`
- **Nhánh:** `bai6-dtc245200040`
- **Container RabbitMQ:** `rabbitmq-bai6` (`localhost:5672`, quản trị `http://localhost:15672`)
- **Commit chụp minh chứng (bản cơ bản trước BT1):** `dab67e5`
- **Commit bộ 8 ảnh minh chứng (`anh/`):** `74a349b`
- **Commit bổ sung validate BT1 (`Submission.Api`):** `10d79a3`

## 1. Cấu trúc solution

- **`TaskQueueDemo/`:** demo hàng đợi cơ bản (`Messaging.Contracts`, `MessageSender`, `TaskProcessor`); bộ ảnh minh chứng lưu tại `images/P2_01_ProjectStructure.png` → `images/P2_21_RequeueTrue.png`.
- **`AsyncQueueSubmissionSystem/`:** hệ thống nộp và chấm bài bất đồng bộ (`EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`); kiểm thử bằng `requests.http` và bộ 8 ảnh minh chứng lưu tại `anh/`.

## 2. Giải thích ngắn gọn

1. **Vì sao tách `Submission.Api` và `Grading.Worker` qua RabbitMQ?**  
   API chỉ kiểm tra đầu vào, đẩy thông điệp vào hàng đợi `edu.submission.queue` rồi trả ngay `202 Accepted` mà không phải chờ thời gian chấm bài. Worker chạy nền độc lập giúp giảm độ trễ phản hồi API, tránh nghẽn luồng web và dễ mở rộng thêm worker khi lượng bài nộp tăng.
2. **Ý nghĩa của `durable: true`, `Persistent = true` và `autoAck: false` (manual ACK)?**  
   `durable: true` kết hợp `Persistent = true` giúp định nghĩa hàng đợi và thông điệp không bị mất khi RabbitMQ khởi động lại. `autoAck: false` đảm bảo broker chỉ xóa thông điệp sau khi `Grading.Worker` xử lý xong và chủ động gửi ACK; nếu worker gặp lỗi trước khi ACK hoặc tắt đột ngột, thông điệp vẫn ở trạng thái `Unacked` hoặc được giao lại thay vì mất bài.
3. **Điều gì xảy ra khi worker bị tắt đột ngột trong lúc đang chấm?**  
   Khi `W1` đang giữ thông điệp (chưa ACK) rồi dừng kết nối, RabbitMQ tự thu hồi thông điệp từ `Unacked` về `Ready`. Khi `W2` khởi động và kết nối lại, broker giao lại đúng thông điệp đó kèm cờ `Redelivered` (log in `GIAO LAI`), đảm bảo bài nộp không bị bỏ sót.

## 3. Kết quả chạy cơ bản (`CD1`, `CD2`)

| Mã ảnh | Thao tác | Kết quả thật trên máy | Commit |
| :--- | :--- | :--- | :--- |
| `CD1` | Nộp **Ca 2** hợp lệ (`requests.http`), worker chấm và gọi callback | `202 Accepted` (`735ms`), ID `b4e6d53b6d5547b594f4346c83db0d3e`; `Grading-Worker-1` callback `200`, `Score: 10`; `list_queues`: `0 0 true` | `dab67e5` |
| `CD2` | Trang quản trị RabbitMQ tab **Queues and Streams** + `list_queues` | `edu.submission.queue` (`classic`, bền vững `D`, `running`), `Ready = 0`, `Unacked = 0`, `Total = 0` (`2026-12-18 18:02:41`); `list_queues`: `0 0 true` | `dab67e5` |

![CD1](anh/CD1.png)
![CD2](anh/CD2.png)

## 4. Bảng phá thử (`PT1`–`PT4`)

| Ca | Thao tác | Dự đoán | Kết quả thật trên máy | Minh chứng |
| :--- | :--- | :--- | :--- | :--- |
| **PT1** | Gửi **Ca 5** thiếu `answerText` (bản `dab67e5` chưa validate) | API vẫn `202`, worker lỗi trước khi ACK, giữ `Unacked = 1` | API trả `202 Accepted` (`112ms`), ID `d5a35e206e7344c299e1b808db132b44`; `Grading-Worker-1` ném `System.NullReferenceException` tại `Worker.cs:line 65` (chưa ACK); `list_queues`: `0 0 true` → **`0 1 true`** | `anh/PT1.png` |
| **PT2** | Tắt broker bằng `docker stop rabbitmq-bai6` rồi gửi **Ca 7** | API không kết nối được RabbitMQ, trả `500` kèm `BrokerUnreachableException` | Phản hồi `500 Internal Server Error` (`4036ms`), `RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable` (`127.0.0.1:5672`, `SocketException (10061)`) | `anh/PT2.png` |
| **PT3** | Chạy `W1` (`DelaySeconds=120`), gửi **Ca 2**, tắt `W1` khi đang chấm rồi bật `W2` (`DelaySeconds=2`) | Khi `W1` giữ bài: `Unacked = 1`; sau khi tắt `W1`: về `Ready = 1`; `W2` nhận lại với `GIAO LAI` | `PT3a`: Ca 2 `202 Accepted` (`199ms`), ID `9cdc7540871c469bafb69706345e917d`, `W1` giữ `(cham 120s)`, `list_queues`: `0 0 true` → **`0 1 true`**. `PT3b`: tắt `W1` → **`1 0 true`**; `W2` nhận lại đúng ID trên, in **`GIAO LAI (cham 2s)`**, callback `200` (`233.8595ms`), `Score: 10` | `anh/PT3a.png`, `anh/PT3b.png` |
| **PT4** | Tắt `W2`, gửi **Ca 2** liên tiếp 3 lần, sau đó bật lại `Grading-Worker-1` | Khi tắt worker: `Ready = 3`; bật lại worker: xử lý hết về `Ready = 0` | `PT4a`: `W2 da dung.`, phản hồi cuối `202 Accepted` (`119ms`, ID `b3c0f37e7dc74512b5b6283b0b487756`), `list_queues`: `1 0 true` → **`3 0 true`**. `PT4b`: `Grading-Worker-1` xử lý xong (hiển thị bài cuối ID trên, callback `200`, `Score: 10`), `list_queues`: `3 0 true` → **`0 0 true`** | `anh/PT4a.png`, `anh/PT4b.png` |

![PT1](anh/PT1.png)
![PT2](anh/PT2.png)
![PT3a](anh/PT3a.png)
![PT3b](anh/PT3b.png)
![PT4a](anh/PT4a.png)
![PT4b](anh/PT4b.png)

## 5. Cập nhật BT1 sau khi chụp minh chứng

Sau commit `dab67e5`, commit `10d79a3` đã bổ sung validate trong `Submission.Api` (`POST /api/submissions`):

- Trả `400 Bad Request` nếu `assignmentId`, `studentId` hoặc `answerText` bị `null`/rỗng/khoảng trắng.
- Trả `400 Bad Request` nếu `priority` ngoài khoảng `1..3`.
- Chuẩn hóa các trường chuỗi bằng `.Trim()` trước khi đóng gói gửi vào RabbitMQ.
- Giữ nguyên hành vi ném `BrokerUnreachableException` (HTTP `500`) khi broker dừng hoạt động như đã kiểm chứng ở **PT2**.