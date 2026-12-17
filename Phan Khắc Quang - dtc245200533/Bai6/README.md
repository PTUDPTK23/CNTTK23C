# Bài 6 – Xử lý bất đồng bộ với hàng đợi RabbitMQ và Worker Service (.NET 10)

- **Sinh viên**: Phan Khắc Quang
- **MSSV**: `DTC245200533`
- **Lớp**: CNTT K23C – Học phần Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục `Bai6`

```text
Bai6/
├─ TaskQueueDemo/                         # Phần 2: kỹ thuật RabbitMQ + Worker Service (Mã nguồn 6.1–6.9)
│  ├─ TaskQueueDemo.slnx
│  └─ src/
│     ├─ Messaging.Contracts/             # QueueNames.TaskQueue + record TaskMessage
│     ├─ MessageSender/                   # Producer (console): gửi N việc / "tam-thoi" / "hong" / mức ưu tiên
│     └─ TaskProcessor/                   # Consumer (Worker Service): BackgroundService, ack/nack, prefetch
├─ AsyncQueueSubmissionSystem/            # Phần 3: EduSubmit chấm bài nền + BT1–BT4
│  ├─ AsyncQueueSubmissionSystem.slnx
│  ├─ requests.http                       # 10 ca kiểm thử (202, 404, 400, sync-demo, ghi chú tắt RabbitMQ)
│  ├─ samples/                            # Thân request JSON dùng cho curl.exe
│  └─ src/
│     ├─ EduSubmit.Contracts/             # MessagingNames + record (BT1: Priority = 1 ở cuối record)
│     ├─ Submission.Api/                  # PRODUCER – web :5000, trả 202 + statusUrl
│     ├─ Grading.Worker/                  # CONSUMER – console, chấm 2 giây rồi mới ack
│     └─ Notification.Worker/             # BT4 – nghe CHUNG hàng đợi để quan sát hiện tượng chia việc
├─ MinhChung_Anh/                         # Ảnh minh chứng terminal (dựng từ output chạy thật)
├─ MinhChung_Bai6.docx                    # Tổng hợp ảnh minh chứng theo từng bước
└─ README.md
```

---

## 2. Hướng dẫn chạy

### 2.1. Bật RabbitMQ (cửa sổ 1)

Theo bài giảng (cần Docker Desktop + WSL 2):

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

> **Ghi chú môi trường máy em:** Docker Desktop đã cài nhưng WSL 2 chưa cài được (lệnh `wsl --update` đòi quyền Administrator), nên khi chạy minh chứng em dùng **RabbitMQ 3.13.7 + Erlang/OTP 26.2.5 bản portable cho Windows** (bật plugin `rabbitmq_management`). Broker vẫn nghe đúng cổng **5672** (AMQP) và **15672** (trang quản trị, `guest/guest`), nên mã nguồn không phải sửa gì. Lệnh `docker exec edusubmit-rabbitmq rabbitmqctl ...` trong bài giảng tương đương `rabbitmqctl.bat ...` ở đây.

### 2.2. TaskQueueDemo

```powershell
cd TaskQueueDemo
dotnet run --project src/MessageSender -- 5                  # gửi 5 việc
dotnet run --project src/TaskProcessor                       # W1
dotnet run --project src/TaskProcessor -- --Worker:Name=W2   # W2
dotnet run --project src/MessageSender -- 1 tam-thoi         # lỗi tạm -> nack requeue:true
dotnet run --project src/MessageSender -- hong               # JSON hỏng -> nack requeue:false
dotnet run --project src/MessageSender -- 3 gap 3            # luyện tập: ưu tiên 3 làm 1 giây
```

### 2.3. AsyncQueueSubmissionSystem (EduSubmit)

```powershell
cd AsyncQueueSubmissionSystem
dotnet run --project src/Submission.Api                            # cửa sổ 2 – http://localhost:5000
$env:WORKER_NAME="W1"; dotnet run --project src/Grading.Worker     # cửa sổ 3
# Thử nghiệm: $env:GRADING_DELAY_SECONDS="10" để kịp tắt worker khi đang chấm
```

