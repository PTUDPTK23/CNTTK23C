# Bài 4: Các kiểu API phía máy khách: REST và GraphQL

- **Họ và tên:** Nguyễn Trọng Nhuận
- **Mã sinh viên:** `dtc245200568`
- **Lớp:** CNTT K23C
- **Môn học:** Phát triển ứng dụng phân tán
- **Giảng viên:** TS. Dương Thu Mây

---

## Tổng quan thư mục `Bai4`

```text
Bai4/
├─ README.md                       (tài liệu tổng hợp toàn bộ Bài 4)
├─ .gitignore
├─ BookGraphql/                    (Phần 2, Slides 32–49: ví dụ BookGraphql 8 bước, cổng 5200)
│  ├─ BookGraphql.slnx
│  ├─ requests.http                (9 ca kiểm thử)
│  ├─ README.md
│  └─ src/
│     ├─ BookGraphql.Api/          (Program.cs)
│     └─ BookGraphql.Client/       (Program.cs)
├─ GraphqlSubmissionSystem/        (Phần 3, Slides 50–60, 64 + BT1 maxPoints, cổng 5000)
│  ├─ GraphqlSubmissionSystem.slnx
│  ├─ requests.http                (15 ca kiểm thử)
│  ├─ README.md
│  └─ src/
│     ├─ Submission.GraphqlApi/    (Program.cs, SimpleGraphqlExecutor.cs)
│     └─ Submission.GraphqlClient/ (Program.cs)
└─ LoiGiai/                        (Bài tập cuối chương BT1–BT4, Slides 61–63, cổng 5000)
   ├─ LoiGiai.slnx
   ├─ requests-loigiai.http        (10 ca kiểm thử)
   ├─ README.md
   ├─ Submission.GraphqlApi/       (Program.cs, GraphqlParser.cs, EduSchema.cs)
   └─ Submission.GraphqlClient/    (Program.cs)
```

---

## Phần A — `BookGraphql` (Slides 32–49)

Tự xây dựng máy chủ và máy khách GraphQL tối giản bằng ASP.NET Core Minimal API (`.NET`), không dùng gói NuGet GraphQL ngoài. Chi tiết xem thêm tại [BookGraphql/README.md](BookGraphql/README.md).

### 1. Lược đồ SDL ↔ `record Book`

```graphql
type Book {
  id: ID!
  title: String!
  author: String!
  year: Int
  genre: String
}

type Query {
  books: [Book!]!
}
```

Ánh xạ với `record Book(int Id, string Title, string Author, int Year, string Genre);` và 5 cuốn sách mẫu lưu trong bộ nhớ (`List<Book>`).

### 2. Cách chạy (hai tiến trình)

```powershell
# Terminal 1 — máy chủ (cổng 5200)
dotnet run --project BookGraphql/src/BookGraphql.Api --urls http://localhost:5200

# Terminal 2 — máy khách
dotnet run --project BookGraphql/src/BookGraphql.Client -- http://localhost:5200
```

Hoặc gửi 9 ca kiểm thử trong [BookGraphql/requests.http](BookGraphql/requests.http) bằng REST Client.

### 3. Kết quả chạy thật (`BookGraphql.Client`)

```text
Truy van rut gon - chi can id va title
--------------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth" },
    { "id": 2, "title": "Designing Data-Intensive Applications" },
    { "id": 3, "title": "ASP.NET Core in Action" },
    { "id": 4, "title": "Distributed Systems" },
    { "id": 5, "title": "Clean Code" }
  ]
}

Truy van day du - tat ca cac truong
-----------------------------------
{
  "books": [
    { "id": 1, "title": "C# in Depth", "author": "Jon Skeet", "year": 2019, "genre": "Programming" },
    { "id": 2, "title": "Designing Data-Intensive Applications", "author": "Martin Kleppmann", "year": 2017, "genre": "Architecture" },
    { "id": 3, "title": "ASP.NET Core in Action", "author": "Andrew Lock", "year": 2023, "genre": "Web" },
    { "id": 4, "title": "Distributed Systems", "author": "Maarten van Steen", "year": 2017, "genre": "Architecture" },
    { "id": 5, "title": "Clean Code", "author": "Robert C. Martin", "year": 2008, "genre": "Programming" }
  ]
}

Truy van loi - yeu cau truong khong ho tro
------------------------------------------
Loi 400: Truong khong ho tro: price. Cac truong ho tro: id, title, author, year, genre
```

