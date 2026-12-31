\# Bài 7 – Phá thử PT1–PT4 (dtc245200587)



\## PT1

\- Dự đoán: `order.created.v2` có 3 từ nên `order.#` nhận, `order.\*` bỏ qua.

\- Kết quả thật:

\- Giải thích:



\## PT2

\- Dự đoán: Worker vẫn chấm/phát event; 2 event nằm chờ ở queue (Ready tăng, chưa có consumer); bật lại `Notification.Api` sẽ nhận.

\- Kết quả thật:

\- Giải thích:



\## PT3

\- Dự đoán: Worker không báo lỗi nhưng phát sai routing key `submission.grade`, máy khách chờ 15s rồi hết giờ.

\- Kết quả thật:

\- Giải thích:



\## PT4

\- Dự đoán: Lần 1 có `processedIds` lọc trùng; lần 2 comment khối đó sẽ in trùng `EventId`.

\- Kết quả thật:

\- Giải thích:

