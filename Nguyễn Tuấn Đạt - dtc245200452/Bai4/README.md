# Bài 4: Các kiểu API phía máy khách — REST và GraphQL

- **Sinh viên:** Nguyễn Tuấn Đạt
- **MSSV:** `dtc245200452`
- **Lớp:** CNTT K23C
- **Môn học:** Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục `Bai4/`

```text
Bai4/
├─ README.md
├─ images/                                # Ảnh minh chứng kết quả chạy thật & phá thử
│  ├─ bookgraphql_run.png
│  ├─ edusubmit_run.png
│  └─ pha_thu_tests.png
├─ BookGraphql/                           # Phần 2: Máy chủ & máy khách GraphQL tối giản (cổng 5200)
│  ├─ BookGraphql.slnx
│  ├─ .gitignore
│  ├─ requests.http                       # 9 ca kiểm thử
│  └─ src/
│     ├─ BookGraphql.Api/Program.cs
│     └─ BookGraphql.Client/Program.cs
└─ GraphqlSubmissionSystem/               # Phần 3 + BT1: EduSubmit GraphQL (cổng 5000)
   ├─ GraphqlSubmissionSystem.slnx
   ├─ .gitignore
   ├─ requests.http                       # 15 ca kiểm thử (gồm đủ 8 ca phá thử)
   └─ src/
      ├─ Submission.GraphqlApi/
      │  ├─ Program.cs
      │  └─ SimpleGraphqlExecutor.cs
      └─ Submission.GraphqlClient/Program.cs
```

### Hướng dẫn chạy

**1. BookGraphql (cổng 5200):**
```powershell
# Terminal 1 - Máy chủ
cd BookGraphql
dotnet run --project src/BookGraphql.Api --urls http://localhost:5200

# Terminal 2 - Máy khách
dotnet run --project src/BookGraphql.Client -- http://localhost:5200
```

**2. EduSubmit GraphQL — `GraphqlSubmissionSystem` (cổng 5000):**
```powershell
# Terminal 1 - Máy chủ
cd GraphqlSubmissionSystem
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000

# Terminal 2 - Máy khách
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
```

---

## 2. Thiết kế (5 câu hỏi thiết kế cho EduSubmit)

1. **Màn hình cần trường nào?**
   - Màn hình danh sách bài tập cho sinh viên: `id`, `title`, `isOpen`.
   - Màn hình bảng điều khiển cho giảng viên: `id`, `title`, `dueDate`, `submissionCount`.
   - Bài tập 1 (BT1) mở rộng: thêm trường `maxPoints` để truy vấn `id`, `title`, `maxPoints`.
2. **Kiểu và quan hệ là gì?**
   - Kiểu `Assignment { id, title, description, dueDate, isOpen, submissionCount, maxPoints }` và kiểu `Submission { studentCode, status }`.
   - Quan hệ: một `Assignment` có nhiều `Submission` (`List<Submission>`).
3. **Điểm vào ở đâu?**
   - `Query.assignments` (không tham số trong bản cơ bản), nhận qua một điểm cuối duy nhất `POST /graphql`.
   - Kèm `GET /api/assignments` theo kiểu REST để so sánh kích thước phản hồi (byte).
4. **Resolver lấy dữ liệu từ đâu?**
   - Các trường `id`, `title`, `description`, `isOpen`, `maxPoints`: đọc trực tiếp từ thuộc tính của `record Assignment`.
   - `dueDate`: chuyển từ `DateOnly` sang chuỗi định dạng `"yyyy-MM-dd"`.
   - `submissionCount`: là trường tính ra (computed field), resolver đếm `assignment.Submissions.Count` nên máy khách không phải tải cả mảng `submissions`.
