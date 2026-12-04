# GraphqlSubmissionSystem (Phần 3 - Bài 4: EduSubmit GraphQL)

Ứng dụng EduSubmit bổ sung điểm cuối `POST /graphql` bên cạnh REST `GET /api/assignments` trên cùng một kho dữ liệu trong bộ nhớ, phục vụ nhiều màn hình khác nhau mà không cần tạo thêm URL mới.

## Cấu trúc thư mục

- `src/Submission.GraphqlApi/Program.cs`: Khởi tạo dữ liệu mẫu 3 bài tập (có `MaxPoints` theo BT1), ánh xạ `GET /`, `GET /api/assignments`, `POST /graphql`.
- `src/Submission.GraphqlApi/SimpleGraphqlExecutor.cs`: Bộ phân tích cú pháp (Regex), kiểm tra 3 nấc theo danh sách trường hỗ trợ (`SupportedAssignmentFields`), bộ phân giải `ShapeAssignment` (gồm trường tính ra `submissionCount`), trả về `GraphqlResponse { data, errors }`.
- `src/Submission.GraphqlClient/Program.cs`: Máy khách console gửi 2 truy vấn cho 2 màn hình, truy vấn BT1 (`maxPoints`), 1 truy vấn lỗi (`score`), đo kích thước phản hồi REST vs GraphQL và benchmark 10 lần gọi (BT3), có xử lý `HttpRequestException` để không sập khi máy chủ tắt.
- `requests.http`: 14 ca kiểm thử REST Client (gồm `GET /`, `GET /api/assignments`, các truy vấn hợp lệ, BT1 `maxPoints`, trường lạ, truy vấn rỗng, sai hoa thường, thiếu `Content-Type`, sai phương thức HTTP...).

## Cách chạy

Terminal 1 (máy chủ, cổng `5000`):

```powershell
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
```

Terminal 2 (máy khách):

```powershell
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
```

## Thiết kế (5 câu hỏi thiết kế GraphQL)

1. **Màn hình cần trường nào?**
   - Danh sách bài tập trên điện thoại (SV): `id`, `title`, `isOpen`.
   - Bảng điều khiển giảng viên (GV): `id`, `title`, `dueDate`, `submissionCount`.
   - Mở rộng BT1: `id`, `title`, `maxPoints`.
2. **Kiểu và quan hệ là gì?**
   - `Assignment { id: ID!, title: String!, description: String, dueDate: String, isOpen: Boolean!, maxPoints: Int!, submissionCount: Int! }`; mỗi `Assignment` có danh sách `Submission(studentCode, status)`.
3. **Điểm vào ở đâu?**
   - `Query.assignments` qua điểm cuối duy nhất `POST /graphql`.
4. **Resolver lấy dữ liệu từ đâu?**
   - `id`, `title`, `description`, `isOpen`, `maxPoints`: đọc thẳng thuộc tính của `Assignment`.
   - `dueDate`: định dạng `DateOnly` thành chuỗi `yyyy-MM-dd`.
   - `submissionCount`: trường tính ra từ `assignment.Submissions.Count`.
5. **Lỗi và giới hạn?**
   - Truy vấn rỗng, sai dạng `assignments { ... }`, hoặc hỏi trường không có trong `SupportedAssignmentFields` (phân biệt hoa thường) → trả `400 Bad Request` kèm `{ "data": null, "errors": [...] }`.
   - Truy vấn hợp lệ → trả `200 OK` kèm `{ "data": { "assignments": [...] }, "errors": null }`.

## Giải thích kỹ thuật

### Vì sao dùng `Dictionary<string, object?>` ở máy chủ và `JsonElement` ở máy khách?

- **Ở máy chủ (`Dictionary<string, object?>`)**: Khi dùng lớp/record cố định (DTO), `System.Text.Json` sẽ tuần tự hóa toàn bộ các thuộc tính của đối tượng đó (hoặc ghi giá trị `null`). Dùng `Dictionary<string, object?>` trong `ShapeAssignment` giúp máy chủ chỉ đưa đúng những khóa có trong `requestedFields`; các trường không được hỏi sẽ **không xuất hiện** trong JSON trả về.
- **Ở máy khách (`JsonElement? Data`)**: Vì hình dạng JSON trả về thay đổi theo từng truy vấn (lúc chỉ có `id, title, isOpen`, lúc có `id, title, dueDate, submissionCount`, lúc có `maxPoints`), máy khách không thể định nghĩa một DTO cứng duy nhất cho mọi phản hồi. `JsonElement` cho phép đọc dữ liệu động theo cấu trúc truy vấn đã gửi mà vẫn an toàn.

### Chọn REST hay GraphQL cho EduSubmit?

EduSubmit chọn **cả hai** theo nhu cầu từng màn hình:
- **Giữ REST (`/api/...`)** cho các thao tác cốt lõi (tạo bài tập, nộp bài, tải tệp, đọc chi tiết một tài nguyên) vì hợp đồng cố định, đơn giản, dễ tài liệu hóa và tận dụng tốt bộ nhớ đệm HTTP (`ETag`, `Cache-Control`).
- **Thêm GraphQL (`/graphql`)** cho các màn hình đọc tổ hợp nhiều góc nhìn (danh sách gọn trên di động, bảng điều khiển giảng viên cần trường tính toán như `submissionCount`) để tránh truy xuất thừa (over-fetching), giảm dung lượng truyền tải và hạn chế phình điểm cuối.

