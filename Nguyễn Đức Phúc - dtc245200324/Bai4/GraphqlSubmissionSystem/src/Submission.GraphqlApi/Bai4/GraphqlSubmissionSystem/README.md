# Bài 4: EduSubmit GraphQL (`GraphqlSubmissionSystem`)

## Thiết kế (5 câu hỏi thiết kế GraphQL)

1. **Màn hình cần trường nào?**
   - Danh sách sinh viên: `id`, `title`, `isOpen`.
   - Bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `maxPoints`, `submissionCount`.
2. **Kiểu và quan hệ là gì?**
   - `Assignment { id, title, description, dueDate, isOpen, maxPoints, submissionCount }`; một `Assignment` có nhiều `Submission`.
3. **Điểm vào ở đâu?**
   - `Query.assignments` (không tham số trong bản tối giản), nhận qua `POST /graphql`.
4. **Resolver lấy dữ liệu từ đâu?**
   - Các trường đọc thẳng từ thuộc tính `Assignment`; `dueDate` định dạng `yyyy-MM-dd`; `submissionCount` tính từ `Submissions.Count`.
5. **Lỗi và giới hạn?**
   - Truy vấn rỗng, sai cú pháp `assignments { ... }`, hoặc hỏi trường không nằm trong danh sách hỗ trợ → trả `400 Bad Request` kèm mảng `errors`. Truy vấn hợp lệ → `200 OK` kèm `data`.

## Giải thích kỹ thuật

- **Vì sao dùng `Dictionary<string, object?>` ở máy chủ?**
  - GraphQL cho phép máy khách tự chọn trường cần lấy, nên hình dạng JSON trả về thay đổi theo từng truy vấn. `Dictionary<string, object?>` chỉ thêm đúng các khóa được hỏi, các trường không được hỏi sẽ không xuất hiện trong JSON (khác với DTO cố định luôn trả đủ mọi thuộc tính).
- **Vì sao dùng `JsonElement?` ở máy khách?**
  - Vì mỗi truy vấn trả về một tập trường khác nhau, máy khách không thể dùng một DTO cố định để đọc `data`. `JsonElement?` cho phép đọc linh hoạt cấu trúc JSON động theo đúng truy vấn đã gửi.
- **Chọn REST hay GraphQL cho EduSubmit?**
  - Kết hợp cả hai: giữ **REST** cho các thao tác cốt lõi (tạo bài tập, nộp bài, đọc trạng thái lượt nộp) vì hợp đồng rõ ràng và tận dụng được HTTP caching; dùng **GraphQL** cho các màn hình tổng hợp (bảng điều khiển giảng viên, danh sách gọn trên di động) để tránh over-fetching và under-fetching.

## Phá thử (Thí nghiệm)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| `{ assignments { Title } }` | Lỗi 400 | `400 Bad Request` — `"Truong khong ho tro: Title."` | Tên trường phân biệt chữ hoa/thường (`StringComparer.Ordinal`). |
| `{ "query": "" }` | Lỗi 400 | `400 Bad Request` — `"Truy van GraphQL khong duoc rong."` | Kiểm tra nấc 1 trong `Execute`. |
| `POST /graphql` thiếu `Content-Type` | Lỗi 415 | `415 Unsupported Media Type` | Model binding của ASP.NET Core yêu cầu `application/json`. |
| `GET /graphql` | Lỗi 405 | `405 Method Not Allowed` | Chỉ ánh xạ `MapPost("/graphql")`. |
| Tắt máy chủ rồi chạy máy khách | Lỗi kết nối | `Loi ket noi toi http://localhost:5000: ...` | Hai tiến trình độc lập giao tiếp qua HTTP; máy khách bắt `HttpRequestException` nên không sập. |

## Chạy thử

```powershell
# Terminal 1: chạy máy chủ
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000

# Terminal 2: chạy máy khách
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
```
