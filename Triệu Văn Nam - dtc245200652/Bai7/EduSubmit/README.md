# Bài 7 — EduSubmit (RabbitMQ + .NET 10.0 + SignalR)

- **Môn học**: CNTTK23C — Phát triển ứng dụng phân tán
- **MSSV / Prefix**: `dtc245200652` (`[dtc245200652]`)
- **Broker**: RabbitMQ (`rmq-dtc245200652` / `localhost`), thư viện `RabbitMQ.Client` 7.3.1
- **Runtime**: .NET 10.0 SDK

## Kiến trúc 5 project
- `EduSubmit.Contracts`: hợp đồng sự kiện (`SubmissionGradedEvent`), tên exchange/queue và tag MSSV.
- `EduSubmit.Judge`: publisher phát sự kiện `submission.graded` lên topic exchange `edusubmit.events` kèm `MessageId = EventId`.
- `EduSubmit.Notify`: consumer nghe `edusubmit.notify.queue`, chống trùng bằng `ConcurrentDictionary` theo `EventId` và `BasicAckAsync` thủ công.
- `EduSubmit.Audit`: consumer nghe `edusubmit.audit.queue`, ghi log kiểm toán, chống trùng theo `EventId` và `BasicAckAsync` thủ công.
- `EduSubmit.Api`: Minimal API (`POST/GET /api/submissions`, health `/`), SignalR hub `/hubs/submissions`, và `SubmissionEventsBridge` đẩy sự kiện ra client.

## Kết quả 8 ca kiểm thử (`requests.http`)
- Ca 1 (`GET /`): `200 OK`
- Ca 2 (`POST /api/submissions` hợp lệ): `202 Accepted` (`duplicate: false`)
- Ca 3 (`POST /api/submissions` trùng `SUB-1001`): `202 Accepted` (`duplicate: true`)
- Ca 4 (`POST /api/submissions` thiếu trường): `400 Bad Request`
- Ca 5 (`GET /api/submissions/SUB-1001`): `200 OK`
- Ca 6 (`GET /api/submissions/SUB-9999`): `404 Not Found`
- Ca 7 (`POST /hubs/submissions/negotiate?negotiateVersion=1`): `200 OK`
- Ca 8 (`GET /api/submissions/SUB-1001` sau khi Judge phát sự kiện): `200 OK`

## Phá thử PT1–PT4
- **PT1 — PubSubDemo (`order.*` vs `order.#`)**:
  - Dự đoán: *(điền dự đoán trước khi chạy)*
  - Minh chứng: `../anh/PT1.png`
  - Kết quả thật: *(điền kết quả đối chiếu với ảnh)*
  - Giải thích: *(số từ routing key, `*` vs `#`, cửa sổ in `Nhan`)*
- **PT2 — EduSubmit (tắt API/consumer, gửi trùng, bật lại)**:
  - Dự đoán: *(điền dự đoán trước khi chạy)*
  - Minh chứng: *(bổ sung `../anh/PT2a.png`, `../anh/PT2b.png` khi chạy xong)*
  - Kết quả thật: *(điền kết quả thật)*
  - Giải thích: *(worker có lỗi không, vị trí 2 sự kiện khi tắt, hành vi khi bật lại)*
- **PT3 — Consumer dừng giữa chừng**: `autoAck: false` giữ message chưa ACK trên queue cho đến khi worker bật lại.
- **PT4 — SignalR rớt / join lại group `sub:SUB-1001`**: ghi nhận `../anh/PT4a.png` và đối chiếu log `SubmissionEventsBridge`.




