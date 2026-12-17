# Hướng dẫn chụp minh chứng Bài 6 (`CHUP-ANH.md`)

Tài liệu này liệt kê trạng thái chụp của toàn bộ **14 mốc minh chứng** theo đúng thứ tự yêu cầu trong `Bai6/minh-chung/`, lý do các mốc còn thiếu và cách chạy lại từng mốc bằng script tự động [`chup-minh-chung.ps1`](chup-minh-chung.ps1).

> **Hiện trạng môi trường lúc tạo bài (17/12/2026):**
> - .NET SDK 10 (`10.0.202`, `10.0.405`) và gói `RabbitMQ.Client 7.2.2`: **đã cài và build thành công (0 lỗi)**.
> - Docker Desktop và RabbitMQ cục bộ: **chưa có trên máy** (`docker` không tồn tại trong hệ thống, WSL chưa cài distro, không có dịch vụ/cổng `5672`/`15672`).
> - Vì tuân thủ nguyên tắc không tự cài phần mềm hệ thống và không tạo ảnh giả, 3 mốc chạy độc lập không cần broker đã được **chụp ảnh thật ngay**, còn 11 mốc phụ thuộc RabbitMQ đang ở trạng thái **Cần chụp thủ công** sau khi bạn bật RabbitMQ.

---

## 1. Bật RabbitMQ trước khi chụp các mốc còn thiếu

### Cách 1 (Khuyến nghị theo slide trang 28–29): Docker Desktop
1. Cài Docker Desktop (và `wsl --update` nếu cần), khởi động đến khi biểu tượng cá voi báo **Running**.
2. Chạy container riêng cho Bài 6 trên `localhost`:
   ```powershell
   docker run -d --name edusubmit-rabbitmq -p 127.0.0.1:5672:5672 -p 127.0.0.1:15672:15672 rabbitmq:3-management
   ```
3. Kiểm tra broker sẵn sàng:
   - Mở trình duyệt: `http://localhost:15672` (đăng nhập `guest` / `guest`, chọn tab **Queues**).
   - Hoặc kiểm tra bằng dòng lệnh:
     ```powershell
     docker exec edusubmit-rabbitmq rabbitmqctl list_queues name messages_ready messages_unacknowledged consumers
     ```

### Cách 2: RabbitMQ cài cục bộ trên Windows
- Cài Erlang + RabbitMQ Server, bật plugin quản trị `rabbitmq-plugins enable rabbitmq_management` và đảm bảo cổng `5672` + `15672` đang lắng nghe trên `127.0.0.1`.

---

## 2. Danh sách 14 mốc ảnh minh chứng