5. **Lỗi và giới hạn?**
   - Truy vấn rỗng (`""` hoặc sai tên khóa JSON) → `400 Bad Request` kèm `errors: ["Truy van GraphQL khong duoc rong."]`.
   - Truy vấn sai dạng `assignments { ... }` → `400 Bad Request` kèm `errors: ["Truy van can co dang: query { assignments { id title } }."]`.
   - Yêu cầu trường không có trong danh sách hỗ trợ (`SupportedAssignmentFields`) → `400 Bad Request` kèm `errors: ["Truong khong ho tro: ..."]`.
   - Truy vấn hợp lệ → `200 OK` kèm `{ "data": { "assignments": [...] }, "errors": null }`.

---

## 3. Giải thích kỹ thuật

### Vì sao dùng `Dictionary<string, object?>` ở máy chủ và `JsonElement` ở máy khách?
- **Ở máy chủ (`Dictionary<string, object?>`):** Trong GraphQL, tập trường trả về thay đổi linh hoạt theo từng truy vấn của máy khách (màn hình SV chỉ cần 3 trường, bảng điều khiển GV cần 4 trường). Nếu dùng DTO/record cố định thì các trường không được hỏi vẫn xuất hiện trong JSON với giá trị `null` hoặc mặc định. Dùng `Dictionary<string, object?>` cho phép `ShapeBook` / `ShapeAssignment` chỉ đưa đúng các khóa được hỏi vào từ điển, khi tuần tự hóa sang JSON thì hình dạng phản hồi khớp hoàn toàn với truy vấn.
- **Ở máy khách (`JsonElement? Data`):** Vì cùng một điểm cuối `POST /graphql` có thể trả về nhiều hình dạng JSON khác nhau tùy truy vấn, máy khách không cần khai báo sẵn nhiều lớp DTO cố định cho từng màn hình. Dùng `JsonElement?` giúp đọc và hiển thị động dữ liệu trong `data` sau khi đã kiểm tra mã trạng thái HTTP và mảng `errors`.

### Chọn REST hay GraphQL cho EduSubmit?
- **Chọn kết hợp cả hai** tùy theo nhu cầu từng màn hình, không bỏ REST:
  - **Giữ REST** cho các thao tác cốt lõi có hợp đồng cố định (tạo bài tập, nộp bài/tải tệp, đọc trạng thái một tài nguyên đơn lẻ) vì đơn giản, rõ ngữ nghĩa HTTP (`GET`/`POST`/`PUT`/`DELETE`) và tận dụng tốt bộ nhớ đệm HTTP (`ETag`, `Cache-Control`, CDN).
  - **Dùng GraphQL** cho các màn hình đọc tổng hợp và ứng dụng di động (như danh sách bài tập gọn cho sinh viên, bảng điều khiển giảng viên cần `submissionCount`, tỉ lệ chấm, sinh viên trễ hạn) để tránh truy xuất thừa (over-fetching), giảm truy xuất thiếu (under-fetching) và không bị phình điểm cuối khi thêm màn hình mới.

---

## 4. Kết quả chạy thật

### 4.1. BookGraphql (`http://localhost:5200`)

![Kết quả chạy BookGraphql](images/bookgraphql_run.png)

`GET /` → `200 OK`:
```json
{"service":"BookGraphqlApi","graphqlEndpoint":"/graphql"}
```

Chạy `dotnet run --project src/BookGraphql.Client -- http://localhost:5200`:
```text
Target API: http://localhost:5200

=== 1. Compact query (id, title) ===
{
  "books": [
    {
      "id": 1,
      "title": "C# in Depth"
    },
    {
      "id": 2,
      "title": "Designing Data-Intensive Applications"
    },
    {
      "id": 3,
      "title": "Clean Architecture"
    },
    {
      "id": 4,
      "title": "The Pragmatic Programmer"
    },
    {
      "id": 5,
      "title": "Building Microservices"
    }
  ]
}

=== 2. Full query (id, title, author, year, genre) ===
{
  "books": [
    {
      "id": 1,
      "title": "C# in Depth",
      "author": "Jon Skeet",
      "year": 2019,
      "genre": "Programming"
    },
    {
      "id": 2,
      "title": "Designing Data-Intensive Applications",
      "author": "Martin Kleppmann",
      "year": 2017,
      "genre": "Architecture"
    },
    {
      "id": 3,
      "title": "Clean Architecture",
      "author": "Robert C. Martin",
      "year": 2017,
      "genre": "Architecture"
    },
    {
      "id": 4,
      "title": "The Pragmatic Programmer",
      "author": "David Thomas \u0026 Andrew Hunt",
      "year": 2019,
      "genre": "Software Engineering"
    },
    {
      "id": 5,
      "title": "Building Microservices",
      "author": "Sam Newman",
      "year": 2021,
      "genre": "Distributed Systems"
    }
  ]
}

=== 3. Invalid field query (id, price) ===
Loi 400: Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre
```

