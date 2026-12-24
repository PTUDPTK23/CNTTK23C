# Bài 4: Các kiểu API phía máy khách – REST và GraphQL

- **Sinh viên:** Lê Sơn Bá
- **MSSV:** DTC245140150

## Nội dung thư mục

1. **`BookGraphql/`** (Phần 2 – Luyện tập):
   - Máy chủ tối giản (`BookGraphql.Api`, cổng `5200`) và máy khách (`BookGraphql.Client`) tự cài đặt quy trình Nhận → Phân tích (Regex) → Kiểm tra → Phân giải (`ShapeBook`) → Trả JSON `{ data, errors }`.
   - Tệp kiểm thử `BookGraphql/requests.http` (7 ca).
2. **`GraphqlSubmissionSystem/`** (Phần 3 – EduSubmit GraphQL):
   - Máy chủ (`Submission.GraphqlApi`, cổng `5000`) với `SimpleGraphqlExecutor.cs`, hỗ trợ `id`, `title`, `description`, `dueDate`, `isOpen`, `maxPoints` (**BT1**), `submissionCount` và điểm cuối REST `/api/assignments` để đối chiếu.
   - Máy khách (`Submission.GraphqlClient`) chạy truy vấn danh sách gọn SV, bảng điều khiển GV, BT1 `maxPoints`, truy vấn lỗi `400`, đo dung lượng REST (`635 byte`) vs GraphQL (`189 byte`), và **BT3** đo 10 lần gọi.
   - Xem chi tiết phần 5 câu hỏi thiết kế, giải thích `Dictionary`/`JsonElement`, kết quả chạy và bảng phá thử tại [`GraphqlSubmissionSystem/README.md`](GraphqlSubmissionSystem/README.md).