| Mốc | Tên file trong `Bai6/minh-chung/` | Trạng thái | Ghi chú kiểm chứng / cần giữ trong ảnh |
|---|---|---|---|
| 01 | `01-build.png` | **Đã chụp thật** | Đã chụp cửa sổ PowerShell thật chạy `dotnet restore` và `dotnet build` cả 2 solution + `Notification.Worker` (0 lỗi). Log gốc: `minh-chung/nhat-ky-kiem-thu/01-build.txt`. |
| 02 | `02-demo-ready5.png` | **Cần chụp thủ công** | Chưa bật `TaskProcessor`. Gửi 5 việc (`MessageSender -- 5`), chụp tab Queues có `demo.task.queue`, `Ready=5`, `Unacked=0`. |
| 03 | `03-demo-worker.png` | **Cần chụp thủ công** | Bật W1 và W2 xử lý hết 5 việc, chạy thêm `3 gap 3`, `1 tam-thoi`, `hong`. Chụp log chia việc, ưu tiên 3 (1s), ACK, NACK, GIAO LAI, loại JSON lỗi. |
| 04 | `04-api-202.png` | **Cần chụp thủ công** | Bật `Submission.Api` + `Grading.Worker`. Chụp `requests.http` bên cạnh phản hồi `202 Accepted`, `Location`, `submissionId`, `Processing`, `statusUrl` và `GET` đúng ID trả `200`. |
| 05 | `05-bt1-priority3.png` | **Cần chụp thủ công** | Gửi ca 5 (`priority=3`). Chụp phản hồi `202` và dòng log `Da cham submission ... score=8 ... priority=3` cùng ID; đối chiếu ca trước mặc định `priority=1`. |
| 06 | `06-bt1-priority9.png` | **Đã chụp thật** (cần bổ sung xác minh Queues khi bật broker) | Đã chụp thật phản hồi `400 Bad Request` cho `priority=9` và `priority=0` trên `Submission.Api` đang chạy. Khi bật RabbitMQ có thể chụp kèm tab Queues (`Ready=0`) bằng script. Log gốc: `minh-chung/nhat-ky-kiem-thu/06-bt1-priority9.txt`. |
| 07 | `07-loi-http.png` | **Đã chụp thật** | Đã chụp thật `GET /` (200), thiếu `answerText` (400), JSON hỏng `{ abc` (400), `studentId` rỗng (400) và `GET /api/submissions/9999` (404). Log gốc: `minh-chung/nhat-ky-kiem-thu/07-loi-http.txt`. |
| 08 | `08-edusubmit-ready3.png` | **Cần chụp thủ công** | Dừng toàn bộ `Grading.Worker`, giữ API + RabbitMQ. Gửi đúng 3 bài, ghi lại 3 ID trả `202`. Chụp tab Queues có `edusubmit.grading.jobs`, `Ready=3`, `Unacked=0`, `Consumers=0`. |
| 09 | `09-cham-het.png` | **Cần chụp thủ công** | Bật lại `Grading.Worker`. Chụp đủ 3 dòng `Da cham` khớp 3 ID và tab Queues `Ready=0`, `Unacked=0`. |
| 10 | `10-bt2-ba-worker.png` | **Cần chụp thủ công** | Bật W1, W2, W3, xác nhận `Consumers=3`, gửi nhanh 10 bài. Chụp log 3 worker và cập nhật bảng `Worker \| Danh sách submissionId \| Số bài` trong `README.md`. |
| 11 | `11-bt3-truoc.png` | **Cần chụp thủ công** | Chỉ bật W1 với `GRADING_DELAY_SECONDS=10` (có thể tăng lên 20–30s trong script để kịp chụp và ghi rõ thời gian thực dùng). Gửi 1 bài, chụp ngay `Ready=0, Unacked=1` trước khi ACK. |
| 12 | `12-bt3-sau.png` | **Cần chụp thủ công** | Dừng cưỡng bức đúng tiến trình W1 trước khi ACK, đợi broker nhận đóng kết nối. Chụp `Ready=1, Unacked=0, Consumers=0` khi chưa bật W2. |
| 13 | `13-bt3-giao-lai.png` | **Cần chụp thủ công** | Bật W2 (`GRADING_DELAY_SECONDS=2`). Chụp log có cùng `submissionId`, dòng `GIAO LAI`, `Da cham` và ACK. |
| 14 | `14-bt4-chung-queue.png` | **Cần chụp thủ công** | Bật 1 `Grading.Worker` + 1 `Notification.Worker` (xác nhận `Consumers=2`), gửi 4 bài. Chụp log hai cửa sổ đối chiếu từng ID, sau đó dừng `Notification.Worker`. |

---

## 3. Cách chạy script hỗ trợ chụp lại từng mốc

Mở PowerShell tại thư mục `Bai6/` và chạy:

```powershell
Set-Location "d:\phát triển phân tán\CNTTK23C\Vũ Ngọc Anh Thuyên - dtc245200428\Bai6"
.\chup-minh-chung.ps1
```

Script cho phép:
- Chọn từng mốc (`02` đến `14`, hoặc `ALL` chạy tuần tự, hoặc `P` chạy các ca Phá thử trên RabbitMQ).
- Kiểm tra tự động broker `localhost:5672` / `15672` và hiển thị số liệu `Ready / Unacked / Consumers` trước khi thử.
- Tự khởi chạy đúng các tiến trình/cửa sổ cần thiết và **dừng lại tại từng mốc ổn định** để bạn bấm **`Win + Shift + S`**, lưu đúng tên file vào `Bai6\minh-chung\<ten-file>.png`, rồi nhấn **`Enter`** để chuyển sang bước tiếp theo.
- Với **BT3 (`11`, `12`, `13`)**: script mở sẵn cửa sổ quan sát `http://localhost:15672/#/queues`, cho phép nhập thời gian chấm (`10`, `20`, hoặc `30` giây) để kịp chụp `Unacked=1`, tự `Stop-Process` đúng PID của `W1` trước khi ACK, kiểm tra nếu lỡ ACK thì nhắc chạy lại ca mới, và in rõ thời gian chấm thực dùng để ghi vào `README.md`.
- Nếu muốn mở thêm `requests.http` bằng VS Code REST Client cho các mốc `04`, `05`, `06`, `07`: mở `Bai6/requests.http` trong VS Code (đã cài sẵn extension `humao.rest-client`), bấm **Send Request** và đặt tab phản hồi cạnh `requests.http` rồi dùng `Win + Shift + S`.

> **Mẹo chống lộ thông tin cá nhân khi chụp:** chỉ kéo khung `Win + Shift + S` quanh vùng VS Code / terminal / tab Queues của `http://localhost:15672`, không chụp thanh dấu trang trình duyệt, hộp thoại mật khẩu hoặc thông báo Zalo/Chrome ở nền.
