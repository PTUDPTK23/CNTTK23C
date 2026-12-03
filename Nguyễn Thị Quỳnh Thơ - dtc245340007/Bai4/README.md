# Bài 4 · Các kiểu API phía máy khách: REST và GraphQL

Thư mục thực hành gồm hai phần theo lộ trình Bài 4:

1. [`BookGraphql/`](./BookGraphql/README.md) — Phần 2: Tự tay xây dựng máy chủ GraphQL tối giản (cổng `5200`), máy khách console và `requests.http`.
2. [`GraphqlSubmissionSystem/`](./GraphqlSubmissionSystem/README.md) — Phần 3: Áp dụng vào hệ thống **EduSubmit GraphQL** (cổng `5000`), kèm `maxPoints` (BT1), so sánh kích thước phản hồi REST vs GraphQL, đo hiệu năng 10 lần gọi (BT3), `requests.http` (11 ca) và tài liệu giải thích + bảng phá thử đầy đủ.

## Chạy nhanh EduSubmit GraphQL

```powershell
# Terminal 1 - Máy chủ (cổng 5000)
dotnet run --project GraphqlSubmissionSystem/src/Submission.GraphqlApi --urls http://localhost:5000

# Terminal 2 - Máy khách
dotnet run --project GraphqlSubmissionSystem/src/Submission.GraphqlClient -- http://localhost:5000
```

Xem chi tiết 5 câu hỏi thiết kế, giải thích `Dictionary` / `JsonElement`, chọn REST hay GraphQL cho EduSubmit, số đo byte và bảng phá thử tại [GraphqlSubmissionSystem/README.md](./GraphqlSubmissionSystem/README.md).

## Ảnh minh chứng nhanh

- **EduSubmit GraphQL Client (2 hình dạng JSON, BT1 `maxPoints`, lỗi `400`, đo byte & BT3)**:
  ![EduSubmit Client](./GraphqlSubmissionSystem/images/edusubmit-client-run.png)
- **So sánh kích thước phản hồi REST vs GraphQL**:
  ![So sánh byte REST vs GraphQL](./GraphqlSubmissionSystem/images/edusubmit-byte-chart.png)
- **Kiểm thử HTTP & phá thử EduSubmit**:
  ![Phá thử EduSubmit](./GraphqlSubmissionSystem/images/edusubmit-api-http-tests.png)
- **BookGraphql Client (Phần 2)**:
  ![BookGraphql Client](./BookGraphql/images/book-client-run.png)
