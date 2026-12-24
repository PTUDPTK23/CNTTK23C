# Kết quả chạy xác minh Phần 3

Các dòng dưới đây được ghi lại từ lần chạy thật với RabbitMQ Docker đang bật. Đây là log kết quả, không phải ảnh chụp màn hình.

## Build và luồng API → queue → Worker

```text
dotnet build AsyncQueueSubmissionSystem.slnx
Build succeeded.
    0 Warning(s)
    0 Error(s)

GET / -> 200 {"service":"Submission.Api","status":"running"}
POST /api/submissions -> 202 {"submissionId":1001,"status":"Processing","statusUrl":"/api/submissions/1001"}
RabbitMQ truoc worker: edusubmit.grading.jobs Ready=4, Unacked=0, Consumers=0
W24896 dang lang nghe hang doi edusubmit.grading.jobs. Delay=2s
[W24896] Da cham submission 1001: score=8, student=SV001, priority=1 (tong 1)
[W24896] Da cham submission 1002: score=8, student=SV002, priority=1 (tong 2)
[W24896] Da cham submission 1003: score=8, student=SV003, priority=1 (tong 3)
[W24896] Da cham submission 1004: score=8, student=SV004, priority=1 (tong 4)
RabbitMQ sau worker: Ready=0, Unacked=0
```

## BT1 — đầu vào

```text
GET /api/submissions/1001 -> HTTP 200 {"submissionId":1001,"status":"Processing"}
GET /api/submissions/9999 -> HTTP 404
POST thiếu answerText -> HTTP 400
POST priority=9 -> HTTP 400 {"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}
POST JSON sai cú pháp -> HTTP 400
POST priority=3 -> HTTP 202; worker nhận submission 1001 (priority=3), chấm xong rồi ACK
```

## BT2 — 3 worker chia 10 bài

```text
W1 chấm: 1005, 1008, 1011, 1014 (4 bài)
W2 chấm: 1006, 1009, 1012 (3 bài)
W3 chấm: 1007, 1010, 1013 (3 bài)
Tổng: 10 submission khác nhau, không bị chấm trùng.
```

## BT3 — giao lại sau khi worker dừng đột ngột

```text
W1 nhận #1022, priority=1, delay=30s
Đóng tiến trình W1 trước khi ACK
RabbitMQ sau khi phát hiện mất kết nối: Ready=1, Unacked=0, Consumers=0
W2 nhận #1022 GIAO LAI, chấm 2s
W2 Da cham submission 1022: score=8, student=BT3-SV, priority=1
```

## BT4 — Notification và Grading nghe cùng queue

```text
Grading.Worker nhận/chấm: 1016, 1018, 1020
Notification.Worker nhận/ACK: 1017, 1019, 1021
Kết quả: sáu message chia giữa hai consumer; Notification lấy ba bài khỏi luồng chấm.
```
