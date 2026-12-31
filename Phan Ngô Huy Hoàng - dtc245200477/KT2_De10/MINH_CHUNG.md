# Minh chứng chạy thực hành — Bài kiểm tra số 2 (Mã đề 10)

**Đề tài:** Giao nước uống (gRPC + RabbitMQ, Câu 1 → Câu 10)

---

### Hình 1. Khởi động RabbitMQ trên Docker và restore/build toàn bộ solution (Câu 1, 2, 3)
*Chú thích:* Bật container `test02-rabbitmq`, chạy `dotnet restore Test02Starter.slnx` và `dotnet build Test02Starter.slnx --no-restore` — cả 3 project `Client`, `Worker`, `Server` biên dịch thành công (`Build succeeded`).

![Hình 1 - Build solution thành công](images/01-build-solution.jpg)

---

### Hình 2. Khởi động Worker độc lập trước dịch vụ gRPC Server (Câu 7)
*Chú thích:* Chạy `dotnet run --project Worker` khi Server chưa bật — Worker kết nối thành công tới RabbitMQ, tự khai báo hàng đợi `office.water` và lắng nghe bình thường (`[Worker] Đang lắng nghe hàng đợi 'office.water'...`).

![Hình 2 - Worker chạy trước Server](images/02-worker-start-before-server.jpg)

---

### Hình 3. Khởi động dịch vụ gRPC Server (Câu 2)
*Chú thích:* Chạy `dotnet run --project Server` — dịch vụ gRPC khởi động thành công và lắng nghe kết nối HTTP/2 tại `http://localhost:5000`.

![Hình 3 - Khởi động Server gRPC](images/03-server-start.jpg)

---

### Hình 4. Client gửi 2 yêu cầu hợp lệ và nhận mã phiếu (Câu 3, 5)
*Chú thích:* Chạy `dotnet run --project Client` với `"Phòng A101" 3` và `"Hội trường B" 5` — Client gọi RPC `RequestWater` và nhận về lần lượt 2 mã phiếu `W-1C8A7E6C` và `W-38BBB7ED`.

![Hình 4 - Client gọi thành công và nhận mã phiếu](images/04-client-valid-requests.jpg)

---

### Hình 5. Server tạo JSON và gửi phiếu lên hàng đợi `office.water` (Câu 5, 6)
*Chú thích:* Log phía Server cho thấy 2 lời gọi `/water.WaterService/RequestWater` tạo JSON chứa đúng mã phiếu `W-1C8A7E6C`, `W-38BBB7ED`, địa điểm giao và số bình, gửi hoàn tất lên hàng đợi `office.water` qua default exchange trước khi trả phản hồi gRPC.

![Hình 5 - Server gửi phiếu JSON lên RabbitMQ](images/05-server-publish-rabbitmq.jpg)

---

### Hình 6. Worker giải mã JSON và ghi thông tin từng phiếu ra console (Câu 7, 8)
*Chú thích:* Worker nhận 2 thông điệp từ hàng đợi `office.water`, giải mã JSON và ghi mỗi phiếu 1 dòng gồm mã phiếu, địa điểm giao và số bình khớp hoàn toàn với Client và Server (`W-1C8A7E6C` — `Phòng A101` — `3`, `W-38BBB7ED` — `Hội trường B` — `5`).

![Hình 6 - Worker giải mã và in phiếu ra console](images/06-worker-consume-valid.jpg)

---

### Hình 7. Client gửi 2 yêu cầu không hợp lệ và nhận lỗi `InvalidArgument` (Câu 4)
*Chú thích:* Thử truyền địa điểm chỉ chứa khoảng trắng (`"   " 2`) và số bình nhỏ hơn 1 (`"Phòng C202" 0`) — Client nhận thông báo `Lỗi gRPC (InvalidArgument): Địa điểm giao không được trống và số bình phải lớn hơn hoặc bằng 1.`.

![Hình 7 - Client nhận lỗi InvalidArgument](images/07-client-invalid-requests.png)

---

### Hình 8. Server từ chối dữ liệu sai bằng lỗi `InvalidArgument` trước khi gửi thông điệp (Câu 4)
*Chú thích:* Log phía Server ghi nhận `Error status code 'InvalidArgument'` cho cả 2 yêu cầu sai và dừng xử lý trước bước gửi thông điệp lên RabbitMQ.

![Hình 8 - Server trả lỗi InvalidArgument](images/08-server-invalid-argument.png)

---

### Hình 9. Worker không nhận thông điệp rác khi yêu cầu bị lỗi `InvalidArgument` (Câu 4)
*Chú thích:* Quan sát cửa sổ Worker sau khi gửi 2 yêu cầu sai — không có thêm thông điệp nào được đẩy vào hàng đợi `office.water` (chỉ có 2 phiếu hợp lệ ban đầu).

![Hình 9 - Worker không nhận thông điệp từ các yêu cầu lỗi](images/09-worker-unchanged-after-invalid.png)

---

### Hình 10. Kiểm tra Client & RabbitMQ cho Câu 9 và Câu 10
*Chú thích:* Trên Client hiển thị `Lỗi dữ liệu (InvalidArgument)`, thực hiện `docker pause`/`unpause` kiểm tra deadline, bơm 1 thông điệp JSON sai cú pháp (`{json-sai`) vào hàng đợi `office.water` (`routed: True`), gọi tiếp phiếu hợp lệ `"Thư viện Tầng 2" 10` nhận mã `W-C62DA17E`, và kiểm tra `office.water` sạch bóng (`0  0  0`).

![Hình 10 - Client và RabbitMQ kiểm tra Câu 9 và Câu 10](images/10-client-question-9-10.png)

---

### Hình 11. Log phía Server khi Client ngắt theo deadline (499) và xử lý phiếu tiếp theo (Câu 9, 10)
*Chú thích:* Server ghi nhận `HTTP/2 POST ... 499` khi Client quá hạn chờ, sau đó vẫn nhận và gửi thành công phiếu kế tiếp (`W-C62DA17E`, `Thư viện Tầng 2`, `10` bình) lên hàng đợi `office.water` (`200 OK`).

![Hình 11 - Server log Câu 9 và Câu 10](images/11-server-question-9-10.png)

---

### Hình 12. Worker tắt auto-ack, từ chối JSON sai cú pháp (`requeue=false`) và xử lý tiếp phiếu hợp lệ (Câu 10)
*Chú thích:* Worker khởi động với `autoAck=false`, bắt lỗi thông điệp `{json-sai` và từ chối với `requeue=false`, sau đó tiếp tục nhận và xử lý thành công phiếu hợp lệ kế tiếp (`[Worker] Mã phiếu: W-C62DA17E | Địa điểm giao: Thư viện Tầng 2 | Số bình: 10`).

![Hình 12 - Worker xử lý lỗi JSON và nhận tiếp phiếu kế](images/12-worker-question-10.png)