### 4. Phá thử `BookGraphql` (Slide 41)

| Thao tác | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
| --- | --- | --- | --- |
| `{ books { Title } }` | 400 vì sai hoa thường | `400`: `"Truong khong ho tro: Title. Cac truong ho tro: id, title, author, year, genre"` | So khớp tên trường phân biệt hoa thường (`StringComparer.Ordinal`). |
| `{ book(id: 3) { title } }` | 400 vì chưa hỗ trợ `book` và argument | `400`: `"Truy van can co dang: query { books { id title } }."` | Regex `ParseBookFields` chỉ nhận `books { ... }`. |
| Thân `{ "query": "" }` | 400 báo truy vấn rỗng | `400`: `"Truy van GraphQL khong duoc rong."` | Nấc 1 của `ExecuteQuery`. |
| `GET /graphql` | 405 Method Not Allowed | `405 Method Not Allowed` | Chỉ ánh xạ `app.MapPost("/graphql", ...)`. |
| Bỏ header `Content-Type` | 415 Unsupported Media Type | `415 Unsupported Media Type` | Model binding yêu cầu `Content-Type: application/json`. |
| Tắt máy chủ rồi chạy máy khách | Lỗi kết nối `HttpRequestException` | `HttpRequestException: No connection could be made because the target machine actively refused it. (localhost:5200)` | Hai tiến trình độc lập; máy chủ chưa lắng nghe ở cổng `5200`. |

### 5. Luyện tập PI 4.2 — Viết truy vấn cho `BookGraphql` mở rộng (Slides 47–48)

- **Màn hình "Kệ sách Web"** (argument viết thẳng):

```graphql
query {
  books(genre: "Web") {
    title
  }
}
```

- **Màn hình chi tiết** (dùng variable):

```graphql
query ChiTiet($id: ID!) {
  book(id: $id) {
    title
    author
    year
  }
}
```

Kèm biến gửi kèm: `{ "id": "3" }`.

- **Nút "Thêm sách"** (mutation):

```graphql
mutation {
  addBook(title: "Clean Architecture", author: "Robert C. Martin") {
    id
    title
  }
}
```

---

## Phần B — EduSubmit GraphQL: `GraphqlSubmissionSystem` (Slides 50–60, 64 + BT1)

Chi tiết xem thêm tại [GraphqlSubmissionSystem/README.md](GraphqlSubmissionSystem/README.md).

### 1. Thiết kế — 5 câu hỏi thiết kế GraphQL (Slide 52)

1. **Màn hình cần trường nào?**
   - Danh sách sinh viên: `id`, `title`, `isOpen`.
   - Bảng điều khiển giảng viên: `id`, `title`, `dueDate`, `submissionCount`.
   - Mở rộng BT1: `id`, `title`, `maxPoints`.
2. **Kiểu và quan hệ là gì?**
   - `Assignment { id, title, description, dueDate, isOpen, maxPoints, submissionCount }`; một `Assignment` có nhiều `Submission` (`studentCode`, `status`).
3. **Điểm vào ở đâu?**
   - `Query.assignments` qua điểm cuối `POST /graphql` (cùng `GET /` giới thiệu dịch vụ và `GET /api/assignments` để đo so sánh REST).
4. **Resolver lấy dữ liệu từ đâu?**
   - `id`, `title`, `description`, `isOpen`, `maxPoints` đọc trực tiếp từ `record Assignment` trong bộ nhớ.
   - `dueDate` định dạng `DateOnly` sang `"yyyy-MM-dd"`.
   - `submissionCount` là trường tính ra từ `assignment.Submissions.Count`.
5. **Lỗi và giới hạn?**
   - Truy vấn rỗng, sai dạng `assignments { ... }`, hoặc có trường ngoài danh sách hỗ trợ → `400 Bad Request` kèm `{ "data": null, "errors": [...] }`.
   - Truy vấn hợp lệ → `200 OK` kèm `{ "data": { "assignments": [...] }, "errors": null }`.
   - Bản `SimpleGraphqlExecutor` dùng Regex nên chưa hỗ trợ truy vấn lồng và argument (được cài đặt ở phần BT2 trong `LoiGiai/`).

