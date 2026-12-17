# Ảnh minh chứng Bài 6

Ngày 17/12/2026 · Vũ Ngọc Anh Thuyên · dtc245200428

| Mốc | Ảnh | Kết quả quan sát |
|---:|---|---|
| 01 | [01-build.png](minh-chung/01-build.png) | Hai solution và Notification.Worker build thành công. |
| 02 | [02-demo-ready5.png](minh-chung/02-demo-ready5.png) | Trước khi bật TaskProcessor, demo.task.queue có 5 việc Ready và 0 Unacked. |
| 03 | [03-demo-worker.png](minh-chung/03-demo-worker.png) | W1 và W2 chia việc. Ưu tiên 3 mất khoảng 1 giây. Worker giao lại việc lỗi tạm và loại thông điệp JSON hỏng. |
| 04 | [04-api-202.png](minh-chung/04-api-202.png) | POST trả 202 và Location cho bài 1001. GET cùng ID trả 200 với trạng thái Processing. |
| 05 | [05-bt1-priority3.png](minh-chung/05-bt1-priority3.png) | Bài 1002 mang priority=3 từ API đến worker. Worker chấm 8 điểm rồi ACK. |
| 06 | [06-bt1-priority9.png](minh-chung/06-bt1-priority9.png) | API từ chối priority=9 và priority=0 với HTTP 400. |
| 07 | [07-loi-http.png](minh-chung/07-loi-http.png) | GET / trả 200, ID không tồn tại trả 404, dữ liệu rỗng hoặc JSON hỏng trả 400. |
| 08 | [08-edusubmit-ready3.png](minh-chung/08-edusubmit-ready3.png) | Khi worker dừng, ba bài 1003–1005 được tiếp nhận. RabbitMQ giữ cả ba ở Ready. |
| 09 | [09-cham-het.png](minh-chung/09-cham-het.png) | Worker chấm và ACK đủ ba ID. Hàng đợi trở về Ready=0, Unacked=0. |
| 10 | [10-bt2-ba-worker.png](minh-chung/10-bt2-ba-worker.png) | Ba worker chấm đủ 10 bài từ 1006 đến 1015. Mỗi ID xuất hiện một lần trong các dòng chấm. |
| 11 | [11-bt3-truoc.png](minh-chung/11-bt3-truoc.png) | W1 đang giữ bài 1016. Hàng đợi có Ready=0, Unacked=1. |
| 12 | [12-bt3-sau.png](minh-chung/12-bt3-sau.png) | Sau khi W1 dừng trước ACK, cùng hàng đợi có Ready=1, Unacked=0. |
| 13 | [13-bt3-giao-lai.png](minh-chung/13-bt3-giao-lai.png) | W2 nhận lại bài 1016 với cờ GIAO LAI, chấm 8 điểm rồi ACK. |
| 14 | [14-bt4-chung-queue.png](minh-chung/14-bt4-chung-queue.png) | Grading.Worker chấm 1017 và 1019. Notification.Worker nhận 1018 và 1020. |

## Chạy lại trong VS Code

Từ thư mục Bai6, làm theo [hướng dẫn khởi động broker](README.md). Mở PowerShell tại thư mục này. Để kiểm tra cách truyền priority rồi mở menu thí nghiệm, chạy lần lượt hai lệnh sau.

```powershell
.\selftest-chup-minh-chung.ps1
.\chup-minh-chung.ps1
```

Chọn lần lượt `2`, `3`, `4`, `8`, `10`, `11`, `14` hoặc `ALL`. Dùng `Win + Shift + S` ở mỗi mốc script tạm dừng. Với BT3, chọn 30 giây cho W1 và chụp trạng thái 0 Ready / 1 Unacked trước khi dừng W1. Các ảnh 06 và 07 có thể chụp lại bằng REST Client trong [requests.http](requests.http). Chỉ thao tác trên queue riêng của bài. [Nhật ký theo mốc](minh-chung/nhat-ky-kiem-thu)
