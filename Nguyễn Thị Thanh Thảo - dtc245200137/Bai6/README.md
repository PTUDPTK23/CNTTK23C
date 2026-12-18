# Bai 6: AsyncQueueSubmissionSystem
- Sinh vien: Nguyen Thi Thanh Thao (`dtc245200137`)
- Mon: PTUDPT-K23C

## 1. Chay he thong
- Chay RabbitMQ (`rabbitmq:3-management`) va cac project/worker.
- Minh chung chay duoc:
  - ![CD1](anh/CD1.png)
  - ![CD2](anh/CD2.png)

## 2. Bang pha thu
| Ca | Kich ban | Ky vong | Thuc te | Anh |
| --- | --- | --- | --- | --- |
| PT1 | Nop bai hop le | `202 Accepted`, vao queue | Khop anh | ![PT1](anh/PT1.png) |
| PT2 | Sai `priority` / thieu truong | `400 Bad Request` | Khop anh | ![PT2](anh/PT2.png) |
| PT3 | Worker dung khi chua ACK (`redelivered`) | Giao lai cho worker khac | Khop anh | ![PT3](anh/PT3.png) |
| PT4 | Broker dung khi gui bai | Loi ket noi / `500` | Khop anh | ![PT4](anh/PT4.png) |

## 3. Giai thich
1. **Vi sao tra `202 Accepted` thay vi `200 OK`?** Request da duoc tiep nhan va dua vao queue de xu ly bat dong bo, chua cham xong nen khong tra ket qua cuoi cung ngay.
2. **Y nghia `Ready` va `Unacked`:** `Ready` la so message dang cho worker lay; `Unacked` la so message da giao cho worker nhung chua ACK (neu worker chet, broker se giao lai).
3. **Nhieu worker / `Notification.Worker` cung doc 1 hang doi:** Broker phan phoi job theo co che competing consumers (va `prefetch` / manual ACK) de tranh mat tin va tang thong luong; neu can thong bao song song cho nhieu kenh thi dung exchange/queue rieng cho notification.