### 2. Giải thích kỹ thuật (Slide 64)

- **Vì sao dùng `Dictionary<string, object?>` ở máy chủ?**
  Hình dạng JSON trả về phụ thuộc vào truy vấn mà máy khách gửi lên. Nếu tuần tự hóa trực tiếp `record Assignment`, JSON luôn xuất hiện đủ mọi thuộc tính. Dùng `Dictionary<string, object?>` trong `ShapeAssignment` giúp chỉ đưa đúng các khóa được hỏi vào JSON; các trường không được hỏi không có mặt trong từ điển nên không bị gửi thừa hay xuất hiện dưới dạng `null`.
- **Vì sao dùng `JsonElement?` ở máy khách?**
  Cùng gọi `POST /graphql`, mỗi màn hình nhận một cấu trúc JSON khác nhau nên không thể gắn vào một DTO cố định. Dùng `JsonElement? Data` cho phép máy khách đọc dữ liệu linh hoạt theo đúng các trường đã yêu cầu.
- **Chọn REST hay GraphQL cho EduSubmit?**
  EduSubmit dùng **cả hai**: giữ **REST** cho các thao tác cốt lõi có hợp đồng cố định (tạo bài tập, nộp bài/upload tệp, đọc trạng thái một lượt nộp) để tận dụng bộ nhớ đệm HTTP; dùng **GraphQL** cho các màn hình tổng hợp (bảng điều khiển giảng viên, ứng dụng di động nhiều màn hình) nhằm giảm over-fetching và giảm số lượt đi–về.

### 3. Cách chạy (cổng `5000`)

```powershell
# Terminal 1 — máy chủ
dotnet run --project GraphqlSubmissionSystem/src/Submission.GraphqlApi --urls http://localhost:5000

# Terminal 2 — máy khách
dotnet run --project GraphqlSubmissionSystem/src/Submission.GraphqlClient -- http://localhost:5000
```

Tệp kiểm thử REST Client: [GraphqlSubmissionSystem/requests.http](GraphqlSubmissionSystem/requests.http) (15 ca: `GET /`, `GET /api/assignments`, 2 màn hình hợp lệ, BT1 `maxPoints`, trường lạ, rỗng, sai hoa thường, thiếu `Content-Type`, sai phương thức, v.v.).

### 4. Kết quả chạy thật & đo kích thước phản hồi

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

BT1 - Truy van kem truong maxPoints
-----------------------------------
{
  "assignments": [
    { "id": 1, "title": "Bai tap REST API", "maxPoints": 10 },
    { "id": 2, "title": "Bai tap SignalR", "maxPoints": 10 },
    { "id": 3, "title": "Bai tap GraphQL", "maxPoints": 15 }
  ]
}

Truy van loi - truong khong ho tro
----------------------------------
Loi 400: Truong khong ho tro: score. Cac truong ho tro: id, title, description, dueDate, isOpen, submissionCount, maxPoints

