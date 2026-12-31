# Bài 6 – Hàng đợi RabbitMQ và Worker Service

**MSSV:** `dtc245200360`  
**Họ và tên:** Đặng Hoàng Anh

## 1. Mục tiêu

Bài thực hành minh họa cách sử dụng RabbitMQ để tách việc tiếp nhận yêu cầu khỏi quá trình xử lý nền:

- Gửi thông điệp vào hàng đợi và xử lý bất đồng bộ.
- Worker nhận thông điệp, xử lý rồi xác nhận bằng `ack`.
- Xử lý thông điệp lỗi bằng `nack`, có thể đưa lại hàng đợi (`requeue=true`) hoặc từ chối (`requeue=false`).
- Quan sát `Ready`, `Unacked`, competing consumers và nhiều worker cùng tiêu thụ một hàng đợi.
- Xây dựng API tiếp nhận bài nộp và Worker chấm bài.

## 2. Công nghệ và yêu cầu

- .NET 10 SDK.
- Docker Desktop.
- RabbitMQ 3 Management.
- RabbitMQ.Client 7.2.2.

Kiểm tra SDK:

```powershell
dotnet --version
```

Các project trong bài sử dụng `net10.0`.

## 3. Cấu trúc bài làm

```text
Bai6/
├── README.md
├── HUONG_DAN.md
├── anh minh chung/
├── TaskQueueDemo/
│   ├── TaskQueueDemo.slnx
│   └── src/
│       ├── Messaging.Contracts/
│       ├── MessageSender/
│       └── TaskProcessor/
└── AsyncQueueSubmissionSystem/
    ├── AsyncQueueSubmissionSystem.slnx
    ├── requests.http
    └── src/
        ├── EduSubmit.Contracts/
        ├── Submission.Api/
        ├── Grading.Worker/
        └── Notification.Worker/
```

## 4. Build chương trình

Mở terminal tại thư mục `Bai6`:

```powershell
dotnet build TaskQueueDemo/TaskQueueDemo.slnx
dotnet build AsyncQueueSubmissionSystem/AsyncQueueSubmissionSystem.slnx
```

<details>
<summary>Minh chứng build thành công</summary>

![Build thành công](<anh minh chung/build thanh cong.png>)

</details>

## 5. Khởi động RabbitMQ

Mở cửa sổ PowerShell thứ nhất:

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Mở trang quản trị:

- URL: http://localhost:15672
- Username: `guest`
- Password: `guest`

RabbitMQ sử dụng cổng `5672` cho kết nối ứng dụng và `15672` cho giao diện quản trị.

![RabbitMQ chạy thành công](<anh minh chung/RabbitMQ chay thanh cong.png>)

---

# PHẦN A – TASKQUEUEDEMO

## 6. Mô tả

Phần này gồm hai chương trình:

| Thành phần | Nhiệm vụ |
|---|---|
| `MessageSender` | Tạo và gửi công việc vào hàng đợi `demo.task.queue`. |
| `TaskProcessor` | Worker nền lắng nghe hàng đợi, xử lý công việc và gửi ACK/NACK. |
| `Messaging.Contracts` | Khai báo tên hàng đợi và cấu trúc `TaskMessage`. |

Hàng đợi được khai báo durable. Thông điệp được gửi với thuộc tính persistent.

## 7. Thí nghiệm gửi 5 công việc

### Bước 1: Gửi 5 công việc

Khi RabbitMQ đang chạy, mở terminal tại `Bai6`:

```powershell
dotnet run --project TaskQueueDemo/src/MessageSender -- 5
```

`MessageSender` gửi 5 thông điệp vào `demo.task.queue` rồi kết thúc, không chờ worker xử lý.

![PowerShell gửi 5 công việc](<anh minh chung/cửa sổ PowerShell có 5 dòng Da gui..png>)

### Bước 2: Quan sát khi chưa bật Worker

Vào RabbitMQ Management → **Queues** → `demo.task.queue`.

Kết quả minh chứng: `Ready = 5`, `Unacked = 0`.

- **Ready:** thông điệp đang chờ được giao cho consumer.
- **Unacked:** thông điệp đã giao cho consumer nhưng chưa được xác nhận.

![Ready 5, Unacked 0](<anh minh chung/httplocalhost15672 (guestguest) → tab Queues → demo.task.queue có Ready = 5, Unacked = 0.png>)