### BT4 · Đề xuất lược đồ SDL cho bảng điều khiển giảng viên

```graphql
type Assignment {
  id: ID!
  title: String!
  dueDate: String!
  submissionCount: Int!
  gradedRate: Float!
  lateStudents: [Student!]!
}

type Student {
  code: String!
  fullName: String!
}

type Query {
  dashboard(courseId: ID!): [Assignment!]!
}
```

## Kết quả chạy thực tế

```text
Truy van gon cho danh sach bai tap
----------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "isOpen": true },
    { "id": 2, "title": "Bai tap SignalR", "isOpen": true },
    { "id": 3, "title": "Bai tap GraphQL", "isOpen": false }
  ]
}

Truy van cho bang dieu khien giang vien
---------------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "dueDate": "2026-03-15", "submissionCount": 2 },
    { "id": 2, "title": "Bai tap SignalR", "dueDate": "2026-03-22", "submissionCount": 1 },
    { "id": 3, "title": "Bai tap GraphQL", "dueDate": "2026-03-29", "submissionCount": 0 }
  ]
}

BT1 - Truy van them truong maxPoints
------------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "maxPoints": 10 },
    { "id": 2, "title": "Bai tap SignalR", "maxPoints": 10 },
    { "id": 3, "title": "Bai tap GraphQL", "maxPoints": 10 }
  ]
}

Truy van loi - truong khong ho tro
----------------------------------
Loi 400: Truong khong ho tro: score. Cac truong ho tro: id, title, description, dueDate, isOpen, maxPoints, submissionCount

So sanh kich thuoc phan hoi cho man hinh danh sach
-------------------------------------------------
REST    GET  /api/assignments : 641 byte (du moi truong)
GraphQL POST /graphql         : 189 byte (id, title, isOpen)
Tiet kiem                     : 70.5%

BT3 - Do hieu nang 10 lan goi (id, title)
----------------------------------------
REST    GET  /api/assignments : 6410 byte | 5.17 ms
GraphQL POST /graphql         : 1460 byte | 5.62 ms
```

Nhận xét BT3: GraphQL giảm tổng dung lượng từ `6410` byte xuống `1460` byte (nhỏ hơn ~4,39 lần) do không gửi `description`, `dueDate`, `isOpen`, `maxPoints` và mảng `submissions`. Trên cùng máy (`localhost`), thời gian phản hồi xấp xỉ nhau (`5.17 ms` vs `5.62 ms`) vì không có độ trễ mạng trong khi GraphQL tốn thêm chi phí phân tích cú pháp; trên mạng di động chậm, lượng byte nhỏ hơn sẽ giúp rút ngắn đáng kể thời gian tải.

## Phá thử (dự đoán → chạy thật → giải thích)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| `{ assignments { Title } }` | Lỗi 400 vì sai chữ hoa | `400` `"Truong khong ho tro: Title..."` | Kiểm tra trường dùng `StringComparer.Ordinal`, phân biệt hoa thường |
| `{ assignments { title submissions { status } } }` | Lỗi 400 vì bản học tập chưa phân tích lồng `{ }` | `400` `"Truy van can co dang: query { assignments { id title } }."` | Regex chỉ đọc một tầng `assignments { ... }`, không hỗ trợ truy vấn lồng |
| `{ assignment(id: 1) { title } }` | Lỗi 400 vì chưa hỗ trợ `assignment(...)` | `400` `"Truy van can co dang: query { assignments { id title } }."` | Regex yêu cầu đúng tên gốc `assignments` và chưa hỗ trợ argument |
| `{ assignments { id id title } }` | Thành công 200, `id` chỉ hiện 1 lần | `200` `{ "id": 1, "title": "..." }` | `ParseAssignmentFields` dùng `.Distinct(StringComparer.Ordinal)` loại bỏ trường trùng |
| Thân `{ "query": "" }` hoặc `{ "q": "..." }` | Lỗi 400 vì truy vấn rỗng/null | `400` `"Truy van GraphQL khong duoc rong."` | Sai tên khóa JSON làm `request.Query == null`, bị nấc 1 chặn ngay |
| `GET /graphql` | Lỗi 405 Method Not Allowed | `405 Method Not Allowed` | Chỉ ánh xạ `app.MapPost("/graphql", ...)` |
| `POST /graphql` thiếu `Content-Type: application/json` | Lỗi 415 Unsupported Media Type | `415 Unsupported Media Type` | Model binding Minimal API yêu cầu đúng media type JSON |
| Tắt máy chủ rồi chạy máy khách | Máy khách báo lỗi kết nối và thoát êm | `Khong ket noi duoc toi may chu http://localhost:5000: No connection could be made...` | Hai tiến trình độc lập; `try/catch (HttpRequestException)` giúp máy khách không sập |
