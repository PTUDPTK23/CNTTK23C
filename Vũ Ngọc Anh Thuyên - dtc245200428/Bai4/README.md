# Bài 4 – REST và GraphQL
- **Họ tên**: Vũ Ngọc Anh Thuyên
- **MSSV**: dtc245200428

Thư mục `Bai4/` gồm hai phần theo đúng lộ trình bài giảng:
1. [BookGraphql](BookGraphql/) — luyện tập cơ chế GraphQL cơ bản (cổng `5200`).
2. [GraphqlSubmissionSystem](GraphqlSubmissionSystem/) — áp dụng vào **EduSubmit GraphQL** (cổng `5000`), kèm BT1 (`maxPoints`), BT2 (truy vấn lồng `submissions`), BT3 (đo 10 lần byte/thời gian) và BT4 (SDL thiết kế).

---

## Phần 1: BookGraphql (cổng `5200`)

### Cấu trúc
- `BookGraphql/BookGraphql.slnx`
- `BookGraphql/requests.http` (8 ca kiểm thử `GET /`, `compactQuery`, `fullQuery`, `price`, query rỗng, `Title`, thiếu `Content-Type`, `GET /graphql`)
- `BookGraphql/src/BookGraphql.Api/Program.cs` (5 cuốn sách in-memory, `MapPost("/graphql")`, `ParseBookFields` bằng Regex, `ExecuteQuery`, `ShapeBook` bằng `Dictionary<string, object?>`, `GraphqlResponse` có `[JsonIgnore]` cho `HasErrors`)
- `BookGraphql/src/BookGraphql.Client/Program.cs` (`compactQuery`, `fullQuery`, `invalidQuery`, đọc phản hồi bằng `JsonElement?`)

### Cách chạy (PowerShell trong `BookGraphql/`)
```powershell
# Terminal 1 – Máy chủ
dotnet run --project .\src\BookGraphql.Api\BookGraphql.Api.csproj --urls http://localhost:5200

# Terminal 2 – Máy khách
dotnet run --project .\src\BookGraphql.Client\BookGraphql.Client.csproj -- http://localhost:5200
```

### Kết quả chạy thật `BookGraphql.Client` (rút gọn)
- `Truy van rut gon - chi can id va title`: trả `200 OK` gồm 5 cuốn sách, mỗi cuốn chỉ có 2 khóa `"id"` và `"title"`.
- `Truy van day du - tat ca cac truong`: trả `200 OK` gồm 5 cuốn sách với đủ 5 khóa (`id`, `title`, `author`, `year`, `genre`).
- `Truy van loi - yeu cau truong khong ho tro`: trả `Loi 400: Truong khong ho tro: price.` mà chương trình không bị sập.

### Bảng phá thử BookGraphql (6 ca đã chạy thật)

| Thao tác | Dự đoán | Kết quả thực tế (đã chạy) | Giải thích |
|---|---|---|---|
| `{ books { Title } }` | Lỗi `400` vì phân biệt hoa thường | `400 Bad Request`: `{"data":null,"errors":["Truong khong ho tro: Title."]}` | Đối chiếu trường bằng `StringComparer.Ordinal` |
| `{ book(id: 3) { title } }` | Lỗi `400` vì chưa hỗ trợ argument | `400 Bad Request`: `{"data":null,"errors":["Truy van can co dang: query { books { id title } }."]}` | Regex chỉ tìm khối `books { ... }` không có tham số |
| Body `{"query": ""}` | Lỗi `400` ở nấc kiểm tra rỗng | `400 Bad Request`: `{"data":null,"errors":["Truy van GraphQL khong duoc rong."]}` | Nấc 1 kiểm tra `string.IsNullOrWhiteSpace(query)` |
| `GET /graphql` | Lỗi `405` do sai phương thức | `405 Method Not Allowed` | Máy chủ chỉ ánh xạ `app.MapPost("/graphql", ...)` |
| Bỏ header `Content-Type` | Lỗi `415` | `415 Unsupported Media Type` | Minimal API yêu cầu `Content-Type: application/json` cho DTO |
| Tắt `BookGraphql.Api` rồi chạy Client | Bắt `HttpRequestException`, không sập | In thông báo không kết nối được `http://localhost:5200/` và thoát (`ExitCode = 0`) | Client bắt `HttpRequestException` thay vì văng lỗi |

---

## Phần 2: EduSubmit – GraphqlSubmissionSystem (cổng `5000`)

Xem chi tiết đầy đủ 18 mục trong [GraphqlSubmissionSystem/README.md](GraphqlSubmissionSystem/README.md) và file kiểm thử [GraphqlSubmissionSystem/requests.http](GraphqlSubmissionSystem/requests.http).