### Bước 3: Bật TaskProcessor

Mở terminal khác:

```powershell
dotnet run --project TaskQueueDemo/src/TaskProcessor
```

Worker nhận từng thông điệp, mô phỏng xử lý rồi gọi `BasicAckAsync`. Sau khi ACK, thông điệp được loại khỏi hàng đợi.

![Worker nhận và hoàn thành 5 công việc](<anh minh chung/log 5 lần Nhanvà Xong - ack..png>)

## 8. Thử nghiệm Priority và NACK

`MessageSender` nhận tham số theo dạng:

```powershell
dotnet run --project TaskQueueDemo/src/MessageSender -- <so-luong> <ten-viec> <priority>
```

Các trường hợp đã có minh chứng:

| Trường hợp | Lệnh | Hành vi |
|---|---|---|
| Công việc thông thường | `dotnet run --project TaskQueueDemo/src/MessageSender -- 5` | Priority mặc định là 1. |
| Công việc ưu tiên 3 | `dotnet run --project TaskQueueDemo/src/MessageSender -- 3 gap 3` | Worker xử lý với thời gian mô phỏng 1 giây. |
| Lỗi tạm thời | `dotnet run --project TaskQueueDemo/src/MessageSender -- 1 tam-thoi` | Lần giao đầu NACK với `requeue=true`; lần giao lại được nhận diện bằng `Redelivered`. |
| Thông điệp hỏng | `dotnet run --project TaskQueueDemo/src/MessageSender -- hong` | JSON không hợp lệ, worker NACK với `requeue=false`. |

Worker đặt `prefetchCount = 1`, do đó mỗi worker chỉ nhận tối đa một thông điệp chưa ACK tại một thời điểm.

![Priority 3, giao lại và thông điệp hỏng](<anh minh chung/cửa sổ TaskProcessor có uu tien 3, GIAO LAI và Thong diep hong..png>)

![RabbitMQ chạy lại thành công trong bước thử nghiệm](<anh minh chung/Bước 3 (TaskQueueDemo). RabbitMQ đã chạy lại thành công.png>)

---

# PHẦN B – EDUSUBMIT

## 9. Mô tả kiến trúc

Phần EduSubmit mô phỏng hệ thống tiếp nhận bài tập và chấm điểm bất đồng bộ.

| Thành phần | Nhiệm vụ |
|---|---|
| `Submission.Api` | Nhận HTTP request, kiểm tra dữ liệu, tạo mã bài nộp và publish công việc. |
| `EduSubmit.Contracts` | Chứa các request/response và message dùng chung. |
| `Grading.Worker` | Nhận công việc từ RabbitMQ, mô phỏng chấm điểm và ACK. |
| `Notification.Worker` | Worker thử nghiệm BT4, cùng nghe hàng đợi chấm bài để quan sát competing consumers. |
| RabbitMQ | Lưu trữ và phân phối công việc giữa API và worker. |

Tên hàng đợi: `edusubmit.grading.jobs`.

### Luồng xử lý

```mermaid
sequenceDiagram
    participant C as Client
    participant A as Submission.Api
    participant Q as RabbitMQ
    participant W as Grading.Worker

    C->>A: POST /api/submissions
    A->>A: Kiểm tra dữ liệu
    A->>A: Tạo submissionId, trạng thái Processing
    A->>Q: Publish GradingJobMessage
    A-->>C: 202 Accepted + statusUrl
    Q->>W: Giao công việc
    W->>W: Mô phỏng chấm điểm
    W->>Q: BasicAck
```

**Lưu ý:** Trong phiên bản hiện tại, `SubmissionStore` chỉ lưu trạng thái `Processing` trong bộ nhớ. Worker có tính điểm và ACK thông điệp nhưng chưa gửi kết quả ngược về API để cập nhật trạng thái. Vì vậy, truy vấn trạng thái vẫn có thể trả về `Processing` sau khi worker đã chấm xong. Đây là phần phản hồi kết quả có thể được hoàn thiện ở bài tiếp theo.

## 10. Chạy Submission.Api và Grading.Worker

### Bước 1: Chạy API

Mở terminal tại `Bai6`:

```powershell
dotnet run --project AsyncQueueSubmissionSystem/src/Submission.Api
```

