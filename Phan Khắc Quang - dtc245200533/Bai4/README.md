# Bài 4: Các kiểu API phía máy khách — REST và GraphQL

Thư mục `Bai4` gồm hai solution hoàn chỉnh theo nội dung Bài 4 (Phần 2 & Phần 3):

```text
Bai4/
├── README.md
├── BookGraphql/                        # Phần 2: Máy chủ & máy khách GraphQL tối giản (cổng 5200)
│   ├── BookGraphql.slnx
│   ├── requests.http
│   └── src/
│       ├── BookGraphql.Api/Program.cs
│       └── BookGraphql.Client/Program.cs
└── GraphqlSubmissionSystem/            # Phần 3: EduSubmit GraphQL + REST so sánh + BT1, BT3 (cổng 5000)
    ├── GraphqlSubmissionSystem.slnx
    ├── requests.http
    └── src/
        ├── Submission.GraphqlApi/
        │   ├── Program.cs
        │   └── SimpleGraphqlExecutor.cs
        └── Submission.GraphqlClient/Program.cs
```

---

## 1. Hướng dẫn chạy

### Phần 2 — `BookGraphql` (cổng 5200)
```powershell
# Terminal 1 - Máy chủ
dotnet run --project Bai4/BookGraphql/src/BookGraphql.Api --urls http://localhost:5200

# Terminal 2 - Máy khách
dotnet run --project Bai4/BookGraphql/src/BookGraphql.Client -- http://localhost:5200
```

### Phần 3 — `GraphqlSubmissionSystem` (EduSubmit, cổng 5000)
```powershell
# Terminal 1 - Máy chủ (nhớ tắt máy chủ Bài 2/3 nếu đang chiếm cổng 5000)
dotnet run --project Bai4/GraphqlSubmissionSystem/src/Submission.GraphqlApi --urls http://localhost:5000

# Terminal 2 - Máy khách
dotnet run --project Bai4/GraphqlSubmissionSystem/src/Submission.GraphqlClient -- http://localhost:5000
```

Có thể chạy các ca kiểm thử HTTP trực tiếp bằng extension **REST Client** trong VS Code với [BookGraphql/requests.http](BookGraphql/requests.http) (8 ca) và [GraphqlSubmissionSystem/requests.http](GraphqlSubmissionSystem/requests.http) (12 ca).

---

## 2. Thiết kế — Trả lời 5 câu hỏi thiết kế cho EduSubmit GraphQL

| # | Câu hỏi | Thiết kế cho EduSubmit |
|---|---|---|
| 1 | **Màn hình cần trường nào?** | - Danh sách bài tập (SV): `id`, `title`, `isOpen`.<br>- Bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `submissionCount`.<br>- Mở rộng BT1: `id`, `title`, `maxPoints`. |
| 2 | **Kiểu và quan hệ là gì?** | `Assignment { id, title, description, dueDate, isOpen, maxPoints, submissionCount }`; mỗi `Assignment` có nhiều `Submission { studentCode, status }`. |
| 3 | **Điểm vào ở đâu?** | `Query.assignments` qua một điểm cuối duy nhất `POST /graphql` (kèm `GET /api/assignments` kiểu REST để so sánh kích thước phản hồi). |
| 4 | **Resolver lấy dữ liệu từ đâu?** | 5 trường đọc thẳng thuộc tính (`id`, `title`, `description`, `isOpen`, `maxPoints`); `dueDate` định dạng `yyyy-MM-dd`; `submissionCount` là trường tính ra (`Submissions.Count`). |
| 5 | **Lỗi và giới hạn?** | Truy vấn rỗng, sai dạng `assignments { ... }`, hoặc có trường không nằm trong `SupportedAssignmentFields` → trả `400 Bad Request` kèm `{ "data": null, "errors": [...] }`. Hợp lệ → `200 OK` kèm `{ "data": { "assignments": [...] }, "errors": null }`. |

---

## 3. Giải thích kỹ thuật

### 3.1. Vì sao phía máy chủ dùng `Dictionary<string, object?>`?
Trong GraphQL, hình dạng JSON trả về thay đổi linh hoạt theo danh sách trường mà máy khách yêu cầu (màn hình SV chỉ cần 3 khóa, màn hình GV cần 4 khóa). Nếu dùng một `record` hoặc DTO cố định, khi tuần tự hóa sang JSON mọi thuộc tính đều xuất hiện (dù giá trị là `null`), gây truy xuất thừa. Dùng `Dictionary<string, object?>` trong `ShapeAssignment` / `ShapeBook` giúp chỉ thêm đúng các khóa được hỏi; các trường không được hỏi sẽ **không có khóa** trong JSON trả về.

### 3.2. Vì sao phía máy khách dùng `JsonElement?`?
Cùng gọi `POST /graphql`, mỗi truy vấn lại trả về một cấu trúc `data` khác nhau (`id, title, isOpen` hoặc `id, title, dueDate, submissionCount` hoặc `id, title, maxPoints`). Thay vì phải định nghĩa nhiều lớp DTO cố định cho từng truy vấn, `JsonElement? Data` trong `GraphqlResponse` cho phép máy khách đọc và hiển thị động mọi cấu trúc JSON mà máy chủ trả về, sau khi đã kiểm tra mã trạng thái HTTP và mảng `errors`.

