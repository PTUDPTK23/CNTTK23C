
## PT1 - Wildcard * và # (PubSubDemo)
- Dự đoán: Routing key `order.created.v2` có 3 từ (`order`, `created`, `v2`). Cửa sổ `order.#` sẽ nhận, cửa sổ `order.*` không nhận.
- Kết quả thật:
- Giải thích:

- Kết quả thật: Cửa sổ `order.#` in `Nhan: EVT-0137-b67fba [order.created.v2] v1.0`; cửa sổ `order.*` không nhận.
- Giải thích: `order.created.v2` có 3 từ (`order`, `created`, `v2`). Wildcard `*` chỉ khớp đúng 1 từ sau `order.` nên không khớp, còn `#` khớp 0 hoặc nhiều từ nên khớp cả chuỗi.

## PT4 - Chống trùng lặp EventId (PubSubDemo)
- Dự đoán: Khi bật khối kiểm tra trùng (`processedIds.TryAdd`), mỗi `EventId` chỉ xử lý/in 1 lần dù gửi `--dup`. Khi comment khối đó, cùng một `EventId` sẽ bị in 2 lần.
- Kết quả thật:
- Giải thích:

- Kết quả thật: Lần 1 (có `processedIds.TryAdd`), mỗi `EventId` chỉ xử lý 1 lần (`#1`). Lần 2 (comment dòng 56–62, restart subscriber và gửi `--dup`), `EventPublisher` phát `EVT-0137-8b0ef5` và subscriber vẫn nhận/xử lý qua nhánh chính không bị chặn trùng.
- Giải thích: Thiếu idempotency guard khiến consumer xử lý trùng message khi gửi `--dup`/retry. Với sự kiện "đã thanh toán", xử lý 2 lần có thể gây trừ tiền 2 lần hoặc giao hàng 2 lần.

- Ket qua that: Lan 1 (co TryAdd), moi EventId chi xu ly 1 lan (#1). Lan 2 (tat TryAdd, gui --dup EVT-0137-8b0ef5), van di qua nhanh xu ly chinh.
- Giai thich: Thieu idempotency guard khien consumer xu ly trung khi retry/dup; voi su kien da thanh toan co the gay tru tien 2 lan.

## PT2 - Queue giu tin khi tat Service (EduSubmit)
- Du doan: Tat Grading.Worker van gui duoc submission; message nam cho trong Queue, bat lai Worker se nhan duoc.
- Ket qua that:
- Giai thich:
- Ket qua that (PT2): Khi Grading.Worker tat, POST /api/submissions tra ve 202 Accepted (submission 13701) va message duoc giu trong edusubmit.grading.jobs (Ready = 1); bat lai Worker luc 17:19:24 thi nhan, cham score=8 va phat submission.graded.
- Giai thich: Queue durable (D) va message persistent giup RabbitMQ giu lai job khi consumer offline, tranh mat du lieu.
- Ket qua that (PT2): Khi Grading.Worker tat, POST /api/submissions tra ve 202 Accepted (submission 13701) va message duoc giu trong edusubmit.grading.jobs (Ready = 1); bat lai Worker luc 17:19:24 thi nhan, cham score=8 va phat submission.graded.
- Giai thich: Queue durable (D) va message persistent giup RabbitMQ giu lai job khi consumer offline, tranh mat du lieu.