Biến môi trường của `Grading.Worker`: `WORKER_NAME`, `GRADING_DELAY_SECONDS` (mặc định 2), `RabbitMq__HostName`, `API_BASE_URL` (mặc định `http://localhost:5000` – lời giải mở rộng: chấm xong gọi `PUT /api/submissions/{id}/result` để trạng thái đổi sang `Graded`).

---

## 3. Giải thích

### 3.1. Vì sao trả `202 Accepted` chứ không phải `200 OK`?

- `200 OK` nghĩa là **kết quả nằm trong phản hồi**. Với `POST /api/submissions/sync-demo` máy khách phải chờ **2 042 ms** mới nhận `{"status":"Graded","score":8}`.
- `202 Accepted` nghĩa là **đã tiếp nhận, xử lý chưa xong, hỏi lại sau** (kèm `Location` và `statusUrl`). Đo thật: lần POST đầu ≈ 317 ms (mở kết nối tới broker lần đầu), các lần sau chỉ **2,7–4,6 ms**.
- Hàng đợi **không làm việc chấm nhanh hơn** (vẫn 2 giây/bài) – nó chỉ dời thời gian chờ ra khỏi kết nối HTTP sang tiến trình nền.

### 3.2. Luồng 5 bước

```text
Sinh viên ──① POST──▶ Submission.Api :5000 ──③ publish──▶ RabbitMQ: edusubmit.grading.jobs ──④ deliver──▶ Grading.Worker
          ◀──② 202───  (cấp submissionId,                  (durable queue,                              ⑤ chấm 2s → BasicAck
                        status Processing)                   persistent message)                          → broker xóa thông điệp
```

| Bước | Ai làm | Đồng bộ / bất đồng bộ |
| :-: | :--- | :--- |
| ① ② | API nhận bài, cấp mã, trả 202 | Đồng bộ (HTTP, vài ms) |
| ③ | API đóng gói `GradingJobMessage` (JSON) gửi vào hàng đợi | Bất đồng bộ (put không chặn) |
| ④ | RabbitMQ giao cho **một** worker đang rảnh (`prefetch = 1`) | Bất đồng bộ (notify) |
| ⑤ | Worker chấm xong mới `BasicAckAsync`, broker xóa thông điệp | Bất đồng bộ |

### 3.3. `Ready` và `Unacked`

- **Ready**: thông điệp đang nằm chờ, chưa giao cho ai. Ví dụ tắt worker rồi nộp 3 bài → `Ready = 3, Unacked = 0`.
- **Unacked**: đã giao cho worker nhưng worker **chưa xác nhận**. Ví dụ worker đang chấm 10 giây → `Ready = 0, Unacked = 1`. Nếu worker chết, broker trả thông điệp về `Ready` và giao lại kèm cờ `Redelivered` (in ra `GIAO LAI`).

### 3.4. BT2 – 3 worker, 10 bài (chạy thật 17/12/2026)

Lúc vừa gửi xong: `edusubmit.grading.jobs  Ready 7  Unacked 3  Consumers 3`.

| Worker | Bài đã chấm | Số bài |
| :-: | :--- | :-: |
| W1 | 1011 · 1014 · 1017 | 3 |
| W2 | 1009 · 1012 · 1015 · 1018 | 4 |
| W3 | 1010 · 1013 · 1016 | 3 |
| **Tổng** | **không bài nào trùng** | **10** |

Giải thích: cả 3 worker là **competing consumers** trên cùng một hàng đợi, `prefetchCount = 1` nên mỗi worker chỉ cầm 1 bài chưa xong, RabbitMQ chia vòng tròn → 3/4/3. 10 bài × 2 giây: 1 worker ≈ 20 giây, 3 worker ≈ 8 giây (15:32:05 → 15:32:13), **không phải sửa API**.

### 3.5. BT3 – tắt worker trước khi ack

`GRADING_DELAY_SECONDS=10`, W1 nhận #1008 → `Ready 0 / Unacked 1`. Tắt W1 (taskkill) → `Ready 1 / Unacked 0`. Bật W2 → `[W2] Nhan #1008 (priority=1) GIAO LAI` rồi chấm xong. Nhờ `autoAck: false`, bài không mất (at-least-once).

### 3.6. BT4 – Notification.Worker nghe CÙNG hàng đợi