API chạy tại:

```text
http://localhost:5000
```

![Submission.Api đang chạy](<anh minh chung/Submission.Api.png>)

### Bước 2: Gửi yêu cầu

Sử dụng file `AsyncQueueSubmissionSystem/requests.http` bằng REST Client của VS Code hoặc gửi HTTP request tương ứng.

### Bước 3: Chạy Worker

Mở terminal khác:

```powershell
dotnet run --project AsyncQueueSubmissionSystem/src/Grading.Worker
```

Worker lắng nghe hàng đợi `edusubmit.grading.jobs`, nhận bài, tính điểm theo độ dài câu trả lời và ACK sau khi xử lý.

Quy tắc tính điểm hiện được cài đặt:

| Độ dài `AnswerText` | Điểm |
|---|---:|
| Từ 80 ký tự trở lên | 10 |
| Từ 40 đến 79 ký tự | 8 |
| Từ 12 đến 39 ký tự | 6 |
| Dưới 12 ký tự | 3 |

![Grading.Worker chấm bài](<anh minh chung/Cửa sổ worker có các dòng Da cham submission.png>)

## 11. Vì sao API trả về HTTP 202 Accepted?

HTTP `202 Accepted` có nghĩa là máy chủ đã tiếp nhận yêu cầu nhưng chưa hoàn thành xử lý.

Trong bài này:

1. Client gửi bài nộp đến API.
2. API kiểm tra dữ liệu.
3. API tạo `submissionId` và trạng thái ban đầu `Processing`.
4. API gửi `GradingJobMessage` vào RabbitMQ.
5. API trả về `202 Accepted` cùng `statusUrl`.
6. Worker xử lý bài độc lập với kết nối HTTP ban đầu.

Khác với `200 OK` dùng khi yêu cầu đã được xử lý thành công và trả kết quả, `202` phù hợp với công việc được tiếp nhận để xử lý sau.

## 12. Kết quả kiểm thử API

Các ảnh dưới đây là minh chứng đã có trong thư mục `anh minh chung`.

| Trường hợp | Endpoint / dữ liệu | Kết quả ghi nhận |
|---|---|---|
| Nộp bài hợp lệ | `POST /api/submissions` | `202 Accepted`, tạo submission `1001`, trạng thái `Processing`. |
| Tra cứu bài đã tạo | `GET /api/submissions/1001` | `200 OK`, trạng thái `Processing`. |
| Tra cứu ID không tồn tại | `GET /api/submissions/9999` | `404 Not Found`. |
| Thiếu `answerText` | `POST /api/submissions` | `400 Bad Request`, thông báo `studentId va answerText la bat buoc.` |
| JSON sai cú pháp | `POST /api/submissions` | `400 Bad Request`. |
| Priority khẩn cấp | `POST /api/submissions`, `priority = 3` | `202 Accepted`, tạo submission `1002`. |
| Priority không hợp lệ | `POST /api/submissions`, `priority = 9` | `400 Bad Request`, chỉ chấp nhận priority từ 1 đến 3. |

### Ảnh minh chứng từng trường hợp

**Nộp bài hợp lệ**

![Nộp bài đúng](<anh minh chung/Nộp bài đúng.png>)

**Tra cứu trạng thái bài 1001**

![Hỏi trạng thái bài 1001](<anh minh chung/Hỏi trạng thái bài 1001 (2).png>)

**Tra cứu bài không tồn tại**

![Bài không tồn tại](<anh minh chung/Hỏi bài không tồn tại.png>)

**Thiếu câu trả lời**

![Nộp thiếu câu trả lời](<anh minh chung/Nộp thiếu câu trả lời.png>)

**Dữ liệu JSON hỏng**

![Gửi dữ liệu hỏng](<anh minh chung/Gửi dữ liệu hỏng.png>)

**Priority 3 – bài khẩn**

![Nộp bài khẩn priority 3](<anh minh chung/Nộp bài khẩn (priority 3).png>)

**Priority 9 – dữ liệu không hợp lệ**

![Priority 9 không hợp lệ](<anh minh chung/Priority sai (9).png>)

## 13. Thí nghiệm nhiều Worker – BT2

Chương trình `Grading.Worker` hỗ trợ đặt tên worker qua biến môi trường `WORKER_NAME`.