### 4.2. EduSubmit GraphQL — `GraphqlSubmissionSystem`

![Kết quả chạy EduSubmit GraphQL](images/edusubmit_run.png)

`GET /` → `200 OK`:
```json
{"service":"Submission.GraphqlApi","graphqlEndpoint":"/graphql","restEndpoint":"/api/assignments"}
```

Chạy `Submission.GraphqlClient`:
```text
[1. Compact Query (id, title, isOpen)]
Query: query { assignments { id title isOpen } }
HTTP Status: 200 OK
Data:
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "isOpen": true },
    { "id": 2, "title": "Bai tap SignalR", "isOpen": true },
    { "id": 3, "title": "Bai tap GraphQL", "isOpen": false }
  ]
}

[2. Dashboard Query (id, title, dueDate, submissionCount)]
Query: query { assignments { id title dueDate submissionCount } }
HTTP Status: 200 OK
Data:
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "dueDate": "2026-03-15", "submissionCount": 2 },
    { "id": 2, "title": "Bai tap SignalR", "dueDate": "2026-03-22", "submissionCount": 1 },
    { "id": 3, "title": "Bai tap GraphQL", "dueDate": "2026-03-29", "submissionCount": 0 }
  ]
}

[3. BT1 MaxPoints Query (id, title, maxPoints)]
Query: query { assignments { id title maxPoints } }
HTTP Status: 200 OK
Data:
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "maxPoints": 10 },
    { "id": 2, "title": "Bai tap SignalR", "maxPoints": 10 },
    { "id": 3, "title": "Bai tap GraphQL", "maxPoints": 10 }
  ]
}

[4. Invalid Field Query (id, score)]
Query: query { assignments { id score } }
HTTP Status: 400 BadRequest
Errors:
  - Truong khong ho tro: score.

============================================================
[So sanh kich thuoc payload: REST vs GraphQL]
REST GET /api/assignments : 644 byte
GraphQL POST /graphql     : 189 byte
GraphQL nho hon REST      : 70.65% (455 byte)
```

---

## 5. Thí nghiệm (Phá thử)

![Kết quả kiểm thử Phá thử BookGraphql & EduSubmit](images/pha_thu_tests.png)

### 5.1. Phá thử `BookGraphql` (6 ca)

| Thao tác | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
|---|---|---|---|
| Truy vấn `{ books { Title } }` | Lỗi 400 do sai chữ hoa/thường | `400 Bad Request`: `{"data":null,"errors":["Truong khong ho tro: Title. Cac truong ho tro: id, title, author, year, genre"]}` | Danh sách `supportedFields` so sánh phân biệt hoa thường (`StringComparer.Ordinal`). |
| Truy vấn `{ book(id: 3) { title } }` | Lỗi 400 vì chưa hỗ trợ argument và `book` số ít | `400 Bad Request`: `{"data":null,"errors":["Truy van can co dang: query { books { id title } }."]}` | Bản tối giản dùng Regex chỉ khớp `books { ... }`, chưa hỗ trợ argument hay trường `book`. |
| Thân `{ "query": "" }` | Lỗi 400 báo truy vấn rỗng | `400 Bad Request`: `{"data":null,"errors":["Truy van GraphQL khong duoc rong."]}` | Bị chặn ngay ở nấc 1 của `ExecuteQuery` (`string.IsNullOrWhiteSpace`). |
| Gửi `GET /graphql` | Lỗi 405 vì không hỗ trợ GET | `405 Method Not Allowed` (thân rỗng) | Máy chủ chỉ ánh xạ `app.MapPost("/graphql", ...)`. |
| Gửi `POST /graphql` bỏ header `Content-Type` | Lỗi 415 do thiếu kiểu nội dung JSON | `415 Unsupported Media Type` (thân rỗng) | ASP.NET Core Minimal API model binding yêu cầu `Content-Type: application/json`. |
| Tắt máy chủ rồi chạy máy khách | Máy khách báo lỗi kết nối (Connection refused) | `Loi ket noi toi server (http://localhost:5200/): No connection could be made because the target machine actively refused it. (localhost:5200)` (`HttpRequestException`) | Máy chủ và máy khách là hai tiến trình độc lập giao tiếp qua HTTP; client bắt `HttpRequestException` nên không bị sập đột ngột. |