### 5 câu hỏi thiết kế
1. **Màn hình cần trường nào?** Danh sách sinh viên: `id`, `title`, `isOpen`. Bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `submissionCount`.
2. **Kiểu và quan hệ?** `Assignment { id, title, description, dueDate, isOpen, submissionCount, maxPoints }`; một `Assignment` có nhiều `Submission { studentCode, status }`.
3. **Điểm vào?** `Query.assignments` qua `HTTP POST /graphql`.
4. **Resolver lấy dữ liệu từ đâu?** Thuộc tính có sẵn (`id`, `title`, `description`, `isOpen`, BT1 `maxPoints`); `dueDate` định dạng `yyyy-MM-dd`; `submissionCount` tính từ `Submissions.Count`.
5. **Lỗi xử lý thế nào?** Query rỗng, sai cấu trúc hoặc trường lạ → `400 Bad Request` kèm `errors`; hợp lệ → `200 OK` kèm `data`.

### Vì sao dùng `Dictionary` và `JsonElement`?
- **`Dictionary<string, object?>` (máy chủ)**: chỉ thêm đúng các khóa máy khách hỏi trong `ShapeAssignment`, không phải tạo DTO riêng cho từng màn hình và không làm rò rỉ trường thừa.
- **`JsonElement` (máy khách)**: hình dạng JSON thay đổi theo từng truy vấn nên Client dùng `JsonElement? Data` để đọc động sau khi kiểm tra `IsSuccessStatusCode` và `Errors`.

### Kết quả đo dung lượng REST và GraphQL (đo thật)
- **1 lần gọi màn hình danh sách (`id, title, isOpen`)**: REST `GET /api/assignments` = **647 byte**, GraphQL `POST /graphql` = **189 byte** (giảm **70,8%**).
- **BT3 – 10 lần gọi (`id, title`)**: REST = **6.470 byte** (`3,51 ms`) so với GraphQL = **1.460 byte** (`4,50 ms`) — giảm **77,4%** dung lượng (~4,43 lần). Trên cùng máy không có độ trễ mạng nên thời gian gần tương đương; trên mạng di động chậm, dung lượng nhỏ giúp truyền nhanh hơn.

### Kết luận REST hay GraphQL cho EduSubmit
- **Giữ REST** cho thao tác cốt lõi (tạo bài tập, nộp bài, đọc trạng thái một lượt nộp, tận dụng cache HTTP).
- **Dùng GraphQL** cho các màn hình tổng hợp/bảng điều khiển hoặc thiết bị di động có nhiều tổ hợp trường khác nhau.

### Bảng phá thử EduSubmit (8 ca đã chạy thật)

| Thao tác | Dự đoán | Kết quả thực tế (đã chạy) | Giải thích |
|---|---|---|---|
| `{ assignments { Title } }` | Lỗi `400` vì sai hoa thường | `400 Bad Request`: `"Truong khong ho tro: Title."` | Kiểm tra trường bằng `StringComparer.Ordinal` |
| `{ assignments { id id title } }` | Trả `200`, `id` không lặp | `200 OK`, chỉ có 1 khóa `id` và `title` (`146 byte`) | `ParseAssignmentFields` dùng `.Distinct(StringComparer.Ordinal)` |
| `{ assignment(id: 1) { title } }` | Lỗi `400` vì chưa hỗ trợ argument | `400 Bad Request`: `"Truy van can co dang: query { assignments { id title } }."` | Chưa hỗ trợ tham số `(id: 1)` |
| `query { banana { id } assignments { id } }` | Regex chỉ tìm `assignments`, bỏ qua `banana` | `200 OK`, trả 3 bài tập chỉ có `"id"` (`67 byte`) | Hạn chế của Regex tối giản so với parser chuẩn (lý do dùng thư viện thật) |
| `POST /graphql` thiếu `Content-Type` | Lỗi `415` | `415 Unsupported Media Type` | Thiếu header `Content-Type: application/json` |
| `GET /graphql` | Lỗi `405` | `405 Method Not Allowed` | Chỉ ánh xạ `MapPost("/graphql", ...)` |
| Body `{"q": "query { assignments { id title } }"}` | Lỗi `400` vì `Query` là `null` | `400 Bad Request`: `"Truy van GraphQL khong duoc rong."` | `GraphqlRequest` ràng buộc khóa `"query"` |
| Tắt server rồi chạy Client | Bắt `HttpRequestException`, không sập | In thông báo lỗi kết nối `localhost` và thoát (`ExitCode = 0`) | `SendGraphqlQueryAsync` bắt `HttpRequestException` |

### Cách chạy EduSubmit (PowerShell trong `GraphqlSubmissionSystem/`)
```powershell
# Terminal 1 – Máy chủ
dotnet run --project .\src\Submission.GraphqlApi\Submission.GraphqlApi.csproj --urls http://localhost:5000

# Terminal 2 – Máy khách
dotnet run --project .\src\Submission.GraphqlClient\Submission.GraphqlClient.csproj -- http://localhost:5000
```
