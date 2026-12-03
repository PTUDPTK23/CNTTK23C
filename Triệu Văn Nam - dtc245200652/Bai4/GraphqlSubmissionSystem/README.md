# GraphqlSubmissionSystem – EduSubmit GraphQL (Bài 4 · Phần 3)

- **Sinh viên:** Triệu Văn Nam – `dtc245200652`
- **Lớp:** CNTT K23C
- **Cổng máy chủ:** `http://localhost:5000`

## 1. Cấu trúc thư mục

```text
GraphqlSubmissionSystem/
├─ GraphqlSubmissionSystem.slnx
├─ requests.http
├─ README.md
└─ src/
   ├─ Submission.GraphqlApi/
   │  ├─ Program.cs                  (Minimal API: GET /, GET /api/assignments, POST /graphql)
   │  └─ SimpleGraphqlExecutor.cs    (lược đồ thu nhỏ, kiểm tra 3 nấc, resolver ShapeAssignment + maxPoints + submissionCount)
   └─ Submission.GraphqlClient/
      └─ Program.cs                  (2 màn hình + BT1 maxPoints + lỗi + đo byte REST/GraphQL + BT3 10 lần gọi)
```

## 2. Cách chạy

Mở 2 terminal tại thư mục `GraphqlSubmissionSystem/`:

- **Terminal 1 – Máy chủ:**
  ```powershell
  dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
  ```
- **Terminal 2 – Máy khách:**
  ```powershell
  dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
  ```
- Kiểm thử từng request bằng VS Code REST Client qua tệp [`requests.http`](./requests.http) (15 ca kiểm thử).

## 3. Thiết kế (5 câu hỏi thiết kế GraphQL cho EduSubmit)

1. **Màn hình cần trường nào?**
   - Màn hình danh sách gọn cho sinh viên: `id`, `title`, `isOpen`.
   - Màn hình bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `submissionCount`.
   - Mở rộng BT1: `id`, `title`, `maxPoints`.
2. **Kiểu và quan hệ là gì?**
   - `type Assignment { id: ID!, title: String!, description: String, dueDate: String, isOpen: Boolean!, maxPoints: Int!, submissionCount: Int!, submissions: [Submission!]! }`
   - `type Submission { studentCode: String!, status: String! }`
   - Một `Assignment` có danh sách nhiều `Submission`.
3. **Điểm vào ở đâu?**
   - `type Query { assignments: [Assignment!]! }` qua một điểm cuối duy nhất `POST /graphql`.
4. **Resolver lấy dữ liệu từ đâu?**
   - `id`, `title`, `description`, `isOpen`, `maxPoints`: đọc trực tiếp thuộc tính từ `Assignment` trong bộ nhớ.
   - `dueDate`: định dạng `DateOnly` thành chuỗi `"yyyy-MM-dd"`.
   - `submissionCount`: **trường tính ra** (`assignment.Submissions.Count`) — máy khách không phải tải toàn bộ mảng `submissions` về tự đếm.
5. **Lỗi và giới hạn?**
   - Truy vấn rỗng, sai dạng `assignments { ... }`, hoặc hỏi trường ngoài `SupportedAssignmentFields` → `400 Bad Request` kèm `{ "data": null, "errors": [...] }`.
   - Truy vấn hợp lệ → `200 OK` kèm `{ "data": { "assignments": [...] }, "errors": null }`.

## 4. Giải thích kỹ thuật

- **Vì sao dùng `Dictionary<string, object?>` ở máy chủ và `JsonElement?` ở máy khách?**
  - Ở **máy chủ**, mỗi truy vấn GraphQL yêu cầu một tập trường khác nhau (lúc chỉ 3 trường, lúc 4 trường). Nếu trả về `record Assignment` cố định, `System.Text.Json` sẽ tuần tự hóa đủ tất cả thuộc tính và gây *over-fetching*. Dùng `Dictionary<string, object?>` giúp chỉ thêm đúng các khóa có trong `requestedFields` nên JSON đầu ra khớp chính xác hình dạng truy vấn.
  - Ở **máy khách**, vì hình dạng `data` thay đổi theo từng truy vấn, việc tạo một lớp DTO C# cố định cho mỗi màn hình sẽ làm mất tính linh hoạt của GraphQL. `JsonElement?` cho phép đọc cấu trúc JSON động mà không cần khai báo DTO riêng cho từng truy vấn.
