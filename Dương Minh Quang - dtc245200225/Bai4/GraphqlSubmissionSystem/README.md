# Bài 4: EduSubmit GraphQL (`GraphqlSubmissionSystem`)

## 1. Thiết kế (5 câu hỏi thiết kế GraphQL)
1. **Màn hình cần trường nào?**
   - Danh sách sinh viên: `id`, `title`, `isOpen`.
   - Bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `submissionCount`, `maxPoints`.
2. **Kiểu và quan hệ là gì?**
   - `Assignment { id, title, description, dueDate, isOpen, maxPoints, submissionCount }`; một `Assignment` có nhiều `Submission`.
3. **Điểm vào ở đâu?**
   - `Query.assignments` qua một điểm cuối duy nhất `POST /graphql`.
4. **Resolver lấy dữ liệu từ đâu?**
   - Các trường `id`, `title`, `description`, `isOpen`, `maxPoints` đọc trực tiếp từ thuộc tính của `Assignment`.
   - `dueDate` định dạng `yyyy-MM-dd`.
   - `submissionCount` là trường tính ra (`assignment.Submissions.Count`).
5. **Lỗi và giới hạn?**
   - Truy vấn rỗng, sai cú pháp `assignments { ... }`, hoặc hỏi trường không có trong danh sách hỗ trợ -> trả `400 Bad Request` kèm `errors`. Hợp lệ -> `200 OK` kèm `data`.

## 2. Giải thích kỹ thuật
- **Vì sao dùng `Dictionary<string, object?>` ở máy chủ?**
  - Vì mỗi truy vấn GraphQL có thể hỏi một tập trường khác nhau. `Dictionary` giúp chỉ thêm đúng các khóa được hỏi vào JSON trả về (trường không hỏi sẽ không xuất hiện trong JSON, thay vì trả `null` hoặc cố định như DTO).
- **Vì sao dùng `JsonElement?` ở máy khách?**
  - Vì hình dạng JSON trả về thay đổi theo từng truy vấn, máy khách không cần tạo nhiều DTO cố định cho từng màn hình.
- **Chọn REST hay GraphQL cho EduSubmit?**
  - Kết hợp cả hai: giữ **REST** cho các thao tác cốt lõi (tạo bài tập, nộp bài, đọc trạng thái lượt nộp) vì hợp đồng rõ ràng và tận dụng được HTTP cache; dùng **GraphQL** cho các màn hình tổng hợp nhiều trường hoặc nhiều góc nhìn (danh sách gọn trên di động và bảng điều khiển giảng viên).

## 3. Bảng phá thử
| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| `{ assignments { Title } }` | 400 | `400` `"Truong khong ho tro: Title."` | Tên trường phân biệt chữ hoa/thường (`StringComparer.Ordinal`). |
| `{ assignments { id score } }` | 400 | `400` `"Truong khong ho tro: score."` | `score` không nằm trong `SupportedAssignmentFields`. |
| `{ "query": "" }` | 400 | `400` `"Truy van GraphQL khong duoc rong."` | Nấc kiểm tra rỗng đầu tiên trong `Execute`. |
| `POST /graphql` thiếu `Content-Type` | 415 | `415 Unsupported Media Type` | Model binding yêu cầu `application/json`. |
| `GET /graphql` | 405 | `405 Method Not Allowed` | Chỉ ánh xạ `MapPost("/graphql", ...)`. |

## 4. Cách chạy
- Terminal 1 (Server):
  ```powershell
  dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
  ```
- Terminal 2 (Client):
  ```powershell
  dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
  ```
