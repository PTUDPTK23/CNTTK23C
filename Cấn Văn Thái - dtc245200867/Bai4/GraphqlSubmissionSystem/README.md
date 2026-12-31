# GraphqlSubmissionSystem (EduSubmit)

## Bước 1: build
![build](images/edusubmit-build.png)
Thấy: `dotnet build` báo `Build succeeded, 0 Error(s)`.
Giải thích: tạo solution `GraphqlSubmissionSystem` gồm `Submission.GraphqlApi` và `Submission.GraphqlClient`.

## Bước 2-7: Kết quả chạy máy khách và đo byte
![client](images/edusubmit-client.png)
Thấy:
- Truy vấn gọn (sinh viên): trả `id, title, isOpen`.
- Truy vấn bảng điều khiển (giảng viên): trả `id, title, dueDate, submissionCount, maxPoints` (có BT1 `maxPoints`).
- Truy vấn lỗi (`score`): trả `Loi 400: Truong khong ho tro: score`.
- So sánh byte: REST `GET /api/assignments` = `636 byte`, GraphQL `POST /graphql` = `189 byte` (nhẹ hơn ~70,3%).

## Bước 8: requests.http và phá thử
![requests](images/edusubmit-requests.png)
Thấy: các ca kiểm thử trong `requests.http` trả đúng các mã `200`, `400`, `405`, `415`.
Xem đầy đủ bảng phá thử và giải thích thiết kế tại [`../README.md`](../README.md).