- **Chọn REST hay GraphQL cho EduSubmit?**
  - **Kết hợp cả hai**: giữ **REST** cho các thao tác cốt lõi có hợp đồng cố định và cần bộ nhớ đệm HTTP (tạo bài tập, nộp bài `POST`, kiểm tra trạng thái một lượt nộp `GET`), và dùng **GraphQL** cho các màn hình đọc tổ hợp nhiều trường hoặc nhiều góc nhìn khác nhau như danh sách rút gọn cho sinh viên và bảng điều khiển giảng viên (giảm băng thông và tránh phình điểm cuối).

## 5. Kết quả chạy thật & Đo hiệu năng

```text
Truy van gon cho danh sach bai tap (sinh vien)
----------------------------------------------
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

BT1 - Truy van kem truong maxPoints
-----------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "maxPoints": 10 },
    { "id": 2, "title": "Bai tap SignalR", "maxPoints": 10 },
    { "id": 3, "title": "Bai tap GraphQL", "maxPoints": 10 }
  ]
}

Truy van loi - truong khong ho tro
----------------------------------
Loi 400: Truong khong ho tro: score. Cac truong ho tro: id, title, description, dueDate, isOpen, maxPoints, submissionCount.

So sanh kich thuoc phan hoi cho man hinh danh sach
-------------------------------------------------
REST    GET  /api/assignments : 634 byte (du moi truong)
GraphQL POST /graphql         : 189 byte (id, title, isOpen)
Tiet kiem                     : 70.2%

BT3 - Do hieu nang 10 lan goi (id, title)
-----------------------------------------
REST    GET  /api/assignments x10 : 6340 byte | 3.88 ms
GraphQL POST /graphql         x10 : 1460 byte | 3.22 ms
```

## 6. Bảng Phá thử (8 ca – có dự đoán trước khi chạy)

| # | Thao tác (`requests.http`) | Dự đoán trước khi chạy | Kết quả thật (đã chạy) | Giải thích |
|---|---|---|---|---|
| 1 | `{ assignments { Title } }` | Lỗi 400 vì `Title` viết hoa chữ đầu không khớp `title` | `400` — `"Truong khong ho tro: Title..."` | Kiểm tra tên trường dùng `StringComparer.Ordinal`, phân biệt hoa–thường. |
| 2 | `{ assignments { title submissions { status } } }` | Lỗi 400 vì bản tối giản dùng Regex chưa đọc được `{ }` lồng nhau | `400` — `"Truy van can co dang: query { assignments { id title } }."` | Regex `[A-Za-z\s]+?` dừng ở dấu `{` đầu tiên của `submissions {`, không khớp dấu `}` ngoài. |
| 3 | `{ assignment(id: 1) { title } }` | Lỗi 400 vì chưa hỗ trợ `assignment` số ít và argument `(id: 1)` | `400` — `"Truy van can co dang: query { assignments { id title } }."` | Regex chỉ bắt chữ `assignments` kèm `{ ... }` không có tham số. |
| 4 | `{ assignments { id id title } }` | Thành công `200 OK`, mỗi phần tử chỉ có `id` một lần và `title` | `200` — `[{"id":1,"title":"Bai tap REST API"}, ...]` | `ParseAssignmentFields` gọi `.Distinct(StringComparer.Ordinal)` loại bỏ trường trùng. |
| 5 | `query { banana { id } assignments { id } }` | Thành công `200 OK`, bỏ qua `banana` và chỉ trả `assignments` | `200` — `{"data":{"assignments":[{"id":1},{"id":2},{"id":3}]},"errors":null}` | Regex chỉ quét tìm cụm `assignments { ... }` trong chuỗi truy vấn (lý do dự án thật cần parser chuẩn). |
| 6 | `POST /graphql` thiếu `Content-Type: application/json` | Lỗi 415 Unsupported Media Type | `415 Unsupported Media Type` | Minimal API yêu cầu header `application/json` để bind body vào `GraphqlRequest`. |
| 7 | `GET /graphql?query=...` | Lỗi 405 Method Not Allowed | `405 Method Not Allowed` | Máy chủ chỉ ánh xạ `app.MapPost("/graphql", ...)`. |
| 8 | Thân JSON sai tên khóa `{"q": "{ assignments { id } }"}` | Lỗi 400 báo truy vấn rỗng vì `Query` bị bind thành `null` | `400` — `"Truy van GraphQL khong duoc rong."` | `GraphqlRequest` tìm khóa `"query"`; khi nhận `"q"`, thuộc tính `Query` là `null` nên bị chặn ở nấc 1. |

## 7. BT4 – Lược đồ SDL mẫu cho bảng điều khiển giảng viên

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
```