Kết quả thật: gửi 4 bài 1019–1022 → `Grading.Worker W2` chỉ chấm **1019**, còn `Notification.Worker` lấy mất **1020, 1021, 1022** (chỉ ghi nhật ký rồi ack) → 3 bài này **kẹt `Processing` mãi mãi**.

**Trả lời:** hai consumer trên **một** hàng đợi **không cùng nhận** mà **chia nhau** thông điệp. **Đề xuất sửa:** khi cần nhiều dịch vụ cùng phản ứng với một sự kiện, dùng **fanout exchange**: `Grading.Worker` chấm xong phát sự kiện `SubmissionGraded` vào exchange `edusubmit.submission.graded` (kiểu `fanout`); mỗi dịch vụ (thông báo, nhật ký…) khai báo **hàng đợi riêng** và `QueueBind` vào exchange đó → mỗi hàng đợi nhận **một bản sao**. Hàng đợi `edusubmit.grading.jobs` chỉ để các `Grading.Worker` chia việc chấm (Bài 7).

---

## 4. Bảng phá thử (chạy thật)

| # | Thao tác | Dự đoán | Kết quả thật | Giải thích |
| :-: | :--- | :--- | :--- | :--- |
| 1 | `POST` thiếu `answerText` (bắt buộc) | Bản giáo trình: 202, worker lỗi, `Unacked 1` kẹt mãi | Sau khi thêm kiểm tra đầu vào (BT1): **400** `{"error":"studentId va answerText la bat buoc."}`, không vào hàng đợi (`Ready` vẫn 4) | Chặn dữ liệu xấu ở cửa vào, không để lỗi xảy ra trước ack ở worker |
| 2 | `POST` JSON hỏng `{ abc` | 400 | **400** `BadHttpRequestException: Failed to read parameter ... as JSON` | Minimal API từ chối khi đọc body, chưa chạm tới hàng đợi |
| 3 | `POST` `priority = 9` | 400 | **400** `{"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}` | Kiểm tra miền giá trị 1..3 ở API (BT1) |
| 4 | Tắt RabbitMQ (`rabbitmqctl stop_app`) rồi `POST` | 500 | **500** `BrokerUnreachableException ... Connection failed, host 127.0.0.1:5672`. Bật lại (`start_app`) → POST kế tiếp **202** (#1024) | Phụ thuộc chuyển sang broker. Tác dụng phụ: #1023 đã được cấp mã nhưng không vào hàng đợi → kẹt `Processing` (cần outbox/rollback) |
| 5 | Tắt worker giữa lúc đang chấm (chưa ack) | Bài quay lại hàng đợi | `Unacked 1` → `Ready 1` → W2 nhận `GIAO LAI` và chấm xong | `autoAck: false` – broker chỉ xóa khi có ack |
| 6 | `Notification.Worker` nghe chung queue | Cả hai cùng nhận | **Sai dự đoán**: Notification lấy 3/4 bài, 3 bài kẹt `Processing` | Một hàng đợi = chia việc; muốn sao chép phải dùng fanout |
| 7 | TaskQueueDemo: gửi `hong` | Worker bị lỗi | `nack, requeue=false` – thông điệp bị loại, worker vẫn chạy | Không requeue thông điệp hỏng để tránh vòng lặp vô hạn |
| 8 | TaskQueueDemo: gửi `tam-thoi` | Mất việc | W1 `nack requeue=true` → W2 nhận `(GIAO LAI)` và ack | Lỗi tạm thời thì trả lại hàng đợi để thử lại |

---

## 5. Kiểm thử `requests.http`

10 ca: `GET /`, nộp đúng (202), BT1 priority 3 (202), hỏi trạng thái (200), 404, BT1 priority 9 (400), thiếu `answerText` (400), JSON hỏng (400), `sync-demo` (200 sau ~2 s) và ghi chú ca tắt RabbitMQ (500).

## 6. Luyện tập PI 6.2 (TaskQueueDemo)

- `MessageSender` nhận đối số thứ 3 là mức ưu tiên → `dotnet run --project src/MessageSender -- 3 gap 3`.
- `TaskProcessor` in `(uu tien 3)` và việc mức 3 chỉ xử lý **1 giây**.
- Khi dừng worker in tổng kết: `[W1] Dung worker: 4 viec xong, 2 lan nack`, `[W2] Dung worker: 5 viec xong, 0 lan nack`.