Mở ba cửa sổ PowerShell tại thư mục `Bai6`:

**Cửa sổ 1 – W1**

```powershell
$env:WORKER_NAME="W1"
dotnet run --no-build --project AsyncQueueSubmissionSystem/src/Grading.Worker
```

**Cửa sổ 2 – W2**

```powershell
$env:WORKER_NAME="W2"
dotnet run --no-build --project AsyncQueueSubmissionSystem/src/Grading.Worker
```

**Cửa sổ 3 – W3**

```powershell
$env:WORKER_NAME="W3"
dotnet run --no-build --project AsyncQueueSubmissionSystem/src/Grading.Worker
```

Sau đó gửi 10 bài từ một cửa sổ PowerShell khác (API phải đang chạy):

```powershell
1..10 | ForEach-Object {
    Invoke-RestMethod -Method Post `
      -Uri "http://localhost:5000/api/submissions" `
      -ContentType "application/json" `
      -Body '{"assignmentId":1,"studentId":"SV001","answerText":"bai lam thu nghiem"}'
}
```

### Kết quả quan sát được trong ảnh

| Worker | Các bài đã nhận và chấm | Số lượng |
|---|---|---:|
| W1 | 1004, 1007, 1010, 1013 | 4 |
| W2 | 1005, 1008, 1011 | 3 |
| W3 | 1006, 1009, 1012 | 3 |
| **Tổng** | **1004–1013** | **10** |

Kết quả cho thấy ba worker cùng tiêu thụ một hàng đợi theo mô hình **Competing Consumers**. Mỗi thông điệp được giao cho một consumer để xử lý; sau khi xử lý xong, worker ACK thông điệp.

`prefetchCount = 1` giới hạn số thông điệp chưa xác nhận mà mỗi worker nhận tại một thời điểm.

![Kết quả gửi 10 bài](<anh minh chung/Ba cửa sổ W1, W2, W3 sau khi chấm xong/Ảnh chụp màn hình 2026-12-17 163232.png>)

**Worker W1**

![W1](<anh minh chung/Ba cửa sổ W1, W2, W3 sau khi chấm xong/Ảnh chụp màn hình 2026-12-17 163224.png>)

**Worker W2**

![W2](<anh minh chung/Ba cửa sổ W1, W2, W3 sau khi chấm xong/Ảnh chụp màn hình 2026-12-17 163226.png>)

**Worker W3**

![W3](<anh minh chung/Ba cửa sổ W1, W2, W3 sau khi chấm xong/Ảnh chụp màn hình 2026-12-17 163229.png>)

## 14. Thí nghiệm giao lại khi Worker dừng – BT3

Mục tiêu: quan sát thông điệp chưa ACK được RabbitMQ đưa lại hàng đợi khi consumer ngắt kết nối.

Theo mã nguồn, worker chỉ ACK sau khi chấm xong. Nếu worker dừng trước thời điểm ACK, RabbitMQ có thể giao lại thông điệp chưa được xác nhận cho consumer khác.

Các bước thực hiện theo `HUONG_DAN.md`:

1. Tắt tất cả worker.
2. Chạy worker với thời gian chấm dài hơn:

```powershell
$env:GRADING_DELAY_SECONDS="10"
dotnet run --project AsyncQueueSubmissionSystem/src/Grading.Worker
```

3. Nộp một bài trong lúc worker đang xử lý.
4. Quan sát RabbitMQ Management, ghi nhận `Unacked`.
5. Nhấn `Ctrl+C` để dừng worker trước khi ACK.
6. Quan sát thông điệp được trả về trạng thái chờ và bật worker lại để kiểm tra việc giao lại.

**Tình trạng minh chứng:** Thư mục ảnh hiện tại chưa có ảnh riêng thể hiện đầy đủ các trạng thái `Unacked = 1`, `Ready = 1` sau khi dừng worker và log `GIAO LAI`. Cần bổ sung kết quả thực nghiệm nếu giảng viên yêu cầu minh chứng BT3.

## 15. Thí nghiệm Notification.Worker – BT4

Chạy `Grading.Worker` và `Notification.Worker` đồng thời:

```powershell
dotnet run --project AsyncQueueSubmissionSystem/src/Grading.Worker
```

Mở cửa sổ khác:

```powershell
dotnet run --project AsyncQueueSubmissionSystem/src/Notification.Worker
```

Cả hai worker hiện cùng khai báo và lắng nghe hàng đợi `edusubmit.grading.jobs`.

`Notification.Worker` ghi nhật ký bài nhận được rồi ACK. Vì vậy, hai worker là competing consumers: một thông điệp chỉ được giao cho một trong hai worker, không phải cả hai cùng nhận một bản sao.

**Hệ quả:** Nếu thông điệp được giao cho `Notification.Worker`, worker này ACK mà không chấm bài. Đây là chủ đích của thí nghiệm để minh họa vì sao không nên cho hai dịch vụ có nhiệm vụ khác nhau cùng tiêu thụ một hàng đợi công việc.

**Cách thiết kế phù hợp khi cần cả hai dịch vụ cùng nhận sự kiện:** sử dụng Exchange (ví dụ fanout exchange), tạo hàng đợi riêng cho từng dịch vụ và bind các hàng đợi vào Exchange. Khi publish một sự kiện, mỗi hàng đợi sẽ nhận một bản sao; các worker trong cùng một nhóm vẫn có thể chia nhau xử lý.

**Tình trạng minh chứng:** README và mã nguồn xác định được hành vi của BT4, nhưng gói hiện tại chưa có ảnh/log riêng ghi nhận số bài thực tế được Grading.Worker và Notification.Worker nhận. Không tự điền số liệu khi chưa có kết quả quan sát.

---

# PHẦN C – KIỂM THỬ LỖI

## 16. Các trường hợp phá thử

| Thao tác | Kết quả mong đợi theo thiết kế | Giải thích |
|---|---|---|
| POST thiếu `answerText` | `400 Bad Request` | API kiểm tra dữ liệu trước khi publish. |
| POST JSON sai cú pháp | `400 Bad Request` | Request không đọc được theo cấu trúc JSON hợp lệ. |
| Tắt RabbitMQ rồi POST | API không thể publish; request phát sinh lỗi phía server | API cần kết nối RabbitMQ để gửi công việc. |
| Dừng worker khi đang xử lý | Thông điệp chưa ACK được RabbitMQ đưa lại hàng đợi | RabbitMQ theo dõi trạng thái xác nhận của consumer. |
| Gửi priority = 9 | `400 Bad Request` | API chỉ chấp nhận priority 1, 2 hoặc 3. |
| Gửi thông điệp JSON hỏng trong TaskQueueDemo | NACK với `requeue=false` | Worker từ chối thông điệp không deserialize được. |

Các trường hợp đã có ảnh kiểm chứng được trình bày tại mục 12. Những tình huống tắt RabbitMQ và dừng worker cần ghi lại kết quả thực tế sau khi chạy nếu muốn báo cáo đầy đủ.

## 17. Tổng kết

Qua bài thực hành:

- Đã xây dựng chương trình gửi và nhận thông điệp bằng RabbitMQ.
- Đã quan sát trạng thái `Ready` và `Unacked`.
- Đã thực hiện ACK, NACK, requeue và xử lý thông điệp lỗi trong TaskQueueDemo.
- Đã xây dựng API tiếp nhận bài nộp theo cơ chế bất đồng bộ và Worker chấm bài.
- Đã quan sát mô hình nhiều worker cùng tiêu thụ một hàng đợi.
- Đã tìm hiểu vấn đề khi nhiều dịch vụ khác nhiệm vụ cùng nghe một hàng đợi và hướng giải quyết bằng Exchange cùng các queue riêng.

**Giới hạn hiện tại:** EduSubmit chưa có cơ chế cập nhật kết quả chấm về API; trạng thái tra cứu vẫn là `Processing`. BT3 và BT4 cũng cần bổ sung ảnh hoặc số liệu thực nghiệm nếu yêu cầu nộp báo cáo đầy đủ.

## 18. Tài liệu chạy và minh chứng

- `HUONG_DAN.md`: hướng dẫn chạy, lấy minh chứng và nộp bài.
- `anh minh chung/`: ảnh chụp kết quả build, RabbitMQ, API, worker và các ca kiểm thử.
- `TaskQueueDemo/`: mã nguồn phần hàng đợi demo.
- `AsyncQueueSubmissionSystem/`: mã nguồn hệ thống EduSubmit.
