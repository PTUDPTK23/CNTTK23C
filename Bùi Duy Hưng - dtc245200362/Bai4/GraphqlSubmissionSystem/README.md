# EduSubmit GraphQL (`GraphqlSubmissionSystem`)

## Cách chạy
- Máy chủ: `dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000`
- Máy khách: `dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000`

## Thiết kế (5 câu hỏi)
1. **Màn hình cần trường nào?** Danh sách SV: `id, title, isOpen`. Bảng điều khiển GV: `id, title, dueDate, submissionCount, maxPoints`.
2. **Kiểu và quan hệ?** `Assignment { id, title, description, dueDate, isOpen, submissionCount, maxPoints }`; có nhiều `Submission`.
3. **Điểm vào?** `Query.assignments` qua `POST /graphql`.
4. **Resolver?** 5 trường đọc thuộc tính; `dueDate` định dạng `yyyy-MM-dd`; `submissionCount` = `Submissions.Count`.
5. **Lỗi?** Rỗng, sai dạng, trường lạ -> 400 + `errors`. Hợp lệ -> 200 + `data`.

## Giải thích kỹ thuật
- `Dictionary<string, object?>`: chỉ khóa được hỏi mới xuất hiện trong JSON.
- `JsonElement`: đọc linh hoạt mọi hình dạng JSON trả về.
- REST cho thao tác cốt lõi, GraphQL cho màn hình tổng hợp.

## Bảng phá thử
| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| --- | --- | --- | --- |
| `{ assignments { Title } }` | 400 | 400 `"Truong khong ho tro: Title..."` | Phân biệt hoa thường |
| `{ assignments { title submissions { status } } }` | 400 | 400 `"Truy van can co dang: ..."` | Chưa hỗ trợ lồng |
| `{ assignment(id: 1) { title } }` | 400 | 400 `"Truy van can co dang: ..."` | Chưa hỗ trợ argument |
| Thiếu `Content-Type` | 415 | `415 Unsupported Media Type` | Cần `application/json` |
| `GET /graphql` | 405 | `405 Method Not Allowed` | Chỉ ánh xạ `MapPost` |
