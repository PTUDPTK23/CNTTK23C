# EduSubmit GraphQL — Bài 4: Các kiểu API phía máy khách (REST và GraphQL)

## 1. Thiết kế (5 câu hỏi thiết kế GraphQL)
1. **Màn hình cần trường nào?**
   - Danh sách bài tập (Sinh viên): `id`, `title`, `isOpen`.
   - Bảng điều khiển (Giảng viên): `id`, `title`, `dueDate`, `maxPoints` (BT1), `submissionCount`.
2. **Kiểu và quan hệ là gì?**
   - `Assignment { id: ID!, title: String!, description: String, dueDate: String, isOpen: Boolean!, maxPoints: Int!, submissionCount: Int!, submissions: [Submission!]! }`.
   - Quan hệ: một `Assignment` có nhiều `Submission { studentCode: String!, status: String! }`.
3. **Điểm vào ở đâu?**
   - `Query.assignments`: trả về danh sách bài tập qua một điểm cuối duy nhất `POST /graphql`.
4. **Resolver lấy dữ liệu từ đâu?**
   - `id`, `title`, `description`, `isOpen`, `maxPoints` đọc trực tiếp từ thuộc tính của `Assignment`.
   - `dueDate` định dạng `yyyy-MM-dd` từ `DateOnly`.
   - `submissionCount` là trường tính ra từ `assignment.Submissions.Count`.
5. **Lỗi và giới hạn?**
   - Truy vấn rỗng, sai dạng `assignments { ... }`, hoặc hỏi trường không có trong `SupportedAssignmentFields` → HTTP `400 Bad Request` kèm `{ "data": null, "errors": [...] }`.
   - Hợp lệ → HTTP `200 OK` kèm `{ "data": { "assignments": [...] }, "errors": null }`.

## 2. Giải thích kỹ thuật
- **Vì sao dùng `Dictionary<string, object?>` ở máy chủ?**
  Vì hình dạng JSON trả về thay đổi theo từng truy vấn của máy khách. Nếu dùng DTO cố định thì các trường không được hỏi vẫn xuất hiện với giá trị `null`. `Dictionary<string, object?>` chỉ chứa đúng các khóa được hỏi.
- **Vì sao dùng `JsonElement` ở máy khách?**
  Máy khách gửi nhiều truy vấn với tập trường khác nhau nên không ép cứng một DTO. `JsonElement` cho phép đọc động dữ liệu JSON trả về theo đúng các trường đã yêu cầu.
- **Chọn REST hay GraphQL cho EduSubmit?**
  Kết hợp cả hai: giữ **REST** cho các thao tác cốt lõi (tạo bài tập, nộp bài, đọc trạng thái một lượt nộp) vì hợp đồng rõ ràng và tận dụng HTTP cache; dùng **GraphQL** cho các màn hình tổng hợp (danh sách gọn cho di động, bảng điều khiển giảng viên) để tránh over-fetching và under-fetching.

## 3. Bảng phá thử (EduSubmit GraphQL)
| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| `{ assignments { Title } }` | 400 báo lỗi trường `Title` | `400 "Truong khong ho tro: Title..."` | So khớp tên trường phân biệt hoa thường (`StringComparer.Ordinal`). |
| `{ assignments { title submissions { status } } }` | 400 vì chưa hỗ trợ lồng | `400 "Truy van can co dang..."` | Bộ phân tích Regex tối giản chưa hỗ trợ cặp `{ }` lồng nhau. |
| `POST /graphql` thiếu `Content-Type` | 415 Unsupported Media Type | `415` | Model binding của ASP.NET Core yêu cầu `application/json`. |
| `GET /graphql` | 405 Method Not Allowed | `405` | Chỉ ánh xạ `MapPost("/graphql", ...)`. |
| Tắt máy chủ rồi chạy máy khách | Lỗi kết nối | `Connection refused` | Máy chủ và máy khách là hai tiến trình độc lập giao tiếp qua HTTP. |