### 5.2. Phá thử `EduSubmit` — `GraphqlSubmissionSystem` (8 ca)

| # | Thao tác (`requests.http`) | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
|---|---|---|---|---|
| 1 | `{ assignments { Title } }` | Lỗi 400 do sai chữ hoa | `400 Bad Request`: `{"data":null,"errors":["Truong khong ho tro: Title."]}` | `Except(SupportedAssignmentFields, StringComparer.Ordinal)` phân biệt chữ hoa/thường. |
| 2 | `{ assignments { title submissions { status } } }` | Lỗi 400 vì chưa hỗ trợ truy vấn lồng | `400 Bad Request`: `{"data":null,"errors":["Truy van can co dang: query { assignments { id title } }."]}` | Regex `[A-Za-z\s]+?` không cho phép cặp `{ }` lồng bên trong nên `ParseAssignmentFields` trả về rỗng. |
| 3 | `{ assignment(id: 1) { title } }` | Lỗi 400 vì chưa hỗ trợ argument | `400 Bad Request`: `{"data":null,"errors":["Truy van can co dang: query { assignments { id title } }."]}` | Regex chỉ tìm chuỗi `assignments { ... }`, chưa có parser cho argument `(id: 1)`. |
| 4 | `{ assignments { id id title } }` | Trả 200, mỗi phần tử chỉ có một khóa `id` | `200 OK`: `{"data":{"assignments":[{"id":1,"title":"Bai tap REST API"},{"id":2,"title":"Bai tap SignalR"},{"id":3,"title":"Bai tap GraphQL"}]},"errors":null}` | `ParseAssignmentFields` gọi `.Distinct(StringComparer.Ordinal)` nên tự loại bỏ trường trùng lặp. |
| 5 | `query { banana { id } assignments { id } }` | Có thể bỏ qua `banana` và vẫn trả 200 cho `assignments` | `200 OK`: `{"data":{"assignments":[{"id":1},{"id":2},{"id":3}]},"errors":null}` | Regex chỉ tìm đoạn khớp `assignments { ... }` trong chuỗi mà không kiểm tra toàn bộ cú pháp truy vấn — đây là lý do dự án thực tế cần thư viện parser chuẩn như Hot Chocolate. |
| 6 | `POST /graphql` thiếu header `Content-Type` | Lỗi 415 Unsupported Media Type | `415 Unsupported Media Type` (thân rỗng) | Minimal API yêu cầu `Content-Type: application/json` để bind sang `GraphqlRequest`. |
| 7 | `GET /graphql?query={assignments{id}}` | Lỗi 405 Method Not Allowed | `405 Method Not Allowed` (thân rỗng) | Endpoint `/graphql` chỉ đăng ký với `MapPost`, không ánh xạ `MapGet`. |
| 8 | `POST /graphql` với thân `{"q": "{ assignments { id } }"}` | Lỗi 400 báo truy vấn rỗng | `400 Bad Request`: `{"data":null,"errors":["Truy van GraphQL khong duoc rong."]}` | Sai tên khóa JSON (`"q"` thay vì `"query"`) nên model binding gán `request.Query = null`, kích hoạt nấc kiểm tra rỗng. |
