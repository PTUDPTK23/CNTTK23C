# Bài 6 – RabbitMQ + Worker Service (Hàng đợi công việc)

- **Sinh viên:** Vũ Hiếu Kiên – `dtc245200244` (lớp CNTT K23C)
- **Nội dung:** Queue & Exchange, Message Broker, RabbitMQ, Worker Service, xử lý bất đồng bộ cho bài toán chấm bài tự động (EduSubmit).
- **Công nghệ:** .NET 10 (C#), `RabbitMQ.Client` 7.2.2, RabbitMQ 3.13.7 (Erlang 26.2.5.11), ASP.NET Core Minimal API.

## 1. Cấu trúc thư mục

```text
Bai6/
├── TaskQueueDemo/                         # Phần 1: hàng đợi công việc cơ bản
│   ├── TaskQueueDemo.slnx
│   └── src/
│       ├── Messaging.Contracts/           # TaskMessage, QueueNames (demo.task.queue)
│       ├── MessageSender/                 # Producer: gửi việc vào hàng đợi
│       └── TaskProcessor/                 # Worker: QueueWorker.cs xử lý + ack/nack + summary
├── AsyncQueueSubmissionSystem/            # Phần 2: EduSubmit – chấm bài bất đồng bộ
│   ├── AsyncQueueSubmissionSystem.slnx
│   ├── src/
│   │   ├── EduSubmit.Contracts/           # SubmitAssignmentRequest, GradingJobMessage, ...
│   │   ├── Submission.Api/                # API :5000 – nhận bài, trả 202, PUT kết quả
│   │   └── Grading.Worker/                # Worker chấm bài – bt2: chạy nhiều bản song song
│   └── Experiments/
│       └── Notification.Worker/           # BT4: consumer thứ 2 nghe CÙNG hàng đợi
├── requests.http                          # Bộ request minh họa (15 request + ghi chú)
├── images/                                # Ảnh chụp màn hình thật (ss)
├── logs/                                  # Log chạy thật của các kịch bản (02..09)
├── NuGet.Config                           # Nguồn nuget.org (tránh nguồn lỗi trong máy)
└── README.md
```

## 2. Chuẩn bị RabbitMQ và cách chạy

### 2.1. RabbitMQ

Cách chuẩn (Docker):

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Management UI: <http://localhost:15672> (user/pass `guest` / `guest`).
Hàng đợi dùng trong bài:

| Ứng dụng | Hàng đợi | durable | ghi chú |
|---|---|---|---|
| TaskQueueDemo | `demo.task.queue` | true | exchange mặc định `""` (direct), routing key = tên hàng đợi |
| EduSubmit | `edusubmit.grading.jobs` | true | hằng `MessagingNames.GradingQueue` |

> Trong lúc làm, Docker Desktop không chạy được nên em dùng bản RabbitMQ + Erlang portable đặt tại
> `%LOCALAPPDATA%\Bai6-RabbitMQ` (cùng cổng 5672 / 15672, cùng user `guest`), hành vi giống hệt Docker.
> Mọi log/ảnh đều chạy thật với RabbitMQ này.

### 2.2. Build

```powershell
cd Bai6\TaskQueueDemo
dotnet build TaskQueueDemo.slnx -c Debug

cd ..\AsyncQueueSubmissionSystem
dotnet build AsyncQueueSubmissionSystem.slnx -c Debug
```

Kết quả: **0 Warning(s), 0 Error(s)** cho cả hai solution.

### 2.3. Chạy TaskQueueDemo

```powershell
# Cửa sổ 1 – worker (mở 2 cửa sổ với tên khác nhau để thấy chia việc)
cd TaskQueueDemo\src\TaskProcessor
dotnet run -- --Worker:Name=W1
dotnet run -- --Worker:Name=W2

# Cửa sổ 3 – gửi việc
cd TaskQueueDemo
dotnet run --project src\MessageSender -- 5                    # 5 việc thường (priority 1)
dotnet run --project src\MessageSender -- 3 "gap bai" 3        # 3 việc khẩn cấp, xử lý 1s/việc
dotnet run --project src\MessageSender -- 1 tam-thoi           # 1 việc lỗi tạm thời -> nack requeue
dotnet run --project src\MessageSender -- hong                 # 1 message JSON hỏng -> nack requeue=false
dotnet run --project src\MessageSender -- 1 thuong 9            # priority sai -> báo lỗi, không gửi
```

Cú pháp `MessageSender`: `[soLuong] [tenViec] [uuTien 1..3]`.

- Mỗi thông điệp là `TaskMessage(TaskId, TaskName, Priority, CreatedAt)` **ở dạng JSON**, `Persistent = true`.
- `TaskProcessor` đọc message, giả lập xử lý 2 giây (riêng `Priority == 3` chỉ 1 giây), **xong mới ack**.
- Tên công việc đặc biệt: `tam-thoi` → ném lỗi tạm thời → `nack, requeue=true` (broker giao lại, log `GIAO LAI`);
  `hong`/JSON hỏng → `nack, requeue=false` (bỏ hẳn, không requeue vô hạn).
- Dừng worker bằng `Ctrl+C`: worker `BasicCancel`, chờ việc đang dở xong rồi in tổng kết `Dung worker: X viec xong, Y lan nack`.

### 2.4. Chạy EduSubmit AsyncQueueSubmissionSystem

```powershell
# Cửa sổ 1 – API (http://localhost:5000)
cd AsyncQueueSubmissionSystem\src\Submission.Api
dotnet run

# Cửa sổ 2 – worker chấm bài (W1). Mở thêm cửa sổ với WORKER_NAME=W2, W3 để chạy nhiều worker
cd AsyncQueueSubmissionSystem\src\Grading.Worker
dotnet run

# Cửa sổ 3 – BT4: consumer thứ 2 nghe cùng hàng đợi
cd AsyncQueueSubmissionSystem\Experiments\Notification.Worker
dotnet run
```

Biến môi trường của `Grading.Worker` (mặc định trong ngoặc):

| Biến | Ý nghĩa |
|---|---|
| `WORKER_NAME` (`W1`) | Tên in trong log, ghi vào `gradedBy` |
| `GRADING_DELAY_SECONDS` (`2`) | Thời gian giả lập chấm mỗi bài |
| `PREFETCH_COUNT` (`1`) | `BasicQos` – số message tối đa worker giữ chưa ack |
| `AUTO_ACK` (`false`) | Bật `autoAck=true` để làm thí nghiệm mất bài |
| `GRADING_QUEUE` (`edusubmit.grading.jobs`) | Ghi đè tên hàng đợi (thí nghiệm gõ sai tên) |
| `API_BASE_URL` (`http://localhost:5000`, `off` = không gọi API) | Nơi worker gửi kết quả chấm |
| `RabbitMq__HostName` (`localhost`) | Địa chỉ broker (dùng chung cho API/worker) |

Ví dụ chạy 3 worker trên Windows PowerShell:

```powershell
$env:WORKER_NAME="W1"; dotnet run --project src\Grading.Worker
$env:WORKER_NAME="W2"; dotnet run --project src\Grading.Worker
$env:WORKER_NAME="W3"; dotnet run --project src\Grading.Worker
```

API có 5 endpoint:

| Method + đường dẫn | Việc làm |
|---|---|
| `GET /` | Giới thiệu service, tên hàng đợi, danh sách endpoint |
| `POST /api/submissions` | Validate → cấp mã → publish vào RabbitMQ → trả **202 Accepted** |
| `GET /api/submissions/{id}` | Xem trạng thái 1 bài (`Processing` / `Graded`, kèm `score`, `gradedBy` khi đã chấm) |
| `GET /api/submissions` | Liệt kê tất cả bài (kèm `priority`) – tiện quan sát BT2/BT3 |
| `PUT /api/submissions/{id}/result` | **Lời giải mở rộng:** worker báo kết quả sau khi chấm để GET thấy `Graded` |

---

## 3. Giải thích kiến thức

### 3.1. Vì sao `POST /api/submissions` trả `202 Accepted` mà không phải `200 OK`/`201 Created`?

- `200 OK`/`201 Created` ngụ ý **công việc đã hoàn tất** (bài đã được chấm xong ngay).
- Thực tế API **chỉ nhận bài và đưa vào hàng đợi**: việc chấm là của `Grading.Worker`, có thể xong sau vài giây, vài phút.
  `202 Accepted` = "Tôi đã nhận yêu cầu và giao cho người khác xử lý, kết quả chưa có ngay".
- Kèm theo `Location: /api/submissions/{id}` (và `statusUrl` trong body) để client biết chỗ **thăm dò kết quả** sau này.
- Lợi ích: API trả lời rất nhanh (không bị treo theo thời gian chấm bài), chịu tải cao, worker có thể chết/khởi động lại mà không mất bài.
- Nếu RabbitMQ lỗi, API trả **500** và **không** giữ bản ghi `Processing` mồ côi (đã test – mục 8).

### 3.2. Luồng 5 bước của một bài nộp

```text
 (1) POST /api/submissions                         (2) publish JSON (persistent)
 Client ───────────────────────────► Submission.Api ───────────────────────────► RabbitMQ
                                        │                                          │ queue
                                        │ (3) trả 202 Accepted                     │ "edusubmit.grading.jobs"
                                        ▼                                          │ (durable)
 Client ◄─────────────────────────────┘                                          │
   │                                                                              │ (4) consumer lấy message
   │ (5) GET /api/submissions/{id} (poll)                                         ▼    (Unacked, prefetch=1)
   └───────────────────────────────────────────────────────────────► Grading.Worker
                                         ▲                            │  chấm xong (2s)
                                         │ PUT .../result (mở rộng)   │  rồi mới BasicAck
                                         └────────────────────────────┘
```

1. **Nhận & validate:** API kiểm tra `studentId`, `answerText` không rỗng, `priority` ∈ 1..3. Sai → `400`, không đưa vào hàng đợi.
2. **Cấp mã & publish:** API tạo bản ghi `Processing` (mã 1001, 1002, …), tạo `GradingJobMessage` (JSON), publish vào hàng đợi `edusubmit.grading.jobs` với `Persistent = true`.
3. **Trả 202:** API trả `202 Accepted` + `Location` + `statusUrl`; client không phải chờ chấm xong.
4. **Worker nhận & chấm:** `Grading.Worker` nhận message (message chuyển sang trạng thái **Unacked**), giả lập chấm 2 giây, tính điểm theo độ dài câu trả lời, ghi log `Da cham submission ...`.
5. **Ack + trả kết quả:** Sau khi chấm xong worker mới `BasicAck` (message biến mất khỏi hàng đợi) và gọi `PUT /api/submissions/{id}/result` để API cập nhật `Graded`, `score`, `gradedBy`; client `GET /api/submissions/{id}` thấy kết quả.

> Điểm cốt lõi: **ack sau khi xử lý xong**, không ack trước. Nếu worker chết giữa chừng (chưa ack), RabbitMQ đưa message về trạng thái Ready để worker khác làm tiếp (BT3).

### 3.3. Ready / Unacked / Total / Consumers trên RabbitMQ Management

| Chỉ số | Ý nghĩa |
|---|---|
| **Ready** | Số message đang nằm chờ trong hàng đợi, chưa worker nào lấy. |
| **Unacked** | Số message **đã giao cho worker nhưng worker chưa gửi `ack`** (đang xử lý, hoặc worker vừa chết nhưng broker chưa kịp phát hiện). Với `autoAck=false` (mặc định trong bài). |
| **Total** | `Ready + Unacked` (tổng số message còn trong hàng đợi). |
| **Consumers** | Số worker (consumer) đang đăng ký nghe hàng đợi. `Consumers = 0` mà `Ready > 0` nghĩa là không ai xử lý – bài sẽ nằm chờ mãi. |

Ví dụ thực tế (BT3): W1 vừa lấy bài → `Ready=0, Unacked=1, Consumers=1` (bài đang bị "giữ").
Kill W1 → kênh đóng, broker không nhận được ack → đưa bài về hàng đợi: `Ready=1, Unacked=0, Consumers=0`. W2 vào nhận lại → `Ready=0, Unacked=1, Consumers=1` → chấm xong → `0/0/0` (W2 còn nghe tiếp: `Consumers=1`).

`autoAck=true` thì broker xóa message **ngay khi giao** → lúc worker đang xử lý cũng chỉ thấy `Ready=0, Unacked=0`; worker chết là **mất bài** (xem mục 8).

### 3.4. Vì sao `prefetch=1` + nhiều worker chia việc đều?

`BasicQos(prefetchCount: 1)` nói với broker: "mỗi worker chỉ được giữ tối đa 1 message chưa ack". Nhờ vậy broker lần lượt giao message theo vòng (round-robin) cho các consumer đang rảnh, worker chậm không bị dồn việc. Nếu `prefetch=0` (không giới hạn), broker dồn hết message cho worker đầu tiên rảnh → mất cân bằng.

---

## 4. Kết quả TaskQueueDemo (chạy thật – logs `02`, `03`)

### 4.1. Gửi 5 việc khi chưa có worker

- `MessageSender` gửi `TASK-0001..0005` (priority 1) vào `demo.task.queue`, in `Khong cho ai xu ly!`.
- Management UI / API: `Ready=5, Unacked=0, Total=5, Consumers=0`. Ảnh: `images/taskqueue-01-sender-5.png`.

### 4.2. Bật 2 worker W1, W2 – chia việc

| Worker | Thông điệp đã xử lý | Tổng kết khi dừng (Ctrl+C) |
|---|---|---|
| W1 | `TASK-0002`, `TASK-0003`, `TASK-0005` | `Dung worker: 3 viec xong, 0 lan nack` |
| W2 | `TASK-0001`, `TASK-0004` | `Dung worker: 2 viec xong, 0 lan nack` |

Kết thúc: `Ready=0, Unacked=0, Consumers=0`. Mỗi việc chỉ do **đúng 1 worker** xử lý (competing consumers trên cùng hàng đợi). Log: `logs/02-taskqueue-demo.txt`.

### 4.3. Priority & nack (logs `03`, ảnh `taskqueue-02*.png`, `taskqueue-03-*.png`)

| Thí nghiệm | Kết quả thật |
|---|---|
| Gửi 3 việc `priority=3` (`gap bai`) | Worker in `gap 1/2/3 -> dang xu ly 1s...` (nhanh hơn mức 2s của priority 1), xong cả 3, `3 viec xong, 0 lan nack` |
| Gửi 1 việc `tam-thoi` | `TASK-0001 loi tam thoi -> nack, requeue=true (tra lai hang doi)` → `Nhan TASK-0001 (uu tien 1) (GIAO LAI)` → `Xong TASK-0001 -> ack`. Tổng: `1 viec xong, 1 lan nack` |
| Gửi `hong` (JSON hỏng) | `Thong diep hong, tu choi (nack, requeue=false)` – message bị loại khỏi hàng đợi, hàng đợi rỗng, không lặp vô hạn. Tổng: `1 viec xong, 2 lan nack` |
| Gửi với priority `9` | `MessageSender` từ chối: `Muc uu tien chi nhan 1..3 (1: thuong, 2: cao, 3: khan).` – không gửi gì |

> **Phá thử:** vì sao message hỏng phải `requeue=false`? Nếu `requeue=true`, RabbitMQ giao lại mãi mãi cùng message hỏng → worker lặp vô hạn (poison message), tốn CPU, chặn các việc khác.

---

## 5. Kết quả EduSubmit cơ bản (logs `04`, ảnh `edusubmit-*.png`)

1. Chưa bật worker: `GET /` → 200; gửi 3 bài (SV001 priority 1, SV002 priority 3, SV003 priority 2) → cả 3 trả `202 Accepted` kèm `Location: /api/submissions/1001..1003`, body `{"submissionId":1001,"status":"Processing","statusUrl":"/api/submissions/1001"}`; `GET /api/submissions/1001` → `Processing`; UI: `Ready=3, Unacked=0, Total=3, Consumers=0` (`images/edusubmit-01-202-va-hang-doi.png`).
2. Bật `Grading.Worker W1`: worker nhận lần lượt `#1001..#1003` (`cham 2s`), log `Da cham submission 1001: score=8, student=SV001, priority=1`, `Da cham submission 1002: score=3, student=SV002, priority=3`, `Da cham submission 1003: score=8, student=SV003, priority=2`; tổng `Tong da cham: 3`.
3. `GET /api/submissions/1001..1003` → `Graded` kèm `score`, `gradedBy: "W1"`; UI: `Ready=0, Unacked=0, Consumers=1` (`images/edusubmit-02-worker-dacham.png`).

Bảng điểm (hàm `Grade` theo độ dài `answerText`): `<12` ký tự → 3; `12..39` → 6; `40..79` → 8; `≥80` → 10.

---

## 6. BT1 – Thêm `Priority` (mặc định 1, chỉ nhận 1..3) (logs `05`, ảnh `bt1-*.png`)

- `Priority` được thêm **ở cuối** các record, có giá trị mặc định `= 1`:
  - `TaskMessage(..., Priority, CreatedAt)` và tham số thứ 3 của `MessageSender` (1..3).
  - `SubmitAssignmentRequest(AssignmentId, StudentId, AnswerText, int Priority = 1)`.
  - `GradingJobMessage(..., int Priority = 1)`.
  - Nhờ mặc định `= 1`, client cũ không gửi `priority` vẫn chạy (bài mới được ưu tiên thường).
- API kiểm tra `priority` phải trong `1..3`, nếu không → `400 Bad Request`, **không** publish vào hàng đợi.
- `SubmissionStore` lưu `Priority`; `GET /api/submissions` trả kèm `priority`.
- Worker in `priority=...` trong log `Nhan #... (priority=...)` và `Da cham submission ... priority=...`.

| Request | Kết quả thật (log `05`) |
|---|---|
| `POST` SV101 priority 3 | `202`, `submissionId=1001` |
| `POST` SV102 priority 2 | `202`, `submissionId=1002` |
| `POST` SV103 priority 1 | `202`, `submissionId=1003` |
| `POST` priority 9 | `400` – `priority chi nhan 1 (thuong), 2 (cao), 3 (khan).` |
| `POST` priority 0 | `400` – cùng thông báo |
| `POST` thiếu `answerText` | `400` – `studentId va answerText la bat buoc.` |
| `POST` `studentId` toàn khoảng trắng | `400` – `studentId va answerText la bat buoc.` |
| `POST` JSON hỏng | `400 Bad Request` (body rỗng – model binding của ASP.NET Core từ chối) |
| `GET /api/submissions/9999` | `404 Not Found` |
| Hàng đợi sau các request | chỉ có `Ready=3` (3 bài hợp lệ priority 3, 2, 1); ảnh `bt1-01-validation-202-400-404.png` |
| Worker chấm 3 bài | log `priority=3 → score=6`, `priority=2 → score=8`, `priority=1 → score=3`; ảnh `bt1-02-worker-priority.png` |

> **Lưu ý trung thực:** bản gốc trên lớp (record `SubmitAssignmentRequest` chưa có `Priority`/validate) có thể nhận cả request thiếu dữ liệu. Bản của em validate chặt ở cửa vào theo yêu cầu BT1: thiếu `answerText` → **400**, không đưa vào hàng đợi (cột "Kỳ vọng" trong bảng "Phá thử" ghi rõ điều này).
>
> Ghi chú thêm: `rabbitmq` không phải priority queue mặc định; `priority` ở đây là **thuộc tính nghiệp vụ** đi kèm message để worker/log xử lý và ưu tiên. Muốn broker thực sự giao việc priority 3 trước, khai báo hàng đợi với `x-max-priority` (ví dụ 10) và đặt `BasicProperties.Priority` khi publish – phần này em trình bày trong mục "Phá thử/Hướng phát triển".

Bộ request mẫu: xem [`requests.http`](requests.http) (15 request: GET /, 202 với priority 1/2/3, mặc định, GET status, GET all, 404, thiếu answerText, studentId rỗng, priority 9/0, JSON hỏng, PUT kết quả 200/404, ghi chú trường hợp tắt RabbitMQ).

---

## 7. BT2 – 3 worker chạy song song, gửi 10 bài (log `06`, ảnh `bt2-*.png`)

Chạy đồng thời `Grading.Worker` W1, W2, W3 (mỗi worker `prefetch=1`, `delay=2s`). RabbitMQ Management hiển thị `Consumers = 3`. Gửi 10 bài SV101..SV110 (priority xoay vòng 2, 3, 1):

| Bài | Worker chấm | Priority | Điểm |
|---:|---|---:|---:|
| 1001 | W1 | 2 | 6 |
| 1002 | W3 | 3 | 6 |
| 1003 | W2 | 1 | 6 |
| 1004 | W1 | 2 | 6 |
| 1005 | W3 | 3 | 6 |
| 1006 | W2 | 1 | 6 |
| 1007 | W1 | 2 | 6 |
| 1008 | W3 | 3 | 6 |
| 1009 | W2 | 1 | 6 |
| 1010 | W1 | 2 | 6 |

*(Bảng lấy từ `logs/06-bt2-3workers-10bai.txt`; lần chụp ảnh mới nhất cho kết quả y hệt: W1 = 1001, 1004, 1007, 1010; W2 = 1002, 1005, 1008; W3 = 1003, 1006, 1009 – xem `images/bt2-01-3workers-dang-cham.png`, `images/bt2-02-ket-qua.png`.)*

**Nhận xét:**

- W1 chấm **4 bài** (1001, 1004, 1007, 1010), W2 **3 bài** (1002, 1005, 1008), W3 **3 bài** (1003, 1006, 1009); tổng 10 bài, **mỗi bài chỉ đúng 1 worker chấm**, không trùng, không sót.
- Vì sao chia được như vậy? Mỗi worker `prefetch=1` → broker giao việc lần lượt theo vòng cho consumer rảnh (round-robin): #1001→W1, #1002→W3, #1003→W2, #1004→W1, … Với 10 bài chia cho 3 worker, dãy lặp lại 1-2-3 nên W1 nhận nhiều hơn 1 bài (bài thứ 10 rơi vào W1), cho ra 4-3-3.
- **Không đảm bảo luôn là 4-3-3**: nếu thời gian chấm mỗi bài khác nhau (bài dài/ngắn, worker chậm), worker nào xong sớm sẽ nhận bài tiếp theo nên tỉ lệ có thể lệch (ví dụ 5-3-2). Muốn cân bằng tuyệt đối cần hàng đợi riêng cho từng worker hoặc cơ chế điều phối riêng.
- Log của 3 worker (`Da cham submission 1001` ở W1, `1002` ở W3, `1003` ở W2, …) khớp hoàn toàn với cột `gradedBy` của `GET /api/submissions`.
- Lưu ý: `grading delay=2s` cố định nên chia đều khá ổn định; khi chụp ảnh, UI lúc đó hiện `Unacked=1` (một worker đang chấm, 3 consumer).

---

## 8. BT3 – Tắt worker trước khi ack (log `07`, ảnh `bt3-*.png`)

Kịch bản: bật W1 với `GRADING_DELAY_SECONDS=20` (chấm lâu để kịp chụp), gửi 1 bài SV777, rồi **kill W1** khi đang chấm (chưa kịp ack). Sau đó bật W2 (delay 2s).

| Thời điểm | Thao tác | Ready | Unacked | Consumers | `GET /api/submissions/1001` | Ảnh |
|---|---|---:|---:|---:|---|---|
| Trước khi tắt | W1 nhận #1001, đang chấm 20s, chưa ack | **0** | **1** | 1 | `Processing` | `images/bt3-01-unacked-1.png` |
| Vừa tắt (kill) W1 | Hàng đợi nhận lại thông điệp | **1** | **0** | 0 | `Processing` | `images/bt3-02-ready-1-sau-kill.png` |
| Bật W2 | W2 nhận lại #1001 (có cờ `Redelivered`) | 0 | 1 | 1 | `Processing` | |
| W2 chấm xong | W2 ack + PUT kết quả | 0 | 0 | 1 | `Graded`, `score=6`, `gradedBy="W2"` | `images/bt3-03-w2-giao-lai.png` |

Log thật (`logs/07-bt3-kill-requeue.txt`):

```text
[W1] Nhan #1001 (priority=1) cham 20s...
... kill W1 ...
[W2] Nhan #1001 (priority=1) GIAO LAI, cham 2s...
[W2] Da cham submission 1001: score=6, student=SV777, priority=1 (tong 1)
```

**Giải thích:** RabbitMQ giao message cho W1 nhưng chưa nhận được `ack` nên message ở trạng thái **Unacked**. Khi tiến trình W1 chết, kết nối TCP đóng, kênh bị hủy → broker **trả message chưa ack về hàng đợi** (`Ready=1, Unacked=0`), đánh dấu `Redelivered=true`. W2 vào lấy lại, lần này log có chữ `GIAO LAI`, chấm xong mới ack. Nhờ cơ chế này **không mất bài** khi worker chết giữa chừng – miễn là `autoAck=false` và chỉ ack **sau khi chấm xong**.

> Khi dừng mềm bằng `Ctrl+C` (không phải kill), `Grading.Worker` cũng không ack bài đang dở; nó in `Dung giua chung khi dang cham #... -> KHONG ack, thong diep se duoc giao lai.` và đóng kết nối để broker giao lại.

---

## 9. BT4 – `Notification.Worker` nghe cùng hàng đợi (log `08`, ảnh `bt4-notification-lay-mat-bai.png`)

`Experiments/Notification.Worker` là một consumer thứ 2 **nghe đúng cùng hàng đợi `edusubmit.grading.jobs`** (competing consumer). Nó không chấm bài, chỉ ghi log `Ghi nhat ky: submission ...` rồi `BasicAck` ngay.

Thí nghiệm: bật `Grading.Worker W2` + `Notification.Worker` (UI: `Consumers = 2`), gửi 4 bài SV201..SV204:

| Bài | Ai nhận | Kết quả | Trạng thái cuối |
|---:|---|---|---|
| 1001 | Grading.Worker W2 | Chấm 2s → score=8 | `Graded` |
| 1002 | Notification.Worker | Ghi nhật ký, **không chấm**, ack ngay | **`Processing` mãi mãi** |
| 1003 | Grading.Worker W2 | Chấm 2s → score=8 | `Graded` |
| 1004 | Notification.Worker | Ghi nhật ký, **không chấm**, ack ngay | **`Processing` mãi mãi** |

Kết thúc: `Ready=0, Unacked=0, Total=0, Consumers=2` – hàng đợi trống nhưng 2 bài (1002, 1004) **vĩnh viễn `Processing`**, không ai chấm lại. (Trong `logs/08-bt4-notification.txt` vai trò đảo lại: W2 chấm 1001 & 1003, Notification lấy 1002 & 1004; lần chụp ảnh mới nhất Notification lấy 1001 & 1003, W2 chấm 1002 & 1004 – bản chất giống hệt vì broker giao vòng giữa 2 consumer.)

**Vì sao?** Cùng một hàng đợi với cùng một exchange mặc định thì RabbitMQ **không phân biệt được mục đích của từng consumer**: nó giao mỗi message cho **đúng một** consumer theo vòng. `Notification.Worker` "giành" mất một nửa số bài rồi ack luôn → bài bị mất khỏi hàng đợi mà chưa chấm.

### Cách sửa: tách hàng đợi bằng Fanout Exchange

```text
Submission.Api ──publish──► Exchange "edusubmit.events" (type = fanout, durable)
                                    │  (broadcast: mỗi hàng đợi gắn vào đều nhận 1 bản sao)
                   ┌────────────────┴─────────────────┐
                   ▼                                  ▼
        Queue "edusubmit.grading.jobs"      Queue "edusubmit.notify"
                   │                                  │
         Grading.Worker(s) (competing)      Notification.Worker
```

```csharp
// Khai báo 1 lần (ở API hoặc worker đều được, idempotent)
await channel.ExchangeDeclareAsync("edusubmit.events", ExchangeType.Fanout, durable: true);
await channel.QueueDeclareAsync("edusubmit.grading.jobs", durable: true);
await channel.QueueBindAsync("edusubmit.grading.jobs", "edusubmit.events", routingKey: "");
await channel.QueueDeclareAsync("edusubmit.notify", durable: true);
await channel.QueueBindAsync("edusubmit.notify", "edusubmit.events", routingKey: "");

// API publish vào exchange (routingKey = "" vì fanout bỏ qua routing key)
await channel.BasicPublishAsync("edusubmit.events", routingKey: "", mandatory: false,
    basicProperties: props, body: body);

// Grading.Worker nghe "edusubmit.grading.jobs"; Notification.Worker nghe "edusubmit.notify"
```

Khi đó:

- **Chấm bài** vẫn là *competing consumers* trên hàng đợi `edusubmit.grading.jobs` → nhiều `Grading.Worker` chia việc, mỗi bài chỉ chấm 1 lần (giữ nguyên BT2).
- **Thông báo/nhật ký** là consumer riêng trên hàng đợi `edusubmit.notify` → nhận **bản sao** của mọi bài, không bao giờ "ăn mất" bài của worker chấm.
- Nếu chỉ cần "một trong hai" thì topic exchange với routing key (`grading` / `notify`) cũng được, nhưng fanout là đơn giản nhất cho nhu cầu "mọi dịch vụ đều biết".
- Ưu điểm phụ: Notification chậm/ngủ không ảnh hưởng tốc độ chấm bài; có thể bật/tắt từng dịch vụ độc lập.

---

## 10. Bảng "Phá thử" (kết quả chạy thật)

| # | Thí nghiệm (sửa gì) | Kỳ vọng | Kết quả thực tế | Kết luận |
|---:|---|---|---|---|
| 1 | **Bỏ `answerText`** khi POST (`{"assignmentId":2,"studentId":"SV105"}`) | 400, không vào hàng đợi | `400 Bad Request` – `{"error":"studentId va answerText la bat buoc."}`; hàng đợi không thêm message (`05`, `09`) | API validate ở cửa vào; bản gốc chưa validate có thể nhận, bản này chủ động chặn |
| 2 | `priority = 9` hoặc `priority = 0` | 400 | `400` – `priority chi nhan 1 (thuong), 2 (cao), 3 (khan).` | Chỉ nhận 1..3; không có message nào vào hàng đợi |
| 3 | `studentId` toàn khoảng trắng `"   "` | 400 | `400` – `studentId va answerText la bat buoc.` | Dùng `IsNullOrWhiteSpace` |
| 4 | POST JSON hỏng (`thiếu ngoặc`) | 400 | `400 Bad Request` (body rỗng) | Model binding ASP.NET Core từ chối trước khi vào handler |
| 5 | Gọi `GET /api/submissions/9999` | 404 | `404 Not Found` | Mã bài không tồn tại → Not Found |
| 6 | API trỏ broker sai (`RabbitMq__HostName=127.0.0.2`) | 500, không treo | `500` – `title: BrokerUnreachableException`, `detail: None of the specified endpoints were reachable`; `GET /api/submissions` → `[]` | API rollback bản ghi (`SubmissionStore.Remove`) – không để bản ghi "mồ côi" (`logs/09`) |
| 7 | **`AUTO_ACK=true`** ở worker, kill W1 khi đang chấm 10s | Mất bài | Khi đang chấm: `Ready=0, Unacked=0`; sau kill: `0/0`; `GET /api/submissions/1001` → `Processing` mãi | `autoAck=true` xóa message ngay khi giao → worker chết là mất bài. **Luôn để `autoAck=false` và ack sau khi chấm xong** (`logs/09`) |
| 8 | Worker gõ sai tên hàng đợi (`GRADING_QUEUE=edusubmit.grading.jobs.sai`) | 2 hàng đợi, bài không ai chấm | Hàng đợi thật: `Ready=1, Unacked=0, Consumers=0`; hàng đợi `.sai`: `Consumers=1`; API vẫn trả 202, `GET 1001` → `Processing` | Dùng chung hằng `MessagingNames.GradingQueue`; sai tên không báo lỗi mà chỉ "chờ mãi" (`logs/09`) |
| 9 | Gửi JSON hỏng vào `demo.task.queue` (`hong`) | Worker từ chối, không requeue | `Thong diep hong, tu choi (nack, requeue=false)`, hàng đợi `0/0/0`, summary `1 viec xong, 2 lan nack` | Message "độc" bị loại bỏ, không lặp vô hạn (`logs/03`) |
| 10 | Gửi `MessageSender ... 1 thuong 9` | Từ chối | `Muc uu tien chi nhan 1..3 (1: thuong, 2: cao, 3: khan).`, return code 1, không gửi message | Validate cả phía producer (`logs/03`) |
| 11 | `TaskProcessor` đang chạy, gửi việc `tam-thoi` | nack → giao lại thành công | `nack, requeue=true` → `(GIAO LAI)` → `Xong` → ack; `1 viec xong, 1 lan nack` | Lỗi tạm thời thì `requeue=true` để thử lại (`logs/03`) |

---

## 11. Ảnh chụp màn hình (chạy thật, chụp toàn màn hình 1366×768)

Ảnh chụp cửa sổ console thật của ứng dụng + trang RabbitMQ Management thật (đăng nhập `guest`) trên cùng màn hình.

| Ảnh | Nội dung |
|---|---|
| `images/taskqueue-01-sender-5.png` | MessageSender gửi 5 việc; API quản trị: `Ready=5, Unacked=0, Total=5, Consumers=0` |
| `images/taskqueue-02-priority-3.png` | 3 việc priority 3: worker in `gap 1/2/3 -> dang xu ly 1s...`, xử lý xong |
| `images/taskqueue-02b-priority-summary.png` | Sau Ctrl+C: `Dung worker: 3 viec xong, 0 lan nack`; Consumers=0 |
| `images/taskqueue-03-nack-json-hong.png` | `tam-thoi` → nack requeue=true → `(GIAO LAI)` → xong; JSON hỏng → nack requeue=false; summary `1 viec xong, 2 lan nack` |
| `images/edusubmit-01-202-va-hang-doi.png` | API log các POST → 202; 3 bài `Processing`; queue `Ready=3, Unacked=0, Consumers=0` |
| `images/edusubmit-02-worker-dacham.png` | W1 log `Nhan #1001..`, `Da cham submission ...`; GET thấy `Graded` + `score` + `gradedBy`; UI hết việc |
| `images/bt1-01-validation-202-400-404.png` | Toàn bộ chuỗi request BT1: GET /, 202 (priority 3/2/1), 400 (priority 9, 0, thiếu answerText, studentId rỗng, JSON hỏng), 404; hàng đợi chỉ có 3 bài hợp lệ |
| `images/bt1-02-worker-priority.png` | Worker in `priority=3/2/1` khi chấm; điểm tương ứng 6/8/3 |
| `images/bt2-01-3workers-dang-cham.png` | 3 cửa sổ Grading.Worker W1, W2, W3 cùng chấm; UI `Consumers=3`, `Unacked=1` |
| `images/bt2-02-ket-qua.png` | Tổng kết BT2: bảng 10 bài – worker – priority – score; W1=4 bài, W2=3, W3=3; log dừng từng worker |
| `images/bt3-01-unacked-1.png` | Trước khi tắt W1: `Ready=0, Unacked=1, Consumers=1`, bài `Processing` |
| `images/bt3-02-ready-1-sau-kill.png` | Sau khi kill W1: `Ready=1, Unacked=0, Consumers=0`, bài vẫn `Processing` (không mất) |
| `images/bt3-03-w2-giao-lai.png` | W2 log `Nhan #1001 (priority=1) GIAO LAI`, `Da cham submission 1001: score=6 ...`; GET `Graded`, `gradedBy: "W2"` |
| `images/bt4-notification-lay-mat-bai.png` | Grading.Worker W2 + Notification.Worker cùng nghe 1 hàng đợi (`Consumers=2`): Notification lấy mất bài (log `Ghi nhat ky: submission ...`), các bài đó kẹt `Processing`; UI `Ready=0, Unacked=0` |

> Ảnh được chụp bằng công cụ chụp màn hình thật (`PIL.ImageGrab` toàn màn hình 1366×768) khi các ứng dụng .NET thật đang chạy và giao tiếp với RabbitMQ thật; console hiển thị log trực tiếp của tiến trình, còn trang phải là RabbitMQ Management UI thật. Do mỗi lần chạy là một phiên mới, **giờ và điểm số** trong ảnh có thể khác log (ví dụ BT4: ai nhận bài nào có thể đảo giữa W2 và Notification), nhưng hành vi và kết luận giống hệt nhau. Log gốc của các lần chạy tương ứng nằm trong thư mục `logs/`.

## 12. Log chạy thật (`logs/`)

| File | Kịch bản |
|---|---|
| `02-taskqueue-demo.txt` | TaskQueueDemo: gửi 5 việc, 2 worker W1/W2 chia việc, tổng kết |
| `03-taskqueue-priority-nack.txt` | Priority 3 (1s/việc), `tam-thoi` requeue → GIAO LAI, `hong` nack requeue=false, priority 9 bị từ chối |
| `04-edusubmit-202-va-worker.txt` | EduSubmit: 202 + Location, hàng đợi Ready=3, worker chấm, PUT kết quả, GET Graded |
| `05-bt1-priority.txt` | BT1: priority 1..3 → 202; 9/0/thiếu answerText/studentId rỗng/JSON hỏng → 400; 404; worker log priority |
| `06-bt2-3workers-10bai.txt` | BT2: 3 worker, 10 bài, bảng phân công, tổng kết |
| `07-bt3-kill-requeue.txt` | BT3: Unacked=1 → kill → Ready=1 → W2 `GIAO LAI` → Graded |
| `08-bt4-notification.txt` | BT4: Notification.Worker chiếm message trên cùng hàng đợi → bài kẹt `Processing` |
| `09-pha-thu-broker-va-autack.txt` | Phá thử: broker unreachable → 500; `AUTO_ACK=true` → mất bài; sai tên hàng đợi → kẹt `Processing` |

## 13. Luyện tập PI 6.2 & câu hỏi ôn tập (tóm tắt)

- **PI 6.2.1 – Producer/Consumer cơ bản:** `MessageSender` chỉ `BasicPublishAsync` (không chờ xử lý); `TaskProcessor` dùng `AsyncEventingBasicConsumer`, `BasicAck` sau khi xong. Hàng đợi `durable: true`, message `Persistent = true` → broker restart không mất hàng đợi/message.
- **PI 6.2.2 – Ack/Nack:** `ack` = xong, xóa khỏi hàng đợi; `nack(requeue=true)` = lỗi tạm thời, giao lại; `nack(requeue=false)` = message hỏng, loại bỏ (tránh vòng lặp vô hạn). Nếu không ack mà worker chết → broker tự giao lại (BT3).
- **PI 6.2.3 – Nhiều worker:** cùng hàng đợi + `prefetch=1` → broker chia vòng, mỗi message chỉ 1 worker xử lý (BT2). Khác với fanout exchange: mỗi hàng đợi gắn vào exchange nhận 1 **bản sao** (BT4).
- **PI 6.2.4 – Vì sao 202:** xem mục 3.1. `Location` + `statusUrl` cho client poll trạng thái.
- **PI 6.2.5 – Bảo đảm không mất bài:** `durable queue` + `Persistent message` + `autoAck=false` + ack **sau khi xử lý xong** + xử lý idempotent ở phía nhận (vì có thể nhận trùng khi `Redelivered`).

---

## 14. Tự đánh giá theo rubric

| Tiêu chí | Trạng thái |
|---|---|
| Build 0 lỗi; TaskQueueDemo gửi/nhận; POST :5000 trả 202; worker in `Da cham`; BT1 priority + 400 | ✅ |
| `requests.http` ≥ 6 trường hợp (đủ GET /, 202, status, 404, thiếu answerText, JSON hỏng, ghi chú RabbitMQ-off) | ✅ 15 request |
| README giải thích: vì sao 202, sơ đồ 5 bước, Ready/Unacked, bảng BT2 W1/W2/W3, trả lời BT4 | ✅ |
| Bảng "Phá thử" ≥ 4 dòng × 4 cột, có trường hợp thiếu `answerText` | ✅ 11 dòng |
| Git ≥ 8 commit theo bước, không có `bin/`, `obj/`, PR đúng tên `Bai6 - dtc245200244 - Vũ Hiếu Kiên`, chỉ sửa thư mục của mình | ✅ |