So sanh kich thuoc phan hoi cho man hinh danh sach
--------------------------------------------------
REST    GET /api/assignments : 631 byte (du moi truong)
GraphQL POST /graphql        : 189 byte (id, title, isOpen)
Tiet kiem                    : 70.0%
```

### 5. Phá thử EduSubmit GraphQL (Slide 60)

| Thao tác | Dự đoán | Kết quả thật (đã chạy) | Giải thích |
| --- | --- | --- | --- |
| `{ assignments { Title } }` | 400 vì sai hoa thường | `400`: `"Truong khong ho tro: Title. Cac truong ho tro: id, title, description, dueDate, isOpen, submissionCount, maxPoints"` | Phân biệt hoa thường (`StringComparer.Ordinal`). |
| `{ assignments { title submissions { status } } }` | 400 vì Regex chưa hiểu `{ }` lồng | `400`: `"Truy van can co dang: query { assignments { id title } }."` | Bản `SimpleGraphqlExecutor` dùng Regex phẳng (giải ở BT2 trong `LoiGiai/`). |
| `{ assignment(id: 1) { title } }` | 400 vì chưa có argument | `400`: `"Truy van can co dang: query { assignments { id title } }."` | Regex chỉ khớp `assignments { ... }`. |
| `{ assignments { id id title } }` | 200, `id` chỉ xuất hiện 1 lần | `200`: mỗi bài tập chỉ có `"id"` và `"title"` | `Distinct(StringComparer.Ordinal)` loại trường trùng. |
| `query { banana { id } assignments { id } }` | 200, bỏ qua `banana` | `200`: `{"data":{"assignments":[{"id":1},{"id":2},{"id":3}]},"errors":null}` | Regex chỉ tìm `assignments { ... }`; đây là lý do thực tế dùng thư viện/parser chuẩn. |
| `POST /graphql` thiếu `Content-Type` | 415 Unsupported Media Type | `415 Unsupported Media Type` | Model binding yêu cầu `Content-Type: application/json`. |
| `GET /graphql?query={assignments{id}}` | 405 Method Not Allowed | `405 Method Not Allowed` | Chỉ ánh xạ `MapPost("/graphql", ...)`. |
| Thân `{"q": "{ assignments { id } }"}` | 400 báo truy vấn rỗng | `400`: `"Truy van GraphQL khong duoc rong."` | Thiếu khóa `"query"` nên `request.Query` là `null`. |
| Tắt máy chủ rồi chạy máy khách | Báo lỗi kết nối nhưng không sập | In thông báo không kết nối được, thoát mã `0` | Bắt `HttpRequestException` trong máy khách. |

---

## Phần C — Bài tập cuối chương (BT1–BT4) & `LoiGiai` (Slides 61–63)

Chi tiết xem thêm tại [LoiGiai/README.md](LoiGiai/README.md) và [LoiGiai/requests-loigiai.http](LoiGiai/requests-loigiai.http).

- **BT1 — Thêm trường `maxPoints`**: đã thêm vào `record Assignment`, dữ liệu mẫu (`10`, `10`, `15`), `SupportedAssignmentFields` và `ShapeAssignment` ở cả `GraphqlSubmissionSystem` và `LoiGiai`.
- **BT2 — Truy vấn lồng đệ quy**: cài đặt [GraphqlParser.cs](LoiGiai/Submission.GraphqlApi/GraphqlParser.cs) (`ParseSelectionSet`, `ParseField`) và [EduSchema.cs](LoiGiai/Submission.GraphqlApi/EduSchema.cs), hỗ trợ:
  - Truy vấn lồng `assignments(isOpen: true) { title maxPoints submissions(status: ...) { studentCode status } }`.
  - Kiểm tra lược đồ theo cây AST trước khi chạm dữ liệu (ví dụ `submissions { score }` hoặc `assignment(id: 99) { score }` trả `400` ngay; `assignment(id: 99) { title }` trả `200` với `data.assignment = null`).
  - `argument`, `variable` (`$id`, `$a`, `$c`), `alias` (`dangMo`, `daDong`), `mutation submitAssignment` và `GET /graphql/schema`.
- **BT3 — Đo hiệu năng 10 lần gọi (`id, title`)**: chạy bằng [LoiGiai/Submission.GraphqlClient](LoiGiai/Submission.GraphqlClient/Program.cs):

| 10 lần gọi (`id, title`) | Tổng byte | Thời gian | Ghi chú |
| --- | --- | --- | --- |
| REST `GET /api/assignments` | `6750 byte` | `4.79 ms` | Trả đủ mọi trường và mảng `submissions` |
| GraphQL `POST /graphql` | `1460 byte` | `4.62 ms` | Giảm **4,62 lần** dung lượng truyền |

- **BT4 — Thiết kế lược đồ SDL cho bảng điều khiển giảng viên**:

```graphql
type Assignment {
  id: ID!
  title: String!
  dueDate: String!
  submissionCount: Int!
  gradedRate: Float!         # tỉ lệ đã chấm 0..1
  lateStudents: [Student!]!  # sinh viên trễ hạn
}

type Student {
  code: String!
  fullName: String!
}

type Query {
  dashboard(courseId: ID!): [Assignment!]!
}
```

Truy vấn mẫu:

```graphql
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

### Cách chạy nhanh `LoiGiai`

```powershell
# Terminal 1 — máy chủ (cổng 5000)
dotnet run --project LoiGiai/Submission.GraphqlApi --urls http://localhost:5000

# Terminal 2 — máy khách (chạy đủ BT1, BT2, variable, alias, mutation, BT3 benchmark)
dotnet run --project LoiGiai/Submission.GraphqlClient -- http://localhost:5000
```