### 3.3. Chọn REST hay GraphQL cho EduSubmit?
EduSubmit **không bỏ REST** mà kết hợp cả hai theo đúng nhu cầu từng màn hình:
- **Dùng REST** cho các thao tác cốt lõi có hợp đồng cố định, cần tận dụng bộ nhớ đệm HTTP hoặc tải tệp: tạo bài tập, nộp bài (`POST` multipart), đọc trạng thái một tài nguyên đơn lẻ.
- **Dùng GraphQL** cho các màn hình đọc tổ hợp nhiều dữ liệu hoặc nhiều loại thiết bị (web giảng viên, ứng dụng di động sinh viên) cần tự chọn trường để giảm dữ liệu thừa (over-fetching) và giảm số lượt đi–về (under-fetching) mà không làm phình thêm URL.

---

## 4. Kết quả chạy thực tế

### 4.1. `BookGraphql.Client` (3 truy vấn trên cùng `POST /graphql`)

![Kết quả chạy BookGraphql](images/ket-qua-bookgraphql.png)

```text
Truy van rut gon - chi can id va title
--------------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth" },
    { "id": 2, "title": "Designing Data-Intensive Applications" },
    { "id": 3, "title": "Clean Code" },
    { "id": 4, "title": "Domain-Driven Design" },
    { "id": 5, "title": "ASP.NET Core in Action" }
  ]
}

Truy van day du - tat ca cac truong
-----------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth", "author": "Jon Skeet", "year": 2019, "genre": "Programming" },
    ... (5 cuon)
  ]
}

Truy van loi - yeu cau truong khong ho tro
------------------------------------------
Loi 400: Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre
```

### 4.2. `Submission.GraphqlClient` (EduSubmit + BT1 `maxPoints` + Đo byte + BT3)

![Kết quả chạy EduSubmit GraphQL](images/ket-qua-edusubmit.png)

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

BT1 - Truy van co truong maxPoints
----------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "maxPoints": 10 },
    { "id": 2, "title": "Bai tap SignalR", "maxPoints": 10 },
    { "id": 3, "title": "Bai tap GraphQL", "maxPoints": 10 }
  ]
}

Truy van loi - truong khong ho tro
----------------------------------
Loi 400: Truong khong ho tro: score.

So sanh kich thuoc phan hoi cho man hinh danh sach
--------------------------------------------------
REST    GET  /api/assignments : 649 byte (du moi truong)
GraphQL POST /graphql         : 189 byte (id, title, isOpen)
Tiet kiem                     : 70.9%

BT3 - Do hieu nang 10 lan goi REST vs GraphQL (id, title)
---------------------------------------------------------
REST    (10 lan) : 6490 byte | 2.5 ms
GraphQL (10 lan) : 1460 byte | 1.7 ms
```

---

## 5. Bảng Phá thử (EduSubmit GraphQL)

| Thao tác | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
|---|---|---|---|
| `{ assignments { Title } }` | Lỗi 400 do viết hoa `Title` | `400` — `{"data":null,"errors":["Truong khong ho tro: Title."]}` | So khớp trường dùng `StringComparer.Ordinal` nên phân biệt hoa thường. |
| `{"query": ""}` | Lỗi 400 do truy vấn rỗng | `400` — `{"data":null,"errors":["Truy van GraphQL khong duoc rong."]}` | Chặn ngay ở nấc kiểm tra đầu tiên (`string.IsNullOrWhiteSpace`). |
| `{ assignments { title submissions { status } } }` | Lỗi 400 do chưa hỗ trợ lồng | `400` — `{"data":null,"errors":["Truy van can co dang: query { assignments { id title } }."]}` | Bộ phân tích Regex học tập chỉ khớp một cấp `{ ... }`, chưa hỗ trợ truy vấn lồng. |
| `{ assignments { id id title } }` | 200 OK, mỗi bài chỉ có 1 khóa `id` | `200` — mỗi phần tử chỉ có `"id"` và `"title"` (không lặp `"id"`) | `ParseAssignmentFields` gọi `.Distinct(StringComparer.Ordinal)` loại bỏ trường trùng. |
| `POST /graphql` thiếu `Content-Type: application/json` (gửi `text/plain`) | Lỗi 415 Unsupported Media Type | `415 Unsupported Media Type` | Model binding cho `GraphqlRequest` yêu cầu thân `application/json`. |
| `GET /graphql` | Lỗi 405 Method Not Allowed | `405 Method Not Allowed` | Máy chủ chỉ ánh xạ `app.MapPost("/graphql", ...)`. |
| Thân `{"q": "{ assignments { id } }"}` | Lỗi 400 do sai tên khóa JSON | `400` — `{"data":null,"errors":["Truy van GraphQL khong duoc rong."]}` | Khóa `"q"` không khớp thuộc tính `Query` của `GraphqlRequest` nên `request.Query` là `null`. |

---

## 6. BT4 — Lược đồ SDL cho Bảng điều khiển giảng viên

```graphql
type Assignment {
  id: ID!
  title: String!
  dueDate: String!
  maxPoints: Int!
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

# Truy vấn một lượt cho toàn bộ bảng điều khiển giảng viên:
query {
  dashboard(courseId: "PTUDPT") {
    title
    submissionCount
    gradedRate
    lateStudents {
      code
      fullName
    }
  }
}
```
